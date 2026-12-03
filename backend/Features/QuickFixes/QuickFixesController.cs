using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Features.QuickFixes;

[ApiController]
[Route("api/quick-fixes")]
[Authorize(Roles = Roles.Employee + "," + Roles.Technician)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class QuickFixesController(HelpdeskDbContext database, TimeProvider time) : ControllerBase
{
    [HttpGet]
    public ActionResult<IReadOnlyList<QuickFix>> List([FromQuery, EnumDataType(typeof(TicketCategory))] TicketCategory? category) =>
        Ok(QuickFixCatalog.All.Where(item => category is null || item.Category == category).ToArray());

    [HttpPost("{key}/worked")]
    [Authorize(Roles = Roles.Employee)]
    public async Task<IActionResult> Worked(string key, CancellationToken cancellationToken)
    {
        if (QuickFixCatalog.Find(key) is not { } fix) return NotFound();
        if (database.CurrentWorkspaceId is not { } workspaceId) return Unauthorized();
        var now = time.GetUtcNow().UtcDateTime;
        database.QuickFixDeflections.Add(new QuickFixDeflection { WorkspaceId = workspaceId, Category = fix.Category, ArticleKey = fix.Key, OccurredAt = now });
        await database.SaveChangesAsync(cancellationToken);
        await database.Workspaces.Where(workspace => workspace.Id == workspaceId)
            .ExecuteUpdateAsync(set => set.SetProperty(workspace => workspace.LastActivityAt, now), cancellationToken);
        return NoContent();
    }
}
