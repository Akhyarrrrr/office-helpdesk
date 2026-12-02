using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Live;
using OfficeHelpdesk.Api.Features.Notifications;

namespace OfficeHelpdesk.Api.Features.Tickets;

[ApiController]
[Route("api/tickets")]
[Authorize(Roles = Roles.Employee + "," + Roles.Technician)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class TicketsController(HelpdeskDbContext database, TimeProvider time, LiveEvents live) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    private bool IsTechnician => User.IsInRole(Roles.Technician);
    private DateTime Now => time.GetUtcNow().UtcDateTime;
    private Actor Me => new(UserId, IsTechnician);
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
        return Ok(new TicketPage(await Summaries(tickets, cancellationToken), query.Page, query.PageSize, count));
    }

    [HttpGet("board")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketBoard>> Board(CancellationToken cancellationToken)
    {
        const int ColumnSize = 50;
        var (now, week) = (Now, Now.AddDays(-7));
        IQueryable<Ticket> Column(TicketStatus status) => VisibleTickets().AsNoTracking().Where(ticket => ticket.Status == status);
        // Same rule as TicketWorkflow.Sla: a paused ticket is never breached.
        IOrderedQueryable<Ticket> ByUrgency(IQueryable<Ticket> tickets) =>
            tickets.OrderBy(ticket => ticket.PausedSince == null && ticket.DueAt < now ? 0 : 1).ThenBy(ticket => ticket.DueAt);

        var fresh = await Column(TicketStatus.New)
            .OrderBy(ticket => ticket.Priority == TicketPriority.High ? 0 : ticket.Priority == TicketPriority.Normal ? 1 : 2).ThenBy(ticket => ticket.CreatedAt)
            .Take(ColumnSize).ToListAsync(cancellationToken);
        var working = await ByUrgency(Column(TicketStatus.InProgress)).Take(ColumnSize).ToListAsync(cancellationToken);
        var waiting = await ByUrgency(Column(TicketStatus.WaitingOnEmployee)).Take(ColumnSize).ToListAsync(cancellationToken);
        var resolved = await VisibleTickets().AsNoTracking()
            .Where(ticket => (ticket.Status == TicketStatus.Resolved || ticket.Status == TicketStatus.Closed) && ticket.ResolvedAt >= week)
            .OrderByDescending(ticket => ticket.ResolvedAt).Take(ColumnSize).ToListAsync(cancellationToken);
        return Ok(new TicketBoard(await Summaries(fresh, cancellationToken), await Summaries(working, cancellationToken),
            await Summaries(waiting, cancellationToken), await Summaries(resolved, cancellationToken)));
    }

    [HttpGet("{id:guid}")]
    public async Task<ActionResult<TicketDetail>> Get(Guid id, CancellationToken cancellationToken)
    {
        var ticket = await VisibleTickets().AsNoTracking().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);
        return ticket is null ? NotFound() : Ok(await ToDetail(ticket, cancellationToken));
    }

    [HttpGet("/api/technicians")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TechnicianSummary[]>> Technicians(CancellationToken cancellationToken)
    {
        if (await CurrentUser(cancellationToken) is not { } user) return Unauthorized();
        return Ok(await TechniciansIn(user.WorkspaceId).OrderBy(user => user.DisplayName)
            .Select(user => new TechnicianSummary(user.Id, user.DisplayName, user.JobTitle)).ToArrayAsync(cancellationToken));
    }

    [HttpPost]
    [Authorize(Roles = Roles.Employee)]
    public async Task<ActionResult<TicketDetail>> Create(CreateTicketRequest request, CancellationToken cancellationToken)
    {
        // The workspace counter is a concurrency token: a concurrent create loses the race and retries once.
        for (var attempt = 0; attempt < 2; attempt++)
        {
            var now = Now;
            if (await CurrentUser(cancellationToken) is not { } user) return Unauthorized();
            var workspace = await database.Workspaces.SingleAsync(item => item.Id == user.WorkspaceId, cancellationToken);
            var ticket = new Ticket
            {
                WorkspaceId = workspace.Id,
                Number = workspace.NextTicketNumber++,
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                Category = request.Category!.Value,
                CreatedBy = user
            };
            TicketWorkflow.Open(ticket, user.Id, request.Impact!.Value, now);
            workspace.LastActivityAt = now;
            ticket.Activities.Add(new TicketActivity { TicketId = ticket.Id, WorkspaceId = workspace.Id, ActorId = user.Id, Action = TicketAction.Created, OccurredAt = now });
            database.Tickets.Add(ticket);
            foreach (var technicianId in await TechniciansIn(workspace.Id).Select(technician => technician.Id).ToListAsync(cancellationToken))
                Notify(ticket, NotificationKind.NewTicket, technicianId, now);
            var recipients = PendingRecipients();
            try { await database.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateConcurrencyException) when (attempt == 0)
            {
                database.ChangeTracker.Clear();
                continue;
            }
            await Publish(ticket, recipients, internalOnly: false, cancellationToken);
            return CreatedAtAction(nameof(Get), new { id = ticket.Id }, await ToDetail(ticket, cancellationToken));
        }
        return Problem(statusCode: 409, title: "The ticket could not be created.", detail: "Try again.");
    }

    [HttpPost("{id:guid}/claim")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Claim(Guid id, VersionRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.Claim(ticket, Me, now)) is { } rejected) return rejected;
        ticket.AssignedTo = await CurrentUser(cancellationToken);
        return await Save(ticket, now, cancellationToken, (TicketAction.Claimed, null));
    }

    [HttpPost("{id:guid}/assign")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Assign(Guid id, AssignRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var assignee = await TechniciansIn(ticket.WorkspaceId).SingleOrDefaultAsync(user => user.Id == request.AssigneeId, cancellationToken);
        if (assignee is null) return Problem(statusCode: 400, title: "The assignee must be a technician in this workspace.");
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.Assign(ticket, Me, assignee.Id, now)) is { } rejected) return rejected;
        ticket.AssignedTo = assignee;
        Notify(ticket, NotificationKind.Assigned, assignee.Id, now);
        return await Save(ticket, now, cancellationToken, (TicketAction.Assigned, assignee.DisplayName));
    }

    [HttpPost("{id:guid}/unassign")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Unassign(Guid id, VersionRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.Unassign(ticket, Me, now)) is { } rejected) return rejected;
        ticket.AssignedTo = null;
        return await Save(ticket, now, cancellationToken, (TicketAction.Unassigned, null));
    }

    [HttpPost("{id:guid}/triage")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Triage(Guid id, TriageRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var (priority, category, now) = (ticket.Priority, ticket.Category, Now);
        if (Reject(ticket, request.Version, TicketWorkflow.Triage(ticket, Me, request.Priority, request.Category, now)) is { } rejected) return rejected;
        var activities = new List<(TicketAction, string?)>();
        if (ticket.Priority != priority) activities.Add((TicketAction.PriorityChanged, $"{priority} → {ticket.Priority}"));
        if (ticket.Category != category) activities.Add((TicketAction.CategoryChanged, $"{category} → {ticket.Category}"));
        return activities.Count == 0
            ? Ok(await ToDetail(ticket, cancellationToken))
            : await Save(ticket, now, cancellationToken, [.. activities]);
    }

    [HttpPost("{id:guid}/request-info")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> RequestInfo(Guid id, RequestInfoRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.RequestInfo(ticket, Me, now)) is { } rejected) return rejected;
        var body = request.Body.Trim();
        database.TicketComments.Add(new TicketComment { TicketId = id, WorkspaceId = ticket.WorkspaceId, ActorId = UserId, Body = body, CreatedAt = now });
        Notify(ticket, NotificationKind.WaitingOnYou, ticket.CreatedById, now);
        return await Save(ticket, now, cancellationToken, (TicketAction.WaitingOnEmployee, body));
    }

    [HttpPost("{id:guid}/resolve")]
    [Authorize(Roles = Roles.Technician)]
    public async Task<ActionResult<TicketDetail>> Resolve(Guid id, ResolveRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.Resolve(ticket, Me, now)) is { } rejected) return rejected;
        ticket.ResolutionNote = request.Note.Trim();
        Notify(ticket, NotificationKind.Resolved, ticket.CreatedById, now);
        return await Save(ticket, now, cancellationToken, (TicketAction.Resolved, ticket.ResolutionNote));
    }

    [HttpPost("{id:guid}/confirm")]
    [Authorize(Roles = Roles.Employee)]
    public async Task<ActionResult<TicketDetail>> Confirm(Guid id, VersionRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.Confirm(ticket, Me, now)) is { } rejected) return rejected;
        Notify(ticket, NotificationKind.Closed, ticket.AssignedToId, now);
        return await Save(ticket, now, cancellationToken, (TicketAction.Closed, null));
    }

    [HttpPost("{id:guid}/reopen")]
    [Authorize(Roles = Roles.Employee)]
    public async Task<ActionResult<TicketDetail>> Reopen(Guid id, ReopenRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var now = Now;
        if (Reject(ticket, request.Version, TicketWorkflow.Reopen(ticket, Me, now)) is { } rejected) return rejected;
        Notify(ticket, NotificationKind.Reopened, ticket.AssignedToId, now);
        return await Save(ticket, now, cancellationToken, (TicketAction.Reopened, request.Reason.Trim()));
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<ActionResult<TicketDetail>> Comment(Guid id, CommentRequest request, CancellationToken cancellationToken)
    {
        var ticket = await Load(id, cancellationToken);
        if (ticket is null) return NotFound();
        var (wasWaiting, now) = (ticket.Status == TicketStatus.WaitingOnEmployee, Now);
        if (Reject(ticket, request.Version, TicketWorkflow.Reply(ticket, Me, request.Internal, now)) is { } rejected) return rejected;
        var body = request.Body.Trim();
        database.TicketComments.Add(new TicketComment { TicketId = id, WorkspaceId = ticket.WorkspaceId, ActorId = UserId, Body = body, IsInternal = request.Internal, CreatedAt = now });
        // Internal notes notify nobody; a public reply goes to the other party.
        if (!request.Internal) Notify(ticket, NotificationKind.Replied, UserId == ticket.CreatedById ? ticket.AssignedToId : ticket.CreatedById, now);
        var activities = new List<(TicketAction, string?)> { (request.Internal ? TicketAction.InternalNote : TicketAction.Commented, body) };
        if (wasWaiting && ticket.Status == TicketStatus.InProgress) activities.Add((TicketAction.Resumed, null));
        return await Save(ticket, now, cancellationToken, [.. activities]);
    }

    private Task<Ticket?> Load(Guid id, CancellationToken cancellationToken) =>
        VisibleTickets().SingleOrDefaultAsync(ticket => ticket.Id == id, cancellationToken);

    private Task<AppUser?> CurrentUser(CancellationToken cancellationToken) =>
        database.Users.SingleOrDefaultAsync(user => user.Id == UserId && user.WorkspaceId == database.CurrentWorkspaceId, cancellationToken);

    private IQueryable<AppUser> TechniciansIn(Guid workspaceId) =>
        from user in database.Users
        join userRole in database.UserRoles on user.Id equals userRole.UserId
        join role in database.Roles on userRole.RoleId equals role.Id
        where role.Name == Roles.Technician && user.WorkspaceId == workspaceId
        select user;

    // The actor is checked first (403/409/400); a stale version is only reported once the action itself was allowed.
    private ActionResult? Reject(Ticket ticket, long version, WorkflowOutcome outcome) => outcome switch
    {
        WorkflowOutcome.Forbidden => Forbid(),
        WorkflowOutcome.InvalidState => Changed(),
        WorkflowOutcome.InvalidInput => Problem(statusCode: 400, title: "The request is not valid."),
        _ => ticket.Version == version ? null : Changed()
    };

    private ActionResult Changed() => Problem(statusCode: 409, title: "This ticket has changed.", detail: "Refresh the ticket and review its current status before trying again.");

    private async Task<ActionResult<TicketDetail>> Save(Ticket ticket, DateTime now, CancellationToken cancellationToken, params (TicketAction Action, string? Note)[] activities)
    {
        ticket.Version++;
        ticket.UpdatedAt = now;
        foreach (var (action, note) in activities)
            database.TicketActivities.Add(new TicketActivity { TicketId = ticket.Id, WorkspaceId = ticket.WorkspaceId, ActorId = UserId, Action = action, Note = note, OccurredAt = now });
        var recipients = PendingRecipients();
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException) { return Changed(); }
        // Separate statement: the workspace row's concurrency token should only be contended by ticket creation.
        await database.Workspaces.Where(workspace => workspace.Id == ticket.WorkspaceId)
            .ExecuteUpdateAsync(set => set.SetProperty(workspace => workspace.LastActivityAt, now), cancellationToken);
        await Publish(ticket, recipients, activities.All(activity => activity.Action == TicketAction.InternalNote), cancellationToken);
        return Ok(await ToDetail(ticket, cancellationToken));
    }

    private async Task<TicketSummary[]> Summaries(IReadOnlyList<Ticket> tickets, CancellationToken cancellationToken)
    {
        var ids = tickets.Select(ticket => ticket.Id).ToArray();
        var counts = await database.TicketComments.Where(comment => ids.Contains(comment.TicketId) && (IsTechnician || !comment.IsInternal))
            .GroupBy(comment => comment.TicketId).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);
        var now = Now;
        return [.. tickets.Select(ticket => ToSummary(ticket, counts.GetValueOrDefault(ticket.Id), now))];
    }

    private void Notify(Ticket ticket, NotificationKind kind, string? recipientId, DateTime now)
    {
        if (recipientId is null || recipientId == UserId) return;
        database.Notifications.Add(new Notification { WorkspaceId = ticket.WorkspaceId, RecipientId = recipientId, TicketId = ticket.Id, Kind = kind, ActorId = UserId, CreatedAt = now });
    }

    private string[] PendingRecipients() =>
        [.. database.ChangeTracker.Entries<Notification>().Where(entry => entry.State == EntityState.Added).Select(entry => entry.Entity.RecipientId).Distinct()];

    private async Task Publish(Ticket ticket, string[] recipients, bool internalOnly, CancellationToken cancellationToken)
    {
        await live.TicketChangedAsync(ticket, internalOnly, cancellationToken);
        await live.NotificationsChangedAsync(recipients, cancellationToken);
    }

    private static string Reference(Ticket ticket) => $"HD-{ticket.Number:D4}";
    private static TicketPerson Person(AppUser user) => new(user.Id, user.DisplayName);
    private static TicketSummary ToSummary(Ticket ticket, int commentCount, DateTime now) => new(ticket.Id, Reference(ticket), ticket.Title,
        ticket.Category, ticket.Priority, ticket.Impact, ticket.Status, ticket.CreatedAt, ticket.UpdatedAt, ticket.DueAt,
        TicketWorkflow.Sla(ticket, now), commentCount, Person(ticket.CreatedBy), ticket.AssignedTo is null ? null : Person(ticket.AssignedTo));

    private async Task<TicketDetail> ToDetail(Ticket ticket, CancellationToken cancellationToken)
    {
        var comments = await database.TicketComments.Where(comment => comment.TicketId == ticket.Id && (IsTechnician || !comment.IsInternal))
            .Join(database.Users, comment => comment.ActorId, user => user.Id, (comment, user) => new { comment, user })
            .OrderBy(row => row.comment.CreatedAt).ThenBy(row => row.comment.Id)
            .Select(row => new CommentDetail(row.comment.Id, new TicketPerson(row.user.Id, row.user.DisplayName), row.comment.Body, row.comment.IsInternal, row.comment.CreatedAt)).ToArrayAsync(cancellationToken);
        var activities = await database.TicketActivities.Where(activity => activity.TicketId == ticket.Id && (IsTechnician || activity.Action != TicketAction.InternalNote))
            .Join(database.Users, activity => activity.ActorId, user => user.Id, (activity, user) => new { activity, user })
            .OrderByDescending(row => row.activity.OccurredAt).ThenByDescending(row => row.activity.Id)
            .Select(row => new ActivityDetail(row.activity.Id, new TicketPerson(row.user.Id, row.user.DisplayName), row.activity.Action, row.activity.Note, row.activity.OccurredAt)).ToArrayAsync(cancellationToken);
        return new(ticket.Id, Reference(ticket), ticket.Title, ticket.Description, ticket.Category, ticket.Priority, ticket.Impact,
            ticket.Status, ticket.CreatedAt, ticket.UpdatedAt, Person(ticket.CreatedBy), ticket.AssignedTo is null ? null : Person(ticket.AssignedTo),
            ticket.Version, ticket.ResolutionNote, ticket.ResolvedAt, ticket.ClosedAt, ticket.DueAt, TicketWorkflow.Sla(ticket, Now),
            TicketWorkflow.AllowedActions(ticket, Me), comments, activities);
    }
}
