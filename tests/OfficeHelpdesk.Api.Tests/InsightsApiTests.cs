using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class InsightsApiTests(HelpdeskFixture fixture)
{
    [Fact]
    public async Task A_fresh_demo_workspace_reports_the_seeded_numbers()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Technician");

        var insights = await client.GetFromJsonAsync<JsonElement>("/api/insights");

        var open = insights.GetProperty("openByStatus");
        Assert.Equal(2, open.GetProperty("new").GetInt32());
        Assert.Equal(4, open.GetProperty("inProgress").GetInt32());
        Assert.Equal(1, open.GetProperty("waiting").GetInt32());
        Assert.Equal(2, insights.GetProperty("atRisk").GetInt32());
        Assert.Equal(1, insights.GetProperty("breached").GetInt32());
        Assert.Equal(5, insights.GetProperty("resolvedLast7Days").GetInt32());
        // Seeded resolution times: 42h, 6h, 3h, 2h, and 5h.
        Assert.Equal(11.6, insights.GetProperty("averageResolutionHoursLast7Days").GetDouble(), 1);
        var top = insights.GetProperty("topCategories").EnumerateArray().ToArray();
        Assert.Equal(3, top.Length);
        Assert.Equal("Software", top[0].GetProperty("category").GetString());
        Assert.Equal(3, top[0].GetProperty("count").GetInt32());
        Assert.All(top[1..], item => Assert.Equal(2, item.GetProperty("count").GetInt32()));
        Assert.Equal(DemoSeed.Deflections, insights.GetProperty("deflectionsLast7Days").GetInt32());
    }

    [Fact]
    public async Task Insights_follow_ticket_changes()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Technician");
        var board = await client.GetFromJsonAsync<JsonElement>("/api/tickets/board");
        var wifi = await client.GetFromJsonAsync<JsonElement>($"/api/tickets/{board.GetProperty("new")[0].GetProperty("id").GetString()}");

        await TicketCalls.ActAsync(client, wifi, "claim");

        var insights = await client.GetFromJsonAsync<JsonElement>("/api/insights");
        Assert.Equal(1, insights.GetProperty("openByStatus").GetProperty("new").GetInt32());
        Assert.Equal(5, insights.GetProperty("openByStatus").GetProperty("inProgress").GetInt32());
    }

    [Fact]
    public async Task Employees_cannot_read_insights()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Employee");

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/insights")).StatusCode);
    }
}
