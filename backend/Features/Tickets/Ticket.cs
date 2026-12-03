using OfficeHelpdesk.Api.Features.Auth;

namespace OfficeHelpdesk.Api.Features.Tickets;

public enum TicketCategory { Hardware, Software, AccountAccess, Network, Printer, Other }
public enum TicketPriority { Low, Normal, High }
public enum TicketImpact { JustMe, MyTeam, WholeOffice }
public enum TicketStatus { New, InProgress, WaitingOnEmployee, Resolved, Closed }
public enum TicketAction
{
    Created, Claimed, Assigned, Unassigned, PriorityChanged, CategoryChanged, Commented, InternalNote,
    WaitingOnEmployee, Resumed, Resolved, Reopened, Closed, AutoClosed
}
public enum AssignmentFilter { All, Unassigned, Mine }

public sealed class Ticket
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public long Number { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public TicketCategory Category { get; set; }
    public TicketPriority Priority { get; set; } = TicketPriority.Normal;
    public TicketImpact Impact { get; set; } = TicketImpact.MyTeam;
    public TicketStatus Status { get; set; } = TicketStatus.New;
    public string CreatedById { get; set; } = string.Empty;
    public AppUser CreatedBy { get; set; } = null!;
    public string? AssignedToId { get; set; }
    public AppUser? AssignedTo { get; set; }
    public long Version { get; set; } = 1;
    public string? ResolutionNote { get; set; }
    public DateTime? ResolvedAt { get; set; }
    public DateTime? ClosedAt { get; set; }
    public DateTime? DueAt { get; set; }
    public DateTime SlaStartedAt { get; set; }
    public DateTime? PausedSince { get; set; }
    public long TotalPausedTicks { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<TicketActivity> Activities { get; set; } = [];
}

public sealed class TicketActivity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public TicketAction Action { get; set; }
    public string? Note { get; set; }
    public DateTime OccurredAt { get; set; }
}

public sealed class TicketComment
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid TicketId { get; set; }
    public Guid WorkspaceId { get; set; }
    public string ActorId { get; set; } = string.Empty;
    public string Body { get; set; } = string.Empty;
    public bool IsInternal { get; set; }
    public DateTime CreatedAt { get; set; }
}
