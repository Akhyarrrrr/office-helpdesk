using Microsoft.AspNetCore.Mvc;
using OfficeHelpdesk.Api.Data;

namespace OfficeHelpdesk.Api.Features.Health;

[ApiController]
[Route("health")]
public sealed class HealthController(HelpdeskDbContext database) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken cancellationToken)
        => await database.Database.CanConnectAsync(cancellationToken)
            ? Ok(new { status = "healthy" })
            : Problem(statusCode: 503, title: "Database is unavailable.");
}
