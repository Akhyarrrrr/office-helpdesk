using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;

namespace OfficeHelpdesk.Api.Features.Notifications;

public sealed record NotificationItem(Guid Id, NotificationKind Kind, Guid TicketId, string TicketReference, string TicketTitle, string ActorName, DateTime CreatedAt, bool Read);
public sealed record NotificationInbox(int UnreadCount, IReadOnlyList<NotificationItem> Items);
public sealed record MarkReadRequest([Required, MaxLength(200)] Guid[] Ids);
public sealed record UnreadSummary(int UnreadCount);

[ApiController]
[Route("api/notifications")]
[Authorize(Roles = Roles.Employee + "," + Roles.Technician)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class NotificationsController(HelpdeskDbContext database, TimeProvider time) : ControllerBase
{
    private string UserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<ActionResult<NotificationInbox>> List(CancellationToken cancellationToken)
    {
        var rows = await (from notification in database.Notifications
                          join ticket in database.Tickets on notification.TicketId equals ticket.Id
                          join actor in database.Users on notification.ActorId equals actor.Id
                          where notification.RecipientId == UserId
                          orderby notification.CreatedAt descending, notification.Id descending
                          select new { notification, ticket.Number, ticket.Title, actor.DisplayName })
            .Take(20).ToArrayAsync(cancellationToken);
        var items = rows.Select(row => new NotificationItem(row.notification.Id, row.notification.Kind, row.notification.TicketId,
            $"HD-{row.Number:D4}", row.Title, row.DisplayName, row.notification.CreatedAt, row.notification.ReadAt is not null)).ToArray();
        return Ok(new NotificationInbox(await Unread(cancellationToken), items));
    }

    /// <summary>An empty list marks everything as read. Ids that belong to someone else are ignored.</summary>
    [HttpPost("read")]
    public async Task<ActionResult<UnreadSummary>> MarkRead(MarkReadRequest request, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        await database.Notifications.Where(item => item.RecipientId == UserId && item.ReadAt == null && (request.Ids.Length == 0 || request.Ids.Contains(item.Id)))
            .ExecuteUpdateAsync(set => set.SetProperty(item => item.ReadAt, now), cancellationToken);
        return Ok(new UnreadSummary(await Unread(cancellationToken)));
    }

    private Task<int> Unread(CancellationToken cancellationToken) =>
        database.Notifications.CountAsync(item => item.RecipientId == UserId && item.ReadAt == null, cancellationToken);
}
