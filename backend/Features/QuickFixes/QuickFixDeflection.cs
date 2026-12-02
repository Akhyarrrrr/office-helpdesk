using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Features.QuickFixes;

/// <summary>One employee saying a quick fix solved their problem, so no ticket was needed.</summary>
public sealed class QuickFixDeflection
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid WorkspaceId { get; set; }
    public TicketCategory Category { get; set; }
    public string ArticleKey { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
}
