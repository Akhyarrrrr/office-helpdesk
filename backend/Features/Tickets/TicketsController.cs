using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;

namespace OfficeHelpdesk.Api.Features.Tickets;

[ApiController]
[Route("api/tickets")]
[Authorize(Roles = Roles.Employee + "," + Roles.Technician)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TicketsController(HelpdeskDbContext database) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsTechnician => User.IsInRole(Roles.Technician);
    private IQueryable<Ticket> VisibleTickets() => database.Tickets
        .Include(ticket => ticket.CreatedBy).Include(ticket => ticket.AssignedTo)
        .Where(ticket => IsTechnician || ticket.CreatedById == UserId);

    [HttpGet]
    public async Task<ActionResult<TicketPage>> List([FromQuery] TicketListQuery query, CancellationToken cancellationToken)
    {
        var offset = (long)(query.Page - 1) * query.PageSize;
        if (offset > int.MaxValue)
            return Problem(statusCode: 400, title: "The requested page is too large.");

        var ownTickets = VisibleTickets().AsNoTracking();
        if (query.Status is not null) ownTickets = ownTickets.Where(ticket => ticket.Status == query.Status);
        if (query.Category is not null) ownTickets = ownTickets.Where(ticket => ticket.Category == query.Category);
        if (query.Priority is not null) ownTickets = ownTickets.Where(ticket => ticket.Priority == query.Priority);
        if (IsTechnician && query.Assignment == AssignmentFilter.Unassigned) ownTickets = ownTickets.Where(ticket => ticket.AssignedToId == null);
        if (IsTechnician && query.Assignment == AssignmentFilter.Mine) ownTickets = ownTickets.Where(ticket => ticket.AssignedToId == UserId);
        if (!string.IsNullOrWhiteSpace(query.Search))
        {
            var search = query.Search.Trim();
            var pattern = "%" + search.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_") + "%";
            _ = long.TryParse(search.StartsWith("HD-", StringComparison.OrdinalIgnoreCase) ? search[3..] : search, out var number);
            ownTickets = ownTickets.Where(ticket => EF.Functions.ILike(ticket.Title, pattern, "\\") ||
                EF.Functions.ILike(ticket.Description, pattern, "\\") || ticket.Number == number);
        }
        var count = await ownTickets.CountAsync(cancellationToken);
        var tickets = await ownTickets.OrderByDescending(ticket => ticket.CreatedAt).ThenByDescending(ticket => ticket.Id)
            .Skip((int)offset).Take(query.PageSize).ToListAsync(cancellationToken);
        return Ok(new TicketPage(tickets.Select(ToSummary).ToArray(), query.Page, query.PageSize, count));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDetail>> Get(Guid id, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTickets().AsNoTracking().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        return ticket is null ? NotFound() : Ok(await ToDetail(ticket, cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Employee)]
    public async Task<ActionResult<TicketDetail>> Create(CreateTicketRequest request, CancellationToken cancellationToken)
    {
        var now = DateTime.UtcNow;
        var ticket = new Ticket
        {
            Title = request.Title.Trim(),
            Description = request.Description.Trim(),
            Category = request.Category!.Value,
            Priority = request.Priority,
            Status = TicketStatus.Open,
            CreatedById = UserId,
            CreatedBy = await database.Users.SingleAsync(user => user.Id == UserId, cancellationToken),
            CreatedAt = now,
            UpdatedAt = now
        };
        ticket.Activities.Add(new TicketActivity
        {
            TicketId = ticket.Id,
            ActorId = UserId,
            Action = TicketAction.Created,
            OccurredAt = now
        });
        database.Tickets.Add(ticket);
        await database.SaveChangesAsync(cancellationToken);
        return CreatedAtAction(nameof(Get), new { id = ticket.Id }, await ToDetail(ticket, cancellationToken));
    }

    [HttpPost("{id:guid}/claim")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Claim(Guid id, VersionRequest request, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTickets().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        if (ticket is null) return NotFound();
        if (ticket.Version != request.Version || ticket.Status != TicketStatus.Open || ticket.AssignedToId is not null) return Changed();
        ticket.AssignedToId = UserId;
        ticket.AssignedTo = await database.Users.SingleAsync(user => user.Id == UserId, cancellationToken);
        ticket.Status = TicketStatus.InProgress;
        return await SaveAction(ticket, TicketAction.Claimed, null, cancellationToken);
    }

    [HttpPost("{id:guid}/resolve")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Resolve(Guid id, ResolveRequest request, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTickets().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        if (ticket is null) return NotFound();
        if (ticket.AssignedToId != UserId) return Forbid();
        if (ticket.Version != request.Version || ticket.Status != TicketStatus.InProgress) return Changed();
        ticket.Status = TicketStatus.Resolved;
        ticket.ResolutionNote = request.Note.Trim();
        ticket.ResolvedAt = DateTime.UtcNow;
        return await SaveAction(ticket, TicketAction.Resolved, ticket.ResolutionNote, cancellationToken);
    }

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Roles = Roles.Employee)]
    public async Task<ActionResult<TicketDetail>> Reopen(Guid id, ReopenRequest request, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTickets().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        if (ticket is null) return NotFound();
        if (ticket.Version != request.Version || ticket.Status != TicketStatus.Resolved) return Changed();
        ticket.Status = TicketStatus.InProgress;
        return await SaveAction(ticket, TicketAction.Reopened, request.Reason.Trim(), cancellationToken);
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<TicketDetail>> Comment(Guid id, CommentRequest request, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTickets().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        if (ticket is null) return NotFound();
        if (IsTechnician && ticket.AssignedToId != UserId) return Forbid();
        if (ticket.Version != request.Version) return Changed();
        database.TicketComments.Add(new TicketComment { TicketId = id, ActorId = UserId, Body = request.Body.Trim(), CreatedAt = DateTime.UtcNow });
        return await SaveAction(ticket, TicketAction.Commented, null, cancellationToken);
    }

    private ActionResult Changed() => Problem(statusCode: 409, title: "This ticket has changed.", detail: "Refresh the ticket and review its current status before trying again.");

    private async Task<ActionResult<TicketDetail>> SaveAction(Ticket ticket, TicketAction action, string? note, CancellationToken cancellationToken)
    {
        ticket.Version++;
        ticket.UpdatedAt = DateTime.UtcNow;
        database.TicketActivities.Add(new TicketActivity { TicketId = ticket.Id, ActorId = UserId, Action = action, Note = note, OccurredAt = ticket.UpdatedAt });
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return Changed(); }
        return Ok(await ToDetail(ticket, cancellationToken));
    }

    private static string Reference(Ticket ticket) => $"HD-{ticket.Number:D4}";
    private static TicketPerson Person(AppUser user) => new(user.Id, user.DisplayName);
    private static TicketSummary ToSummary(Ticket ticket) => new(ticket.Id, Reference(ticket), ticket.Title,
        ticket.Category, ticket.Priority, ticket.Status, ticket.CreatedAt, ticket.UpdatedAt, Person(ticket.CreatedBy), ticket.AssignedTo is null ? null : Person(ticket.AssignedTo));
    private async Task<TicketDetail> ToDetail(Ticket ticket, CancellationToken cancellationToken)
    {
        var comments = await database.TicketComments.Where(comment => comment.TicketId == ticket.Id)
            .Join(database.Users, comment => comment.ActorId, user => user.Id, (comment, user) => new { comment, user })
            .OrderBy(row => row.comment.CreatedAt).ThenBy(row => row.comment.Id)
            .Select(row => new CommentDetail(row.comment.Id, new TicketPerson(row.user.Id, row.user.DisplayName), row.comment.Body, row.comment.CreatedAt)).ToArrayAsync(cancellationToken);
        var activities = await database.TicketActivities.Where(activity => activity.TicketId == ticket.Id)
            .Join(database.Users, activity => activity.ActorId, user => user.Id, (activity, user) => new { activity, user })
            .OrderByDescending(row => row.activity.OccurredAt).ThenByDescending(row => row.activity.Id)
            .Select(row => new ActivityDetail(row.activity.Id, new TicketPerson(row.user.Id, row.user.DisplayName), row.activity.Action, row.activity.Note, row.activity.OccurredAt)).ToArrayAsync(cancellationToken);
        return new(ticket.Id, Reference(ticket), ticket.Title, ticket.Description, ticket.Category, ticket.Priority,
            ticket.Status, ticket.CreatedAt, ticket.UpdatedAt, Person(ticket.CreatedBy), ticket.AssignedTo is null ? null : Person(ticket.AssignedTo),
            ticket.Version, ticket.ResolutionNote, ticket.ResolvedAt, comments, activities);
    }
}
