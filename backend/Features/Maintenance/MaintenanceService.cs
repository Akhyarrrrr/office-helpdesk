using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Tickets;

namespace OfficeHelpdesk.Api.Features.Maintenance;

/// <summary>Auto-closes resolved tickets and deletes expired demo workspaces. Every run is idempotent.</summary>
public sealed class MaintenanceService(IServiceScopeFactory scopes, IConfiguration configuration, TimeProvider time, ILogger<MaintenanceService> logger) : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DemoLifetime = TimeSpan.FromHours(24);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!configuration.GetValue("Maintenance:Enabled", true)) return;
        using var timer = new PeriodicTimer(Interval);
        try
        {
            do
            {
                try { await RunOnceAsync(time.GetUtcNow().UtcDateTime, stoppingToken); }
                catch (Exception error) when (error is not OperationCanceledException)
                {
                    logger.LogError(error, "Maintenance run failed; it will be retried.");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { }
    }

    public async Task RunOnceAsync(DateTime now, CancellationToken cancellationToken = default)
    {
        await using var scope = scopes.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();
        await AutoCloseAsync(database, now, cancellationToken);
        await DeleteExpiredDemosAsync(database, now, cancellationToken);
    }

    private async Task AutoCloseAsync(HelpdeskDbContext database, DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now - TicketWorkflow.AutoCloseAfter;
        var tickets = await database.Tickets.IgnoreQueryFilters()
            .Where(ticket => ticket.Status == TicketStatus.Resolved && ticket.ResolvedAt <= cutoff).ToListAsync(cancellationToken);
        foreach (var ticket in tickets.Where(ticket => TicketWorkflow.TryAutoClose(ticket, now)))
        {
            ticket.Version++;
            ticket.UpdatedAt = now;
            // The assignee is the system actor, because a resolved ticket always has one.
            database.TicketActivities.Add(new TicketActivity
            {
                TicketId = ticket.Id,
                WorkspaceId = ticket.WorkspaceId,
                ActorId = ticket.AssignedToId ?? ticket.CreatedById,
                Action = TicketAction.AutoClosed,
                OccurredAt = now
            });
        }
        try { await database.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateConcurrencyException error)
        {
            // Someone confirmed or reopened a ticket meanwhile; the next run picks up what is still due.
            logger.LogInformation(error, "Auto-close skipped after a concurrent change.");
            database.ChangeTracker.Clear();
        }
    }

    private static async Task DeleteExpiredDemosAsync(HelpdeskDbContext database, DateTime now, CancellationToken cancellationToken)
    {
        var cutoff = now - DemoLifetime;
        var expired = await database.Workspaces.Where(workspace => workspace.IsDemo && workspace.LastActivityAt <= cutoff)
            .Select(workspace => workspace.Id).ToListAsync(cancellationToken);
        foreach (var id in expired)
        {
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
            var userIds = database.Users.Where(user => user.WorkspaceId == id).Select(user => user.Id);
            await database.Notifications.IgnoreQueryFilters().Where(item => item.WorkspaceId == id).ExecuteDeleteAsync(cancellationToken);
            await database.QuickFixDeflections.IgnoreQueryFilters().Where(item => item.WorkspaceId == id).ExecuteDeleteAsync(cancellationToken);
            await database.TicketComments.IgnoreQueryFilters().Where(item => item.WorkspaceId == id).ExecuteDeleteAsync(cancellationToken);
            await database.TicketActivities.IgnoreQueryFilters().Where(item => item.WorkspaceId == id).ExecuteDeleteAsync(cancellationToken);
            await database.Tickets.IgnoreQueryFilters().Where(item => item.WorkspaceId == id).ExecuteDeleteAsync(cancellationToken);
            await database.UserRoles.Where(item => userIds.Contains(item.UserId)).ExecuteDeleteAsync(cancellationToken);
            await database.UserClaims.Where(item => userIds.Contains(item.UserId)).ExecuteDeleteAsync(cancellationToken);
            await database.UserLogins.Where(item => userIds.Contains(item.UserId)).ExecuteDeleteAsync(cancellationToken);
            await database.UserTokens.Where(item => userIds.Contains(item.UserId)).ExecuteDeleteAsync(cancellationToken);
            await database.Users.Where(user => user.WorkspaceId == id).ExecuteDeleteAsync(cancellationToken);
            await database.Workspaces.Where(workspace => workspace.Id == id).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
        }
    }
}
