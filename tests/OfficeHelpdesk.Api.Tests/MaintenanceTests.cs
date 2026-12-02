using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Maintenance;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class MaintenanceTests(HelpdeskFixture fixture)
{
    private Task RunAsync(DateTime now) => fixture.Factory.Services.GetRequiredService<MaintenanceService>().RunOnceAsync(now);

    private async Task<HttpClient> SignIn(string email)
    {
        var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client, email);
        await ApiRequests.RefreshCsrfAsync(client);
        return client;
    }

    private static async Task<JsonElement> Detail(HttpClient client, string url) =>
        await (await client.GetAsync(url)).Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task A_resolved_ticket_closes_after_three_days_and_not_a_minute_before()
    {
        using var employee = await SignIn("employee.a@example.test");
        using var technician = await SignIn("technician.a@example.test");
        var created = await (await employee.PostAsJsonAsync("/api/tickets", new { title = $"Monitor {Guid.NewGuid()}", description = "Flickers.", category = "Hardware", impact = "JustMe" })).Content.ReadFromJsonAsync<JsonElement>();
        var url = $"/api/tickets/{created.GetProperty("id").GetString()}";
        var claimed = await (await technician.PostAsJsonAsync(url + "/claim", new { version = 1 })).Content.ReadFromJsonAsync<JsonElement>();
        var resolved = await (await technician.PostAsJsonAsync(url + "/resolve", new { version = claimed.GetProperty("version").GetInt64(), note = "Replaced the cable." })).Content.ReadFromJsonAsync<JsonElement>();
        var resolvedAt = resolved.GetProperty("resolvedAt").GetDateTime();

        await RunAsync(resolvedAt.AddDays(3).AddMinutes(-1));
        Assert.Equal("Resolved", (await Detail(employee, url)).GetProperty("status").GetString());

        await RunAsync(resolvedAt.AddDays(3));
        var closed = await Detail(employee, url);
        Assert.Equal("Closed", closed.GetProperty("status").GetString());
        Assert.Contains(closed.GetProperty("activities").EnumerateArray(), activity => activity.GetProperty("action").GetString() == "AutoClosed");
        Assert.Empty(closed.GetProperty("allowedActions").EnumerateArray());
        Assert.Equal(resolved.GetProperty("version").GetInt64() + 1, closed.GetProperty("version").GetInt64());

        await RunAsync(resolvedAt.AddDays(4));
        Assert.Equal(closed.GetProperty("version").GetInt64(), (await Detail(employee, url)).GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task An_expired_demo_workspace_and_everything_in_it_is_deleted_and_sample_office_is_untouched()
    {
        using var client = fixture.CreateClient();
        var session = await ApiRequests.StartDemoSessionAsync(client);
        var workspaceId = session.GetProperty("workspace").GetProperty("id").GetGuid();

        async Task<int[]> Counts()
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();
            return
            [
                await database.Workspaces.CountAsync(item => item.Id == workspaceId),
                await database.Users.CountAsync(item => item.WorkspaceId == workspaceId),
                await database.Tickets.IgnoreQueryFilters().CountAsync(item => item.WorkspaceId == workspaceId),
                await database.TicketComments.IgnoreQueryFilters().CountAsync(item => item.WorkspaceId == workspaceId),
                await database.TicketActivities.IgnoreQueryFilters().CountAsync(item => item.WorkspaceId == workspaceId),
                await database.UserRoles.CountAsync(role => database.Users.Any(user => user.Id == role.UserId && user.WorkspaceId == workspaceId)),
                await database.Notifications.IgnoreQueryFilters().CountAsync(item => item.WorkspaceId == workspaceId),
                await database.QuickFixDeflections.IgnoreQueryFilters().CountAsync(item => item.WorkspaceId == workspaceId)
            ];
        }

        async Task<int> SampleOffice()
        {
            await using var scope = fixture.Factory.Services.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();
            return await database.Users.CountAsync(item => item.WorkspaceId == Workspace.SampleOfficeId)
                + await database.Tickets.IgnoreQueryFilters().CountAsync(item => item.WorkspaceId == Workspace.SampleOfficeId)
                + await database.Workspaces.CountAsync(item => item.Id == Workspace.SampleOfficeId);
        }

        var before = await Counts();
        Assert.Equal(1, before[0]);
        Assert.Equal(4, before[1]);
        Assert.All(before[2..5], count => Assert.True(count > 0));
        Assert.Equal(4, before[5]);
        Assert.All(before[6..], count => Assert.True(count > 0));
        var sample = await SampleOffice();

        await RunAsync(DateTime.UtcNow.AddHours(23));
        Assert.Equal(before, await Counts());

        await RunAsync(DateTime.UtcNow.AddHours(25));
        Assert.Equal(new int[8], await Counts());
        Assert.Equal(sample, await SampleOffice());

        await RunAsync(DateTime.UtcNow.AddHours(25));
        Assert.Equal(new int[8], await Counts());
        Assert.Equal(sample, await SampleOffice());
        using var legacy = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.OK, (await ApiRequests.SignInAsync(legacy, "employee.a@example.test")).StatusCode);
    }

    [Fact]
    public async Task Activity_keeps_a_demo_workspace_alive_until_a_day_after_the_last_action()
    {
        using var client = fixture.CreateClient();
        var workspaceId = (await ApiRequests.StartDemoSessionAsync(client)).GetProperty("workspace").GetProperty("id").GetGuid();
        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();
        var started = (await database.Workspaces.SingleAsync(item => item.Id == workspaceId)).LastActivityAt;

        var created = await client.PostAsJsonAsync("/api/tickets", new { title = "Fresh", description = "Just now.", category = "Other", impact = "JustMe" });
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var lastActivity = (await database.Workspaces.AsNoTracking().SingleAsync(item => item.Id == workspaceId)).LastActivityAt;
        Assert.True(lastActivity > started);

        await RunAsync(lastActivity.AddHours(24).AddMinutes(-1));
        Assert.Equal(1, await database.Workspaces.CountAsync(item => item.Id == workspaceId));
        await RunAsync(lastActivity.AddHours(24));
        Assert.Equal(0, await database.Workspaces.CountAsync(item => item.Id == workspaceId));
    }
}
