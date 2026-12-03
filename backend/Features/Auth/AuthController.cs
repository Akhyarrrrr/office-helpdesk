using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;

namespace OfficeHelpdesk.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(
    IAntiforgery antiforgery,
    IWebHostEnvironment environment,
    HelpdeskDbContext database,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("csrf")]
    public IActionResult Csrf()
    {
        var tokens = antiforgery.GetAndStoreTokens(HttpContext);
        Response.Cookies.Append("XSRF-TOKEN", tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            Secure = !environment.IsDevelopment(),
            SameSite = SameSiteMode.Lax,
            Path = "/",
            IsEssential = true
        });
        return NoContent();
    }

    [Authorize]
    [HttpGet("session")]
    public async Task<ActionResult<SessionUser>> Session()
    {
        var user = await users.GetUserAsync(User);
        return user is null ? Unauthorized() : Ok(await ToSessionAsync(user));
    }

    [AllowAnonymous]
    [HttpPost("login")]
    public async Task<ActionResult<SessionUser>> Login(LoginRequest request)
    {
        var user = await users.FindByEmailAsync(request.Email.Trim());
        if (user is null)
            return Problem(statusCode: 401, title: "Email or password is incorrect.");

        var result = await signIn.PasswordSignInAsync(user, request.Password, isPersistent: false, lockoutOnFailure: false);
        return result.Succeeded
            ? Ok(await ToSessionAsync(user))
            : Problem(statusCode: 401, title: "Email or password is incorrect.");
    }

    [Authorize]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout()
    {
        await signIn.SignOutAsync();
        return NoContent();
    }

    private Task<SessionUser> ToSessionAsync(AppUser user) => SessionUser.ForAsync(users, database, user);
}

public sealed record WorkspaceInfo(Guid Id, string Name, bool IsDemo);

public sealed record SessionUser(string Id, string DisplayName, string Email, string Role, string JobTitle, WorkspaceInfo Workspace)
{
    public static async Task<SessionUser> ForAsync(UserManager<AppUser> users, HelpdeskDbContext database, AppUser user)
    {
        var roles = await users.GetRolesAsync(user);
        var workspace = await database.Workspaces.SingleAsync(item => item.Id == user.WorkspaceId);
        return new(user.Id, user.DisplayName, user.Email!, roles.Single(), user.JobTitle, new(workspace.Id, workspace.Name, workspace.IsDemo));
    }
}
