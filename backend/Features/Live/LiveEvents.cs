using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Features.Live;

/// <summary>Pushes ID-only events after a save. Clients refetch through the normal API, so authorization stays there.</summary>
public sealed class LiveEvents(IHubContext<HelpdeskHub> hub, HelpdeskDbContext database, ILogger<LiveEvents> logger)
{
    /// <param name="ticket">The ticket after the save.</param>
    /// <param name="internalOnly">An internal note: technicians hear about it, the reporter does not.</param>
    public Task TicketChangedAsync(Ticket ticket, bool internalOnly, CancellationToken cancellationToken) => Safe(async () =>
    {
        var groups = new List<string> { HelpdeskHub.TechniciansGroup(ticket.WorkspaceId) };
        if (!internalOnly)
        {
            groups.Add(HelpdeskHub.UserGroup(ticket.CreatedById));
            if (ticket.AssignedToId is not null) groups.Add(HelpdeskHub.UserGroup(ticket.AssignedToId));
        }
        await hub.Clients.Groups(groups).SendAsync("ticketChanged", new { ticketId = ticket.Id, version = ticket.Version }, cancellationToken);
    });

    public Task NotificationsChangedAsync(IReadOnlyCollection<string> recipientIds, CancellationToken cancellationToken) => Safe(async () =>
    {
        if (recipientIds.Count == 0) return;
        var counts = await database.Notifications.Where(item => recipientIds.Contains(item.RecipientId) && item.ReadAt == null)
            .GroupBy(item => item.RecipientId).Select(group => new { group.Key, Count = group.Count() })
            .ToDictionaryAsync(group => group.Key, group => group.Count, cancellationToken);
        foreach (var id in recipientIds)
            await hub.Clients.Group(HelpdeskHub.UserGroup(id)).SendAsync("notificationsChanged", new { unreadCount = counts.GetValueOrDefault(id) }, cancellationToken);
    });

    // The write has already committed, so a failed push must not turn into a failed request.
    private async Task Safe(Func<Task> push)
    {
        try { await push(); }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            logger.LogWarning(error, "A live event could not be delivered.");
        }
    }
}
