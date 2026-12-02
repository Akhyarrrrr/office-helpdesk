namespace OfficeHelpdesk.Api.Features.Workspaces;

public sealed class Workspace
{
    public static readonly Guid SampleOfficeId = Guid.Parse("00000000-0000-0000-0000-000000000001");

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public bool IsDemo { get; set; }
    public long NextTicketNumber { get; set; } = 1;
    public DateTime CreatedAt { get; set; }
    public DateTime LastActivityAt { get; set; }
}
