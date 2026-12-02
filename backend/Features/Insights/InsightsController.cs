using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Features.Insights;

public sealed record OpenByStatus(int New, int InProgress, int Waiting);
public sealed record CategoryCount(TicketCategory Category, int Count);
public sealed record InsightsSummary(OpenByStatus OpenByStatus, int AtRisk, int Breached, int ResolvedLast7Days,
    double? AverageResolutionHoursLast7Days, IReadOnlyList<CategoryCount> TopCategories, int DeflectionsLast7Days);

[ApiController]
[Route("api/insights")]
[Authorize(Roles = Roles.Technician)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class InsightsController(HelpdeskDbContext database, TimeProvider time) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<InsightsSummary>> Get(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var week = now.AddDays(-7);
        var open = await database.Tickets.AsNoTracking()
            .Where(ticket => ticket.Status == TicketStatus.New || ticket.Status == TicketStatus.InProgress || ticket.Status == TicketStatus.WaitingOnEmployee)
            .ToListAsync(cancellationToken);
        var sla = open.Select(ticket => TicketWorkflow.Sla(ticket, now)).ToList();
        var resolved = await database.Tickets.AsNoTracking()
            .Where(ticket => (ticket.Status == TicketStatus.Resolved || ticket.Status == TicketStatus.Closed) && ticket.ResolvedAt >= week)
            .Select(ticket => new { ticket.CreatedAt, ResolvedAt = ticket.ResolvedAt!.Value }).ToListAsync(cancellationToken);
        var top = await database.Tickets.AsNoTracking().Where(ticket => ticket.CreatedAt >= now.AddDays(-30))
            .GroupBy(ticket => ticket.Category).Select(group => new CategoryCount(group.Key, group.Count()))
            .ToListAsync(cancellationToken);
        var deflections = await database.QuickFixDeflections.CountAsync(item => item.OccurredAt >= week, cancellationToken);

        return Ok(new InsightsSummary(
            new OpenByStatus(open.Count(t => t.Status == TicketStatus.New), open.Count(t => t.Status == TicketStatus.InProgress), open.Count(t => t.Status == TicketStatus.WaitingOnEmployee)),
            sla.Count(state => state == SlaState.AtRisk), sla.Count(state => state == SlaState.Breached),
            resolved.Count,
            // Wall-clock hours from report to resolution, so time spent waiting on the employee counts.
            resolved.Count == 0 ? null : Math.Round(resolved.Average(item => (item.ResolvedAt - item.CreatedAt).TotalHours), 1),
            [.. top.OrderByDescending(item => item.Count).ThenBy(item => item.Category).Take(3)],
            deflections));
    }
}
