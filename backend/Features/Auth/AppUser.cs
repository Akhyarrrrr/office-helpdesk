using Microsoft.AspNetCore.Identity;

namespace OfficeHelpdesk.Api.Features.Auth;

public sealed class AppUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;
}

public static class Roles
{
    public const string Employee = "Employee";
    public const string Technician = "Technician";
}
