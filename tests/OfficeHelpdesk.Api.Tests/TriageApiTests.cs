using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class TriageApiTests(HelpdeskFixture fixture)
{
    private async Task<(HttpClient Client, string Id)> Client(string email)
    {
        var client = fixture.CreateClient();
        var session = await (await ApiRequests.SignInAsync(client, email)).Content.ReadFromJsonAsync<JsonElement>();
        await ApiRequests.RefreshCsrfAsync(client);
        return (client, session.GetProperty("id").GetString()!);
    }

    private static async Task<JsonElement> Create(HttpClient employee, string impact = "MyTeam")
    {
        var response = await employee.PostAsJsonAsync("/api/tickets", new { title = $"Laptop {Guid.NewGuid()}", description = "Synthetic laptop issue.", category = "Hardware", impact });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string Url(JsonElement ticket) => $"/api/tickets/{ticket.GetProperty("id").GetString()}";
    private static long Version(JsonElement ticket) => ticket.GetProperty("version").GetInt64();
    private static string Status(JsonElement ticket) => ticket.GetProperty("status").GetString()!;
    private static DateTimeOffset Due(JsonElement ticket) => ticket.GetProperty("dueAt").GetDateTimeOffset();

    private static async Task<JsonElement> Act(HttpClient client, JsonElement ticket, string action, object? extra = null)
    {
        var response = await Send(client, ticket, action, extra);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Task<HttpResponseMessage> Send(HttpClient client, JsonElement ticket, string action, object? extra = null)
    {
        var body = new Dictionary<string, object?> { ["version"] = Version(ticket) };
        if (extra is not null)
            foreach (var property in extra.GetType().GetProperties())
                body[property.Name] = property.GetValue(extra);
        return client.PostAsJsonAsync($"{Url(ticket)}/{action}", body);
    }

    [Fact]
    public async Task Technician_can_assign_a_ticket_to_a_colleague()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (first, _) = await Client("technician.a@example.test");
        var (_, colleagueId) = await Client("technician.b@example.test");
        var ticket = await Create(employee);

        ticket = await Act(first, ticket, "assign", new { assigneeId = colleagueId });

        Assert.Equal("InProgress", Status(ticket));
        Assert.Equal(colleagueId, ticket.GetProperty("assignedTo").GetProperty("id").GetString());
        Assert.Contains(ticket.GetProperty("activities").EnumerateArray(), entry => entry.GetProperty("action").GetString() == "Assigned");
    }

    [Theory]
    [InlineData("employee.b@example.test")]
    [InlineData("missing-user-id")]
    public async Task Assigning_to_a_non_technician_or_unknown_user_returns_400_without_writes(string assignee)
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, _) = await Client("technician.a@example.test");
        var assigneeId = assignee.Contains('@') ? (await Client(assignee)).Id : assignee;
        var ticket = await Create(employee);

        var response = await Send(technician, ticket, "assign", new { assigneeId });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var saved = await technician.GetFromJsonAsync<JsonElement>(Url(ticket));
        Assert.Equal(Version(ticket), Version(saved));
        Assert.Equal("New", Status(saved));
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("assignedTo").ValueKind);
        Assert.Equal(1, saved.GetProperty("activities").GetArrayLength());
    }

    [Fact]
    public async Task Unassign_returns_the_ticket_to_new()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, _) = await Client("technician.a@example.test");
        var ticket = await Act(technician, await Create(employee), "claim");

        ticket = await Act(technician, ticket, "unassign");

        Assert.Equal("New", Status(ticket));
        Assert.Equal(JsonValueKind.Null, ticket.GetProperty("assignedTo").ValueKind);
        Assert.Contains("claim", ticket.GetProperty("allowedActions").EnumerateArray().Select(action => action.GetString()));
    }

    [Fact]
    public async Task Triage_priority_recomputes_the_due_date_and_records_the_change()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, _) = await Client("technician.a@example.test");
        var ticket = await Create(employee);
        Assert.Equal("Normal", ticket.GetProperty("priority").GetString());
        var created = ticket.GetProperty("createdAt").GetDateTimeOffset();
        Assert.Equal(created.AddHours(24), Due(ticket));

        ticket = await Act(technician, ticket, "triage", new { priority = "High", category = "Network" });

        Assert.Equal(created.AddHours(4), Due(ticket), TimeSpan.FromMilliseconds(1)); // created is not rounded; the stored value is microseconds
        Assert.Equal("Network", ticket.GetProperty("category").GetString());
        var notes = ticket.GetProperty("activities").EnumerateArray().ToDictionary(entry => entry.GetProperty("action").GetString()!, entry => entry.GetProperty("note").GetString());
        Assert.Equal("Normal → High", notes["PriorityChanged"]);
        Assert.Equal("Hardware → Network", notes["CategoryChanged"]);
        Assert.Equal(HttpStatusCode.BadRequest, (await Send(technician, ticket, "triage")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(employee, ticket, "triage", new { priority = "Low" })).StatusCode);
    }

    [Fact]
    public async Task Request_info_waits_on_the_employee_and_the_reporters_reply_resumes_the_ticket()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, _) = await Client("technician.a@example.test");
        var ticket = await Act(technician, await Create(employee), "claim");
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(employee, ticket, "request-info", new { body = "Not allowed" })).StatusCode);

        ticket = await Act(technician, ticket, "request-info", new { body = "Which laptop model is it?" });

        Assert.Equal("WaitingOnEmployee", Status(ticket));
        Assert.Equal("Paused", ticket.GetProperty("sla").GetString());
        Assert.Equal("Which laptop model is it?", Assert.Single(ticket.GetProperty("comments").EnumerateArray()).GetProperty("body").GetString());
        Assert.Equal(HttpStatusCode.Conflict, (await Send(technician, ticket, "request-info", new { body = "Again" })).StatusCode);

        var dueWhilePaused = Due(ticket);
        ticket = await Act(employee, ticket, "comments", new { body = "It is a ThinkPad T14." });

        Assert.Equal("InProgress", Status(ticket));
        Assert.True(Due(ticket) >= dueWhilePaused);
        Assert.Contains(ticket.GetProperty("activities").EnumerateArray(), entry => entry.GetProperty("action").GetString() == "Resumed");
    }

    [Fact]
    public async Task Internal_notes_are_invisible_to_the_employee()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, _) = await Client("technician.a@example.test");
        var (other, _) = await Client("technician.b@example.test");
        var ticket = await Create(employee);
        ticket = await Act(technician, ticket, "claim");
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(employee, ticket, "comments", new { body = "Sneaky", @internal = true })).StatusCode);

        ticket = await Act(other, ticket, "comments", new { body = "Reporter often forgets to plug in the dock.", @internal = true });
        ticket = await Act(technician, ticket, "comments", new { body = "Please check the dock cable.", @internal = false });

        var employeeView = await employee.GetFromJsonAsync<JsonElement>(Url(ticket));
        var comment = Assert.Single(employeeView.GetProperty("comments").EnumerateArray());
        Assert.False(comment.GetProperty("isInternal").GetBoolean());
        Assert.DoesNotContain(employeeView.GetProperty("activities").EnumerateArray(), entry => entry.GetProperty("action").GetString() == "InternalNote");
        Assert.DoesNotContain("forgets", employeeView.ToString());
        var employeeList = await employee.GetFromJsonAsync<JsonElement>($"/api/tickets?search={ticket.GetProperty("reference").GetString()}");
        Assert.Equal(1, Assert.Single(employeeList.GetProperty("items").EnumerateArray()).GetProperty("commentCount").GetInt32());

        var technicianView = await technician.GetFromJsonAsync<JsonElement>(Url(ticket));
        Assert.Equal(2, technicianView.GetProperty("comments").GetArrayLength());
        var technicianList = await technician.GetFromJsonAsync<JsonElement>($"/api/tickets?search={ticket.GetProperty("reference").GetString()}");
        Assert.Equal(2, Assert.Single(technicianList.GetProperty("items").EnumerateArray()).GetProperty("commentCount").GetInt32());
    }

    [Fact]
    public async Task Confirm_closes_the_ticket_and_every_later_mutation_returns_409()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, technicianId) = await Client("technician.a@example.test");
        var ticket = await Act(technician, await Create(employee), "claim");
        ticket = await Act(technician, ticket, "resolve", new { note = "Replaced the dock." });
        Assert.Equal(HttpStatusCode.Forbidden, (await Send(technician, ticket, "confirm")).StatusCode);

        ticket = await Act(employee, ticket, "confirm");

        Assert.Equal("Closed", Status(ticket));
        Assert.Equal(JsonValueKind.String, ticket.GetProperty("closedAt").ValueKind);
        Assert.Empty(ticket.GetProperty("allowedActions").EnumerateArray());
        foreach (var (client, action, extra) in new (HttpClient, string, object?)[]
        {
            (employee, "comments", new { body = "Thanks" }),
            (employee, "reopen", new { reason = "Broken again" }),
            (employee, "confirm", null),
            (technician, "comments", new { body = "Note", @internal = true }),
            (technician, "claim", null),
            (technician, "assign", new { assigneeId = technicianId }),
            (technician, "unassign", null),
            (technician, "triage", new { priority = "Low" }),
            (technician, "request-info", new { body = "Question" }),
            (technician, "resolve", new { note = "Again" })
        })
            Assert.Equal(HttpStatusCode.Conflict, (await Send(client, ticket, action, extra)).StatusCode);

        var saved = await employee.GetFromJsonAsync<JsonElement>(Url(ticket));
        Assert.Equal(Version(ticket), Version(saved));
    }

    [Fact]
    public async Task Reopen_gives_a_fresh_due_date()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, _) = await Client("technician.a@example.test");
        var original = await Act(technician, await Create(employee, "WholeOffice"), "claim");
        Assert.Equal("High", original.GetProperty("priority").GetString());
        var resolved = await Act(technician, original, "resolve", new { note = "Rebooted the switch." });
        Assert.Equal("None", resolved.GetProperty("sla").GetString());

        var reopened = await Act(employee, resolved, "reopen", new { reason = "Still offline." });

        Assert.Equal("InProgress", Status(reopened));
        Assert.True(Due(reopened) > Due(original));
        Assert.Equal("OnTrack", reopened.GetProperty("sla").GetString());
    }

    [Fact]
    public async Task Technicians_endpoint_lists_only_technicians_and_is_closed_to_employees()
    {
        var (employee, _) = await Client("employee.a@example.test");
        var (technician, technicianId) = await Client("technician.a@example.test");
        var (_, employeeId) = await Client("employee.b@example.test");

        var people = await technician.GetFromJsonAsync<JsonElement[]>("/api/technicians");

        Assert.Contains(people!, person => person.GetProperty("id").GetString() == technicianId);
        Assert.DoesNotContain(people!, person => person.GetProperty("id").GetString() == employeeId);
        Assert.All(people!, person => Assert.True(person.TryGetProperty("jobTitle", out _)));
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.GetAsync("/api/technicians")).StatusCode);
    }
}
