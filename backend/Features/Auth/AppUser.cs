using Microsoft.AspNetCore.Identity;

namespace OfficeHelpdesk.Api.Features.Auth;

public sealed class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
    public string JobTitle { get; set; } = string.Empty;
    public Guid WorkspaceId { get; set; }
}

public static class Roles
{
    public const string Employee = "Employee";
    public const string Technician = "Technician";
}
