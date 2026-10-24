using System.ComponentModel.DataAnnotations;

namespace OfficeHelpdesk.Api.Features.Tickets;

public sealed record CreateTicketRequest(
    [Required, StringLength(120)] string Title,
    [Required, StringLength(4000)] string Description,
    [Required, EnumDataType(typeof(TicketCategory))] TicketCategory? Category,
    [EnumDataType(typeof(TicketPriority))] TicketPriority Priority = TicketPriority.Normal);

public sealed class TicketListQuery
{
    [Range(1, int.MaxValue)] public int Page { get; init; } = 1;
    [Range(1, 50)] public int PageSize { get; init; } = 20;
    [StringLength(120)] public string? Search { get; init; }
    [EnumDataType(typeof(TicketStatus))] public TicketStatus? Status { get; init; }
    [EnumDataType(typeof(TicketCategory))] public TicketCategory? Category { get; init; }
    [EnumDataType(typeof(TicketPriority))] public TicketPriority? Priority { get; init; }
    [EnumDataType(typeof(AssignmentFilter))] public AssignmentFilter Assignment { get; init; } = AssignmentFilter.All;
}

public sealed record VersionRequest([Range(1, long.MaxValue)] long Version);
public sealed record ResolveRequest([Range(1, long.MaxValue)] long Version, [Required, StringLength(4000)] string Note);
public sealed record ReopenRequest([Range(1, long.MaxValue)] long Version, [Required, StringLength(4000)] string Reason);
public sealed record CommentRequest([Range(1, long.MaxValue)] long Version, [Required, StringLength(4000)] string Body);
public sealed record TicketPerson(string Id, string DisplayName);
public sealed record CommentDetail(Guid Id, TicketPerson Actor, string Body, DateTime CreatedAt);
public sealed record ActivityDetail(Guid Id, TicketPerson Actor, TicketAction Action, string? Note, DateTime OccurredAt);

public sealed record TicketSummary(Guid Id, string Reference, string Title, TicketCategory Category,
    TicketPriority Priority, TicketStatus Status, DateTime CreatedAt, DateTime UpdatedAt,
    TicketPerson CreatedBy, TicketPerson? AssignedTo);

public sealed record TicketDetail(Guid Id, string Reference, string Title, string Description,
    TicketCategory Category, TicketPriority Priority, TicketStatus Status, DateTime CreatedAt, DateTime UpdatedAt,
    TicketPerson CreatedBy, TicketPerson? AssignedTo, long Version, string? ResolutionNote, DateTime? ResolvedAt,
    IReadOnlyList<CommentDetail> Comments, IReadOnlyList<ActivityDetail> Activities);

public sealed record TicketPage(IReadOnlyList<TicketSummary> Items, int Page, int PageSize, int TotalCount);
