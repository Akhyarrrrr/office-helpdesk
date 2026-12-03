namespace OfficeHelpdesk.Api.Features.Notifications;

public enum NotificationKind { NewTicket, Assigned, Replied, WaitingOnYou, Resolved, Reopened, Closed }

public sealed class Notification
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public string RecipientId { get; set; } = string.Empty;
    public Guid TicketId { get; set; }
    public NotificationKind Kind { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    public DateTime? ReadAt { get; set; }
}
