using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using OfficeHelpdesk.Api.Data;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class WorkflowApiTests(HelpdeskFixture fixture)
{
    private async Task<HttpClient> Client(string email)
    {
        var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client, email);
        await ApiRequests.RefreshCsrfAsync(client);
        return client;
    }

    private static async Task<JsonElement> Create(HttpClient employee, string? title = null)
    {
        var response = await employee.PostAsJsonAsync("/api/tickets", new { title = title ?? $"Printer {Guid.NewGuid()}", description = "Synthetic printer issue.", category = "Printer", priority = "Normal" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
    private static string Url(JsonElement ticket) => $"/api/tickets/{ticket.GetProperty("id").GetString()}";
    private static long Version(JsonElement ticket) => ticket.GetProperty("version").GetInt64();
    private static async Task<JsonElement> Act(HttpClient client, string url, object body)
    {
        var response = await client.PostAsJsonAsync(url, body);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Full_workflow_retains_assignment_and_records_actors_notes_and_comments()
    {
        using var employee = await Client("employee.a@example.test");
        using var technician = await Client("technician.a@example.test");
        var ticket = await Create(employee);
        var url = Url(ticket);
        ticket = await Act(technician, url + "/claim", new { version = Version(ticket) });
        Assert.Equal("InProgress", ticket.GetProperty("status").GetString());
        var assignee = ticket.GetProperty("assignedTo").GetProperty("id").GetString();
        ticket = await Act(employee, url + "/comments", new { version = Version(ticket), body = "The same document is still queued." });
        ticket = await Act(technician, url + "/comments", new { version = Version(ticket), body = "I am checking the spooler." });
        ticket = await Act(technician, url + "/resolve", new { version = Version(ticket), note = "Restarted spooler; the original document printed." });
        Assert.Equal("Resolved", ticket.GetProperty("status").GetString());
        Assert.Contains("spooler", ticket.GetProperty("resolutionNote").GetString());
        ticket = await Act(employee, url + "/reopen", new { version = Version(ticket), reason = "The next print job is stuck again." });
        Assert.Equal("InProgress", ticket.GetProperty("status").GetString());
        Assert.Equal(assignee, ticket.GetProperty("assignedTo").GetProperty("id").GetString());
        Assert.Equal(2, ticket.GetProperty("comments").GetArrayLength());
        Assert.Equal(6, ticket.GetProperty("activities").GetArrayLength());
        Assert.Contains(ticket.GetProperty("activities").EnumerateArray(), entry => entry.GetProperty("action").GetString() == "Reopened" && entry.GetProperty("note").GetString()!.Contains("again"));
        var refreshed = await employee.GetFromJsonAsync<JsonElement>(url);
        Assert.Equal(Version(ticket), Version(refreshed));
    }

    [Fact]
    public async Task Simultaneous_claims_leave_one_assignment_and_one_claim_activity()
    {
        using var employee = await Client("employee.a@example.test");
        using var first = await Client("technician.a@example.test");
        using var second = await Client("technician.b@example.test");
        var ticket = await Create(employee);
        var responses = await Task.WhenAll(first.PostAsJsonAsync(Url(ticket) + "/claim", new { version = Version(ticket) }), second.PostAsJsonAsync(Url(ticket) + "/claim", new { version = Version(ticket) }));
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.OK);
        Assert.Single(responses, response => response.StatusCode == HttpStatusCode.Conflict);
        var saved = await employee.GetFromJsonAsync<JsonElement>(Url(ticket));
        Assert.Equal(2, saved.GetProperty("activities").GetArrayLength());
        Assert.Equal(2, Version(saved));
    }

    [Fact]
    public async Task Workflow_roles_ownership_and_current_assignee_are_enforced()
    {
        using var employee = await Client("employee.a@example.test");
        using var other = await Client("employee.b@example.test");
        using var technician = await Client("technician.a@example.test");
        using var second = await Client("technician.b@example.test");
        var ticket = await Create(employee);
        var url = Url(ticket);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsJsonAsync(url + "/claim", new { version = Version(ticket) })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await other.PostAsJsonAsync(url + "/comments", new { version = Version(ticket), body = "Not mine" })).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await technician.GetAsync(url)).StatusCode);
        ticket = await Act(technician, url + "/claim", new { version = Version(ticket) });
        Assert.Equal(HttpStatusCode.Forbidden, (await second.PostAsJsonAsync(url + "/resolve", new { version = Version(ticket), note = "Not assigned" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await second.PostAsJsonAsync(url + "/comments", new { version = Version(ticket), body = "Not assigned" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await employee.PostAsJsonAsync(url + "/resolve", new { version = Version(ticket), note = "Owner" })).StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, (await employee.PostAsJsonAsync(url + "/reopen", new { version = Version(ticket), reason = "Not resolved" })).StatusCode);
    }

    [Theory]
    [InlineData("resolve", "note")]
    [InlineData("reopen", "reason")]
    [InlineData("comments", "body")]
    public async Task Notes_and_comments_reject_blank_or_oversized_text(string action, string field)
    {
        using var employee = await Client("employee.a@example.test");
        using var technician = await Client("technician.a@example.test");
        var ticket = await Create(employee);
        var client = action == "resolve" ? technician : employee;
        foreach (var text in new[] { "   ", new string('x', 4001) })
        {
            var response = await client.PostAsJsonAsync(Url(ticket) + "/" + action, new Dictionary<string, object> { ["version"] = Version(ticket), [field] = text });
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }
    }

    [Fact]
    public async Task Stale_mutations_and_missing_csrf_do_not_add_history_or_comments()
    {
        using var employee = await Client("employee.a@example.test");
        using var technician = await Client("technician.a@example.test");
        var original = await Create(employee);
        var ticket = await Act(technician, Url(original) + "/claim", new { version = Version(original) });
        Assert.Equal(HttpStatusCode.Conflict, (await employee.PostAsJsonAsync(Url(ticket) + "/comments", new { version = Version(original), body = "Stale" })).StatusCode);
        employee.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        Assert.Equal(HttpStatusCode.BadRequest, (await employee.PostAsJsonAsync(Url(ticket) + "/comments", new { version = Version(ticket), body = "No CSRF" })).StatusCode);
        var saved = await technician.GetFromJsonAsync<JsonElement>(Url(ticket));
        Assert.Empty(saved.GetProperty("comments").EnumerateArray());
        Assert.Equal(2, saved.GetProperty("activities").GetArrayLength());
    }

    [Fact]
    public async Task Search_filters_and_assignment_remain_scoped_to_employee_or_technician()
    {
        using var employee = await Client("employee.a@example.test");
        using var other = await Client("employee.b@example.test");
        using var technician = await Client("technician.a@example.test");
        var unique = $"Queue%_{Guid.NewGuid()}";
        var ticket = await Create(employee, unique);
        var query = "?search=" + Uri.EscapeDataString(unique) + "&status=Open&category=Printer&priority=Normal";
        var page = await employee.GetFromJsonAsync<JsonElement>("/api/tickets" + query);
        Assert.Single(page.GetProperty("items").EnumerateArray());
        var hidden = await other.GetFromJsonAsync<JsonElement>("/api/tickets" + query);
        Assert.Equal(0, hidden.GetProperty("totalCount").GetInt32());
        var byReference = await technician.GetFromJsonAsync<JsonElement>("/api/tickets?search=" + ticket.GetProperty("reference").GetString());
        Assert.Single(byReference.GetProperty("items").EnumerateArray());
        await Act(technician, Url(ticket) + "/claim", new { version = Version(ticket) });
        var mine = await technician.GetFromJsonAsync<JsonElement>("/api/tickets?assignment=Mine&search=" + Uri.EscapeDataString(unique));
        Assert.Single(mine.GetProperty("items").EnumerateArray());
        var unassigned = await technician.GetFromJsonAsync<JsonElement>("/api/tickets?assignment=Unassigned&search=" + Uri.EscapeDataString(unique));
        Assert.Equal(0, unassigned.GetProperty("totalCount").GetInt32());
        Assert.Equal(HttpStatusCode.BadRequest, (await technician.GetAsync("/api/tickets?status=Unknown")).StatusCode);
    }

    [Theory]
    [InlineData("resolve")]
    [InlineData("comments")]
    public async Task Failed_mutation_rolls_back_status_version_comment_and_activity(string action)
    {
        using var employee = await Client("employee.a@example.test");
        using var technician = await Client("technician.a@example.test");
        var ticket = await Create(employee);
        ticket = await Act(technician, Url(ticket) + "/claim", new { version = Version(ticket) });
        await using var failing = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddDbContext<HelpdeskDbContext>(options => options.AddInterceptors(new TicketApiTests.FailBeforeCommit()))));
        using var client = failing.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        await ApiRequests.SignInAsync(client, "technician.a@example.test");
        await ApiRequests.RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync(Url(ticket) + "/" + action, new { version = Version(ticket), note = "Must roll back", body = "Must roll back" });
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var saved = await employee.GetFromJsonAsync<JsonElement>(Url(ticket));
        Assert.Equal("InProgress", saved.GetProperty("status").GetString());
        Assert.Equal(Version(ticket), Version(saved));
        Assert.Equal(JsonValueKind.Null, saved.GetProperty("resolutionNote").ValueKind);
        Assert.Empty(saved.GetProperty("comments").EnumerateArray());
        Assert.Equal(2, saved.GetProperty("activities").GetArrayLength());
    }
}
