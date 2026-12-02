using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Features.Demo;

public sealed record StartDemoRequest([Required, RegularExpression("^(Employee|Technician)$")] string Role);
public sealed record SwitchDemoUserRequest([Required, StringLength(450)] string UserId);
public sealed record DemoPerson(string Id, string DisplayName, string JobTitle, string Role);

[ApiController]
[Route("api/demo")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DemoController(
    HelpdeskDbContext database,
    DemoWorkspaceFactory workspaces,
    UserManager<AppUser> users,
    SignInManager<AppUser> signIn,
    TimeProvider time) : ControllerBase
{
    [AllowAnonymous]
    [HttpPost("start")]
    [EnableRateLimiting("demo-start")]
    public async Task<ActionResult<SessionUser>> Start(StartDemoRequest request, CancellationToken cancellationToken)
    {
        var user = await workspaces.CreateAsync(request.Role, time.GetUtcNow().UtcDateTime, cancellationToken);
        await signIn.SignInAsync(user, isPersistent: false);
        return Ok(await SessionUser.ForAsync(users, database, user));
    }

    [Authorize]
    [HttpGet("people")]
    public async Task<ActionResult<DemoPerson[]>> People(CancellationToken cancellationToken)
    {
        if (await DemoWorkspaceId(cancellationToken) is not { } workspaceId) return NotFound();
        var people = await (from user in database.Users
                            join userRole in database.UserRoles on user.Id equals userRole.UserId
                            join role in database.Roles on userRole.RoleId equals role.Id
                            where user.WorkspaceId == workspaceId
                            orderby role.Name, user.DisplayName
                            select new DemoPerson(user.Id, user.DisplayName, user.JobTitle, role.Name!)).ToArrayAsync(cancellationToken);
        return Ok(people);
    }

    /// <summary>The client must fetch a new CSRF token afterwards: antiforgery tokens are bound to the signed-in user.</summary>
    [Authorize]
    [HttpPost("switch")]
    public async Task<ActionResult<SessionUser>> Switch(SwitchDemoUserRequest request, CancellationToken cancellationToken)
    {
        if (await DemoWorkspaceId(cancellationToken) is not { } workspaceId) return NotFound();
        var target = await database.Users.SingleOrDefaultAsync(user => user.Id == request.UserId && user.WorkspaceId == workspaceId, cancellationToken);
        if (target is null) return Forbid();
        await signIn.SignInAsync(target, isPersistent: false);
        return Ok(await SessionUser.ForAsync(users, database, target));
    }

    private async Task<Guid?> DemoWorkspaceId(CancellationToken cancellationToken)
    {
        var id = database.CurrentWorkspaceId;
        var isDemo = id is not null && await database.Workspaces.AnyAsync(workspace => workspace.Id == id && workspace.IsDemo, cancellationToken);
        return isDemo ? id : null;
    }
}
