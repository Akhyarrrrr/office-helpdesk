using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace OfficeHelpdesk.Api.Features.Auth;

[ApiController]
[Route("api/auth")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AuthController(
    IAntiforgery antiforgery,
    IWebHostEnvironment environment,
    IConfiguration configuration,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn) : ControllerBase
{
    [AllowAnonymous]
    [HttpGet("demo-access")]
    public async Task<ActionResult<DemoAccess>> GetDemoAccess()
    {
        if (!configuration.GetValue<bool>("DemoAccounts:ExposeCredentials"))
            return NoContent();

        var password = configuration["DemoAccounts:Password"];
        if (string.IsNullOrWhiteSpace(password))
            return Problem(statusCode: 503, title: "Demo access is unavailable.");

        var accounts = new List<DemoAccount>();
        foreach (var account in DemoSeeder.Accounts)
        {
            var user = await users.FindByEmailAsync(account.Email);
            if (user is not null && await users.CheckPasswordAsync(user, password)
                && await users.IsInRoleAsync(user, account.Role))
                accounts.Add(account with { Name = user.DisplayName });
        }

        return accounts.Count == 0 ? NoContent() : Ok(new DemoAccess(password, accounts));
    }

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

    private async Task<SessionUser> ToSessionAsync(AppUser user)
    {
        var roles = await users.GetRolesAsync(user);
        return new SessionUser(user.Id, user.DisplayName, user.Email!, roles.Single());
    }
}

public sealed record SessionUser(string Id, string DisplayName, string Email, string Role);
