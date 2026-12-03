using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class TenancyApiTests(HelpdeskFixture fixture)
{
    private sealed record Visitor(HttpClient Client, string MayaId, string ArifId);

    private async Task<Visitor> StartAsync()
    {
        var client = fixture.CreateClient();
        var session = await ApiRequests.StartDemoSessionAsync(client);
        var people = await (await client.GetAsync("/api/demo/people")).Content.ReadFromJsonAsync<JsonElement>();
        string PersonId(string name) => people.EnumerateArray().Single(person => person.GetProperty("displayName").GetString()!.StartsWith(name)).GetProperty("id").GetString()!;
        Assert.Equal(PersonId("Maya"), session.GetProperty("id").GetString());
        return new(client, PersonId("Maya"), PersonId("Arif"));
    }

    private static string Id(JsonElement ticket) => ticket.GetProperty("id").GetString()!;

    [Fact]
    public async Task Users_of_one_workspace_cannot_see_or_change_the_tickets_of_another()
    {
        var a = await StartAsync();
        var b = await StartAsync();
        var foreign = (await ApiRequests.ListAsync(b.Client)).EnumerateArray().Select(Id).ToArray();
        Assert.NotEmpty(foreign);

        async Task AssertIsolated(bool technician)
        {
            Assert.Empty((await ApiRequests.ListAsync(a.Client)).EnumerateArray().Select(Id).Intersect(foreign));
            foreach (var id in foreign.Take(3))
            {
                Assert.Equal(HttpStatusCode.NotFound, (await a.Client.GetAsync($"/api/tickets/{id}")).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsJsonAsync($"/api/tickets/{id}/comments", new { version = 1, body = "hello" })).StatusCode);
                if (!technician) continue;
                Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsJsonAsync($"/api/tickets/{id}/claim", new { version = 1 })).StatusCode);
                Assert.Equal(HttpStatusCode.NotFound, (await a.Client.PostAsJsonAsync($"/api/tickets/{id}/assign", new { version = 1, assigneeId = a.ArifId })).StatusCode);
            }
        }

        await AssertIsolated(technician: false);
        Assert.Equal(HttpStatusCode.OK, (await ApiRequests.SwitchAsync(a.Client, a.ArifId)).StatusCode);
        await AssertIsolated(technician: true);

        // Assigning A's own ticket to B's technician is a 400 and writes nothing.
        var own = (await ApiRequests.ListAsync(a.Client, "&assignment=Unassigned")).EnumerateArray().First();
        var assign = await a.Client.PostAsJsonAsync($"/api/tickets/{Id(own)}/assign", new { version = 1, assigneeId = b.ArifId });
        Assert.Equal(HttpStatusCode.BadRequest, assign.StatusCode);
        var after = await (await a.Client.GetAsync($"/api/tickets/{Id(own)}")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(JsonValueKind.Null, after.GetProperty("assignedTo").ValueKind);

        var technicians = await (await a.Client.GetAsync("/api/technicians")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(2, technicians.GetArrayLength());
        Assert.DoesNotContain(technicians.EnumerateArray(), technician => technician.GetProperty("id").GetString() == b.ArifId);
    }

    [Fact]
    public async Task Switching_to_a_user_of_another_workspace_is_forbidden()
    {
        var a = await StartAsync();
        var b = await StartAsync();

        var response = await a.Client.PostAsJsonAsync("/api/demo/switch", new { userId = b.ArifId });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        var session = await (await a.Client.GetAsync("/api/auth/session")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(a.MayaId, session.GetProperty("id").GetString());
    }

    [Fact]
    public async Task Both_workspaces_number_their_tickets_from_HD_0001()
    {
        var a = await StartAsync();
        var b = await StartAsync();

        foreach (var client in new[] { a.Client, b.Client })
            Assert.Contains((await ApiRequests.ListAsync(client)).EnumerateArray(), ticket => ticket.GetProperty("reference").GetString() == "HD-0001");
    }

    [Fact]
    public async Task A_cookie_without_the_workspace_claim_sees_nothing()
    {
        var demo = await StartAsync();
        using var signIn = fixture.CreateClient();
        var login = await ApiRequests.SignInAsync(signIn, "employee.a@example.test");

        // Re-issue the freshly signed-in cookie without the workspace claim, like a cookie from before tenancy.
        var options = fixture.Factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(IdentityConstants.ApplicationScheme);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("OfficeHelpdesk.Auth=")).Split(';', 2)[0]["OfficeHelpdesk.Auth=".Length..];
        var ticket = options.TicketDataFormat.Unprotect(Uri.UnescapeDataString(cookie))!;
        Assert.Contains(ticket.Principal.Claims, claim => claim.Type == WorkspaceClaims.WorkspaceId);
        var identity = new ClaimsIdentity(ticket.Principal.Claims.Where(claim => claim.Type != WorkspaceClaims.WorkspaceId), ticket.Principal.Identity!.AuthenticationType);
        var stripped = options.TicketDataFormat.Protect(new AuthenticationTicket(new ClaimsPrincipal(identity), ticket.Properties, ticket.AuthenticationScheme));

        using var client = fixture.Factory.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false, AllowAutoRedirect = false });
        client.DefaultRequestHeaders.Add("Cookie", $"OfficeHelpdesk.Auth={Uri.EscapeDataString(stripped)}");

        var list = await client.GetAsync("/api/tickets");
        Assert.Equal(HttpStatusCode.OK, list.StatusCode);
        Assert.Empty((await list.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("items").EnumerateArray());
        var someTicket = (await ApiRequests.ListAsync(demo.Client)).EnumerateArray().First();
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/tickets/{Id(someTicket)}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/api/demo/people")).StatusCode);
    }

    [Fact]
    public async Task A_legacy_login_carries_the_workspace_claim_and_sees_only_sample_office()
    {
        await StartAsync();
        using var client = fixture.CreateClient();
        var session = await (await ApiRequests.SignInAsync(client, "employee.a@example.test")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(Workspace.SampleOfficeId, session.GetProperty("workspace").GetProperty("id").GetGuid());
        Assert.False(session.GetProperty("workspace").GetProperty("isDemo").GetBoolean());

        await using var scope = fixture.Factory.Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();
        var sampleTickets = await database.Tickets.IgnoreQueryFilters().Where(item => item.WorkspaceId == Workspace.SampleOfficeId).Select(item => item.Id).ToArrayAsync();
        var seen = (await ApiRequests.ListAsync(client)).EnumerateArray().Select(item => Guid.Parse(Id(item)));
        Assert.All(seen, id => Assert.Contains(id, sampleTickets));
    }

    [Fact]
    public async Task A_context_without_a_workspace_matches_no_rows()
    {
        await StartAsync();
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>().UseNpgsql(fixture.ConnectionString).Options;
        await using var database = new HelpdeskDbContext(options);

        Assert.Null(database.CurrentWorkspaceId);
        Assert.True(await database.Tickets.IgnoreQueryFilters().AnyAsync());
        Assert.Empty(await database.Tickets.ToListAsync());
        Assert.Empty(await database.TicketComments.ToListAsync());
        Assert.Empty(await database.TicketActivities.ToListAsync());
    }
}
