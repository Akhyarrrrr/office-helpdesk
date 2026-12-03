using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OfficeHelpdesk.Api.Data;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class BoardApiTests(HelpdeskFixture fixture)
{
    private static async Task<JsonElement> Board(HttpClient client)
    {
        var response = await client.GetAsync("/api/tickets/board");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string[] Titles(JsonElement board, string column) =>
        [.. board.GetProperty(column).EnumerateArray().Select(item => item.GetProperty("title").GetString()!)];

    [Fact]
    public async Task Columns_hold_the_right_tickets_in_urgency_order()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Technician");

        var board = await Board(client);

        Assert.Equal(["Meeting room Wi-Fi drops every few minutes", "Request: standing desk mat for the design corner"], Titles(board, "new"));
        Assert.Equal(
            ["VPN refuses to connect from home", "Finance printer jams on every invoice run", "Slack desktop app keeps asking me to sign in", "Need access to the Q4 campaign shared folder"],
            Titles(board, "inProgress"));
        Assert.Equal(["Laptop fan is loud and the case gets hot"], Titles(board, "waiting"));
        Assert.Equal(
            ["Excel closes when I open the budget workbook", "Second monitor not detected after docking", "Locked out after changing my password",
             "Accounting software license expired", "Cannot print from the design Mac"],
            Titles(board, "resolved"));
        Assert.Equal("Breached", board.GetProperty("inProgress")[0].GetProperty("sla").GetString());
        Assert.Equal("High", board.GetProperty("new")[0].GetProperty("priority").GetString());
    }

    [Fact]
    public async Task Resolved_covers_resolved_and_closed_tickets_from_the_last_seven_days_only()
    {
        using var client = fixture.CreateClient();
        var session = await ApiRequests.StartDemoSessionAsync(client, "Technician");
        var board = await Board(client);
        Assert.Equal("Resolved", board.GetProperty("resolved")[0].GetProperty("status").GetString());
        Assert.Contains(board.GetProperty("resolved").EnumerateArray(), item => item.GetProperty("status").GetString() == "Closed");

        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();
            var workspaceId = session.GetProperty("workspace").GetProperty("id").GetGuid();
            var stale = DateTime.UtcNow.AddDays(-8);
            await database.Tickets.IgnoreQueryFilters()
                .Where(ticket => ticket.WorkspaceId == workspaceId && ticket.Title == "Cannot print from the design Mac")
                .ExecuteUpdateAsync(set => set.SetProperty(ticket => ticket.ResolvedAt, stale));
        }

        Assert.DoesNotContain("Cannot print from the design Mac", Titles(await Board(client), "resolved"));
    }

    [Fact]
    public async Task A_column_never_returns_more_than_fifty_tickets()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Employee");
        for (var index = 0; index < 49; index++)
            await TicketCalls.CreateAsync(client, "Other", "JustMe");
        var arif = (await client.GetFromJsonAsync<JsonElement>("/api/demo/people")).EnumerateArray()
            .Single(person => person.GetProperty("displayName").GetString() == "Arif Rahman").GetProperty("id").GetString()!;
        await ApiRequests.SwitchAsync(client, arif);

        Assert.Equal(50, (await Board(client)).GetProperty("new").GetArrayLength());
    }

    [Fact]
    public async Task Employees_cannot_open_the_board()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Employee");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/tickets/board")).StatusCode);
    }
}
