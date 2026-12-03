using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class QuickFixApiTests(HelpdeskFixture fixture)
{
    private static async Task<JsonElement[]> List(HttpClient client, string query = "")
    {
        var response = await client.GetAsync("/api/quick-fixes" + query);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return [.. (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray()];
    }

    private static async Task<int> Deflections(HttpClient client) =>
        (await client.GetFromJsonAsync<JsonElement>("/api/insights")).GetProperty("deflectionsLast7Days").GetInt32();

    private async Task<(HttpClient Client, string Key)> DemoEmployeeWithKey()
    {
        var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client);
        return (client, (await List(client, "?category=Printer"))[0].GetProperty("key").GetString()!);
    }

    [Fact]
    public async Task Listing_by_category_returns_two_or_three_fixes_with_steps_for_any_role()
    {
        using var employee = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(employee, "Employee");
        using var technician = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(technician, "Technician");

        foreach (var client in new[] { employee, technician })
            foreach (var category in new[] { "Hardware", "Software", "AccountAccess", "Network", "Printer", "Other" })
            {
                var fixes = await List(client, "?category=" + category);
                Assert.InRange(fixes.Length, 2, 3);
                Assert.All(fixes, item =>
                {
                    Assert.Equal(category, item.GetProperty("category").GetString());
                    Assert.False(string.IsNullOrWhiteSpace(item.GetProperty("title").GetString()));
                    Assert.NotEmpty(item.GetProperty("steps").EnumerateArray());
                });
            }
    }

    [Fact]
    public async Task Listing_without_a_category_returns_the_whole_catalog_with_unique_keys()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client);

        var all = await List(client);

        Assert.Equal(all.Length, all.Select(item => item.GetProperty("key").GetString()).Distinct().Count());
        Assert.Equal(6, all.Select(item => item.GetProperty("category").GetString()).Distinct().Count());
    }

    [Fact]
    public async Task An_unknown_category_is_rejected_and_anonymous_callers_are_unauthorized()
    {
        using var client = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/quick-fixes")).StatusCode);
        await ApiRequests.StartDemoSessionAsync(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/quick-fixes?category=Nope")).StatusCode);
    }

    [Fact]
    public async Task Marking_a_fix_as_worked_records_a_deflection_that_insights_count()
    {
        var (employee, key) = await DemoEmployeeWithKey();
        using var _ = employee;
        var people = await employee.GetFromJsonAsync<JsonElement>("/api/demo/people");
        var arif = people.EnumerateArray().Single(person => person.GetProperty("displayName").GetString() == "Arif Rahman").GetProperty("id").GetString()!;

        var response = await employee.PostAsync($"/api/quick-fixes/{key}/worked", null);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await ApiRequests.SwitchAsync(employee, arif)).StatusCode);
        Assert.Equal(DemoSeed.Deflections + 1, await Deflections(employee));
    }

    [Fact]
    public async Task A_technician_cannot_mark_a_fix_as_worked()
    {
        var (employee, key) = await DemoEmployeeWithKey();
        using var _ = employee;
        var people = await employee.GetFromJsonAsync<JsonElement>("/api/demo/people");
        var arif = people.EnumerateArray().Single(person => person.GetProperty("displayName").GetString() == "Arif Rahman").GetProperty("id").GetString()!;
        await ApiRequests.SwitchAsync(employee, arif);

        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsync($"/api/quick-fixes/{key}/worked", null)).StatusCode);
        Assert.Equal(DemoSeed.Deflections, await Deflections(employee));
    }

    [Fact]
    public async Task Marking_an_unknown_fix_as_worked_returns_404()
    {
        var (employee, _) = await DemoEmployeeWithKey();
        using var _ = employee;

        Assert.Equal(HttpStatusCode.NotFound, (await employee.PostAsync("/api/quick-fixes/no-such-fix/worked", null)).StatusCode);
    }
}

internal static class DemoSeed
{
    public const int Deflections = 6;
}
