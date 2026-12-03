using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class DemoApiTests(HelpdeskFixture fixture)
{
    private static async Task<string> PersonId(HttpClient client, string name)
    {
        var people = await (await client.GetAsync("/api/demo/people")).Content.ReadFromJsonAsync<JsonElement>();
        return people.EnumerateArray().Single(person => person.GetProperty("displayName").GetString() == name).GetProperty("id").GetString()!;
    }

    [Fact]
    public async Task Starting_as_an_employee_signs_in_as_Maya_with_a_populated_workspace()
    {
        using var client = fixture.CreateClient();
        var session = await ApiRequests.StartDemoSessionAsync(client, "Employee");

        Assert.Equal("Maya Chen", session.GetProperty("displayName").GetString());
        Assert.Equal("Employee", session.GetProperty("role").GetString());
        Assert.Equal("Marketing Lead", session.GetProperty("jobTitle").GetString());
        Assert.True(session.GetProperty("workspace").GetProperty("isDemo").GetBoolean());
        Assert.Equal("Northwind Studio", session.GetProperty("workspace").GetProperty("name").GetString());
        Assert.Matches(@"^maya\.[0-9a-f]{8}@demo\.example\.test$", session.GetProperty("email").GetString());

        var tickets = (await ApiRequests.ListAsync(client)).EnumerateArray().ToArray();
        Assert.NotEmpty(tickets);
        foreach (var status in new[] { "WaitingOnEmployee", "Resolved", "InProgress" })
            Assert.Contains(tickets, ticket => ticket.GetProperty("status").GetString() == status);
        Assert.All(tickets, ticket => Assert.Equal("Maya Chen", ticket.GetProperty("createdBy").GetProperty("displayName").GetString()));
    }

    [Fact]
    public async Task Starting_as_a_technician_signs_in_as_Arif_and_the_queue_has_a_new_high_ticket()
    {
        using var client = fixture.CreateClient();
        var session = await ApiRequests.StartDemoSessionAsync(client, "Technician");

        Assert.Equal("Arif Rahman", session.GetProperty("displayName").GetString());
        Assert.Equal("Technician", session.GetProperty("role").GetString());
        var queue = (await ApiRequests.ListAsync(client, "&status=New&assignment=Unassigned")).EnumerateArray().ToArray();
        Assert.Contains(queue, ticket => ticket.GetProperty("priority").GetString() == "High");
        var all = (await ApiRequests.ListAsync(client)).EnumerateArray().ToArray();
        Assert.Equal(12, all.Length);
        Assert.Contains(all, ticket => ticket.GetProperty("sla").GetString() == "AtRisk");
        Assert.Contains(all, ticket => ticket.GetProperty("sla").GetString() == "Breached");
        Assert.Equal(4, all.Count(ticket => ticket.GetProperty("status").GetString() == "Closed"));
    }

    [Fact]
    public async Task The_seeded_internal_note_is_visible_to_technicians_and_hidden_from_employees()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client, "Technician");
        var withNote = new List<string>();
        foreach (var ticket in (await ApiRequests.ListAsync(client)).EnumerateArray())
        {
            var id = ticket.GetProperty("id").GetString()!;
            var detail = await (await client.GetAsync($"/api/tickets/{id}")).Content.ReadFromJsonAsync<JsonElement>();
            if (detail.GetProperty("comments").EnumerateArray().Any(comment => comment.GetProperty("isInternal").GetBoolean())) withNote.Add(id);
        }
        Assert.NotEmpty(withNote);

        var employees = new[] { await PersonId(client, "Maya Chen"), await PersonId(client, "Daniel Okafor") };
        foreach (var employee in employees)
        {
            Assert.Equal(HttpStatusCode.OK, (await ApiRequests.SwitchAsync(client, employee)).StatusCode);
            foreach (var id in withNote)
            {
                var response = await client.GetAsync($"/api/tickets/{id}");
                if (response.StatusCode != HttpStatusCode.OK) continue;
                var detail = await response.Content.ReadFromJsonAsync<JsonElement>();
                Assert.DoesNotContain(detail.GetProperty("comments").EnumerateArray(), comment => comment.GetProperty("isInternal").GetBoolean());
                Assert.DoesNotContain(detail.GetProperty("activities").EnumerateArray(), activity => activity.GetProperty("action").GetString() == "InternalNote");
            }
        }
    }

    [Fact]
    public async Task Starting_with_an_unknown_role_is_rejected()
    {
        using var client = fixture.CreateClient();
        var response = await ApiRequests.StartDemoAsync(client, "Administrator");
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
    }

    [Fact]
    public async Task Starting_without_a_csrf_token_is_rejected()
    {
        using var client = fixture.CreateClient();
        var response = await client.PostAsJsonAsync("/api/demo/start", new { role = "Employee" });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task People_lists_the_four_seeded_users()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client);

        var people = (await (await client.GetAsync("/api/demo/people")).Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToArray();

        Assert.Equal(4, people.Length);
        Assert.Equal(2, people.Count(person => person.GetProperty("role").GetString() == "Employee"));
        Assert.Equal(2, people.Count(person => person.GetProperty("role").GetString() == "Technician"));
        Assert.Contains(people, person => person.GetProperty("jobTitle").GetString() == "Finance Analyst");
    }

    [Fact]
    public async Task Switching_to_Arif_allows_a_mutation_after_a_csrf_refresh()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client);
        var arif = await PersonId(client, "Arif Rahman");

        var response = await ApiRequests.SwitchAsync(client, arif);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Technician", (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("role").GetString());
        var ticket = (await ApiRequests.ListAsync(client, "&status=New&assignment=Unassigned")).EnumerateArray().First();
        var detail = await (await client.GetAsync($"/api/tickets/{ticket.GetProperty("id").GetString()}")).Content.ReadFromJsonAsync<JsonElement>();
        var claim = await client.PostAsJsonAsync($"/api/tickets/{detail.GetProperty("id").GetString()}/claim", new { version = detail.GetProperty("version").GetInt64() });
        Assert.Equal(HttpStatusCode.OK, claim.StatusCode);
        Assert.Equal(arif, (await claim.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("assignedTo").GetProperty("id").GetString());
    }

    [Fact]
    public async Task A_mutation_with_the_csrf_token_from_before_a_switch_is_rejected()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client);
        var arif = await PersonId(client, "Arif Rahman");
        Assert.Equal(HttpStatusCode.OK, (await client.PostAsJsonAsync("/api/demo/switch", new { userId = arif })).StatusCode);

        var stale = await client.PostAsJsonAsync("/api/tickets/00000000-0000-0000-0000-000000000000/claim", new { version = 1 });

        Assert.Equal(HttpStatusCode.BadRequest, stale.StatusCode);
    }

    [Fact]
    public async Task Sample_office_accounts_cannot_use_the_demo_endpoints()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client, "technician.a@example.test");
        await ApiRequests.RefreshCsrfAsync(client);

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/demo/people")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PostAsJsonAsync("/api/demo/switch", new { userId = "anyone" })).StatusCode);
    }

    [Fact]
    public async Task The_demo_endpoints_require_a_session()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.RefreshCsrfAsync(client);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/demo/people")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.PostAsJsonAsync("/api/demo/switch", new { userId = "x" })).StatusCode);
    }

    [Fact]
    public async Task Demo_users_cannot_sign_in_with_any_password()
    {
        using var client = fixture.CreateClient();
        var email = (await ApiRequests.StartDemoSessionAsync(client)).GetProperty("email").GetString();

        using var anonymous = fixture.CreateClient();
        await ApiRequests.RefreshCsrfAsync(anonymous);
        foreach (var password in new[] { HelpdeskFixture.DemoPassword, "password", "Demo9!anything-else", "x" })
        {
            var response = await anonymous.PostAsJsonAsync("/api/auth/login", new { email, password });
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }
    }

    [Fact]
    public async Task Starting_more_often_than_the_limit_from_one_address_returns_429()
    {
        await using var limited = new HelpdeskFactory(fixture.ConnectionString, demoPermitLimit: 3);
        HttpClient NewClient() => limited.CreateClient(new() { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });

        for (var attempt = 0; attempt < 3; attempt++)
        {
            using var client = NewClient();
            Assert.Equal(HttpStatusCode.OK, (await ApiRequests.StartDemoAsync(client, "Employee")).StatusCode);
        }

        using var fourth = NewClient();
        var response = await ApiRequests.StartDemoAsync(fourth, "Employee");
        Assert.Equal(HttpStatusCode.TooManyRequests, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
