using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using OfficeHelpdesk.Api.Features.Auth;

namespace OfficeHelpdesk.Api.Features.Workspaces;

public static class WorkspaceClaims
{
    public const string WorkspaceId = "workspace_id";
}

/// <summary>Adds the workspace claim at sign-in. Cookies issued before this existed lack it and see no data.</summary>
public sealed class AppUserClaimsFactory(UserManager<AppUser> users, RoleManager<IdentityRole> roles, IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<AppUser, IdentityRole>(users, roles, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(AppUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim(WorkspaceClaims.WorkspaceId, user.WorkspaceId.ToString()));
        return identity;
    }
}
