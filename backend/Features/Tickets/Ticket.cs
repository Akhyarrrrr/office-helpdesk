using OfficeHelpdesk.Api.Features.Auth;

namespace OfficeHelpdesk.Api.Features.Tickets;

public enum TicketCategory { Printer, Network, ApplicationAccess }
public enum TicketPriority { Low, Normal, High }
public enum TicketStatus { Open, InProgress, Resolved }
public enum TicketAction { Created, Claimed, Commented, Resolved, Reopened }
public enum AssignmentFilter { All, Unassigned, Mine }

public sealed class Ticket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public long Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public TicketStatus Status { get; set; } = TicketStatus.Open;
    public string CreatedById { get; set; } = string.Empty;
    public AppUser CreatedBy { get; set; } = null!;
    public string? AssignedToId { get; set; }
    public AppUser? AssignedTo { get; set; }
    public long Version { get; set; } = 1;
    public string? ResolutionNote { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<TicketActivity> Activities { get; set; } = [];
}

public sealed class TicketActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public TicketAction Action { get; set; }
    public string? Note { get; set; }
    public DateTime OccurredAt { get; set; }
}

public sealed class TicketComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
