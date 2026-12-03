using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class NotificationsApiTests(HelpdeskFixture fixture)
{
    private static async Task<JsonElement> Inbox(HttpClient client)
    {
        var response = await client.GetAsync("/api/notifications");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static JsonElement[] ForTicket(JsonElement inbox, JsonElement ticket) =>
        [.. inbox.GetProperty("items").EnumerateArray().Where(item => item.GetProperty("ticketId").GetString() == ticket.GetProperty("id").GetString())];

    // Oldest first, so the list reads in the order things happened.
    private static async Task<string[]> Kinds(HttpClient client, JsonElement ticket) =>
        [.. ForTicket(await Inbox(client), ticket).Select(item => item.GetProperty("kind").GetString()!).Reverse()];

    private Task<(HttpClient Client, string Id)> As(string email) => TicketCalls.SignInAsync(fixture, email);

    [Fact]
    public async Task A_new_ticket_notifies_every_technician_and_no_employee()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (other, _) = await As("employee.b@example.test");
        var (first, _) = await As("technician.a@example.test");
        var (second, _) = await As("technician.b@example.test");
        var ticket = await TicketCalls.CreateAsync(employee);

        Assert.Equal(["NewTicket"], await Kinds(first, ticket));
        Assert.Equal(["NewTicket"], await Kinds(second, ticket));
        Assert.Empty(await Kinds(employee, ticket));
        Assert.Empty(await Kinds(other, ticket));
        var item = Assert.Single(ForTicket(await Inbox(first), ticket));
        Assert.Matches(@"^HD-\d{4}$", item.GetProperty("ticketReference").GetString());
        Assert.Equal(ticket.GetProperty("title").GetString(), item.GetProperty("ticketTitle").GetString());
        Assert.Equal(ticket.GetProperty("createdBy").GetProperty("displayName").GetString(), item.GetProperty("actorName").GetString());
        Assert.False(item.GetProperty("read").GetBoolean());
    }

    [Fact]
    public async Task Claiming_notifies_nobody_but_assigning_a_colleague_notifies_only_the_colleague()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (first, _) = await As("technician.a@example.test");
        var (second, secondId) = await As("technician.b@example.test");
        var claimed = await TicketCalls.CreateAsync(employee);
        await TicketCalls.ActAsync(first, claimed, "claim");
        Assert.Equal(["NewTicket"], await Kinds(first, claimed));
        Assert.Empty(await Kinds(employee, claimed));

        var assigned = await TicketCalls.CreateAsync(employee);
        await TicketCalls.ActAsync(first, assigned, "assign", new { assigneeId = secondId });
        Assert.Equal(["NewTicket", "Assigned"], await Kinds(second, assigned));
        Assert.Equal(["NewTicket"], await Kinds(first, assigned));
        Assert.Empty(await Kinds(employee, assigned));
    }

    [Fact]
    public async Task A_public_reply_notifies_only_the_other_party()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (technician, _) = await As("technician.a@example.test");
        var ticket = await TicketCalls.CreateAsync(employee);
        ticket = await TicketCalls.ActAsync(technician, ticket, "claim");

        ticket = await TicketCalls.ActAsync(technician, ticket, "comments", new { body = "Looking into it.", @internal = false });
        Assert.Equal(["Replied"], await Kinds(employee, ticket));
        Assert.Equal(["NewTicket"], await Kinds(technician, ticket));

        await TicketCalls.ActAsync(employee, ticket, "comments", new { body = "Thanks.", @internal = false });
        Assert.Equal(["NewTicket", "Replied"], await Kinds(technician, ticket));
        Assert.Equal(["Replied"], await Kinds(employee, ticket));
    }

    [Fact]
    public async Task Requesting_info_notifies_the_reporter_and_the_reporters_answer_notifies_the_assignee()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (technician, _) = await As("technician.a@example.test");
        var ticket = await TicketCalls.CreateAsync(employee);
        ticket = await TicketCalls.ActAsync(technician, ticket, "claim");
        ticket = await TicketCalls.ActAsync(technician, ticket, "request-info", new { body = "Which model is it?" });
        Assert.Equal(["WaitingOnYou"], await Kinds(employee, ticket));

        await TicketCalls.ActAsync(employee, ticket, "comments", new { body = "A 2022 model.", @internal = false });
        Assert.Equal(["NewTicket", "Replied"], await Kinds(technician, ticket));
    }

    [Fact]
    public async Task Resolve_notifies_the_reporter_and_confirm_or_reopen_notifies_the_assignee()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (technician, _) = await As("technician.a@example.test");
        var confirmed = await TicketCalls.ActAsync(technician, await TicketCalls.CreateAsync(employee), "claim");
        confirmed = await TicketCalls.ActAsync(technician, confirmed, "resolve", new { note = "Fixed." });
        Assert.Equal(["Resolved"], await Kinds(employee, confirmed));
        await TicketCalls.ActAsync(employee, confirmed, "confirm");
        Assert.Equal(["NewTicket", "Closed"], await Kinds(technician, confirmed));

        var reopened = await TicketCalls.ActAsync(technician, await TicketCalls.CreateAsync(employee), "claim");
        reopened = await TicketCalls.ActAsync(technician, reopened, "resolve", new { note = "Fixed." });
        await TicketCalls.ActAsync(employee, reopened, "reopen", new { reason = "Still broken." });
        Assert.Equal(["NewTicket", "Reopened"], await Kinds(technician, reopened));
        Assert.Equal(["Resolved"], await Kinds(employee, reopened));
    }

    [Fact]
    public async Task Internal_notes_notify_nobody()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (first, _) = await As("technician.a@example.test");
        var (second, _) = await As("technician.b@example.test");
        var ticket = await TicketCalls.CreateAsync(employee);
        ticket = await TicketCalls.ActAsync(first, ticket, "claim");

        await TicketCalls.ActAsync(second, ticket, "comments", new { body = "Check the warranty first.", @internal = true });

        Assert.Equal(["NewTicket"], await Kinds(first, ticket));
        Assert.Equal(["NewTicket"], await Kinds(second, ticket));
        Assert.Empty(await Kinds(employee, ticket));
    }

    [Fact]
    public async Task Marking_ids_as_read_only_affects_those_and_an_empty_list_marks_everything()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (technician, _) = await As("technician.a@example.test");
        var ticket = await TicketCalls.CreateAsync(employee);
        ticket = await TicketCalls.ActAsync(technician, ticket, "claim");
        ticket = await TicketCalls.ActAsync(technician, ticket, "comments", new { body = "One.", @internal = false });
        await TicketCalls.ActAsync(technician, ticket, "request-info", new { body = "Two?" });
        var before = await Inbox(employee);
        var items = ForTicket(before, ticket);
        Assert.Equal(2, items.Length);
        var unread = before.GetProperty("unreadCount").GetInt32();

        var one = await employee.PostAsJsonAsync("/api/notifications/read", new { ids = new[] { items[0].GetProperty("id").GetGuid() } });
        Assert.Equal(HttpStatusCode.OK, one.StatusCode);
        var after = await Inbox(employee);
        Assert.Equal(unread - 1, after.GetProperty("unreadCount").GetInt32());
        Assert.Equal([true, false], ForTicket(after, ticket).Select(item => item.GetProperty("read").GetBoolean()));

        Assert.Equal(HttpStatusCode.OK, (await employee.PostAsJsonAsync("/api/notifications/read", new { ids = Array.Empty<Guid>() })).StatusCode);
        var all = await Inbox(employee);
        Assert.Equal(0, all.GetProperty("unreadCount").GetInt32());
        Assert.All(all.GetProperty("items").EnumerateArray(), item => Assert.True(item.GetProperty("read").GetBoolean()));
    }

    [Fact]
    public async Task One_user_cannot_see_or_mark_another_users_notifications()
    {
        var (employee, _) = await As("employee.a@example.test");
        var (other, _) = await As("employee.b@example.test");
        var (technician, _) = await As("technician.a@example.test");
        var ticket = await TicketCalls.ActAsync(technician, await TicketCalls.CreateAsync(employee), "claim");
        await TicketCalls.ActAsync(technician, ticket, "request-info", new { body = "Which model?" });
        var mine = ForTicket(await Inbox(employee), ticket).Single();

        Assert.Empty(ForTicket(await Inbox(other), ticket));
        await other.PostAsJsonAsync("/api/notifications/read", new { ids = new[] { mine.GetProperty("id").GetGuid() } });

        Assert.False(ForTicket(await Inbox(employee), ticket).Single().GetProperty("read").GetBoolean());
    }

    [Fact]
    public async Task Notifications_do_not_cross_workspaces()
    {
        using var first = fixture.CreateClient();
        using var second = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(first);
        await ApiRequests.StartDemoSessionAsync(second);
        var foreignItem = (await Inbox(second)).GetProperty("items").EnumerateArray().First(item => !item.GetProperty("read").GetBoolean());
        var foreign = foreignItem.GetProperty("id").GetGuid();
        var firstInbox = await Inbox(first);
        Assert.DoesNotContain(foreign, firstInbox.GetProperty("items").EnumerateArray().Select(item => item.GetProperty("id").GetGuid()));

        await first.PostAsJsonAsync("/api/notifications/read", new { ids = new[] { foreign } });

        Assert.Equal(2, (await Inbox(second)).GetProperty("unreadCount").GetInt32());
        Assert.Equal(firstInbox.GetProperty("unreadCount").GetInt32(), (await Inbox(first)).GetProperty("unreadCount").GetInt32());
    }

    [Fact]
    public async Task A_fresh_demo_has_unread_notifications_for_Maya()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.StartDemoSessionAsync(client);

        var inbox = await Inbox(client);

        Assert.Equal(2, inbox.GetProperty("unreadCount").GetInt32());
        var unread = inbox.GetProperty("items").EnumerateArray().Where(item => !item.GetProperty("read").GetBoolean()).ToArray();
        Assert.Equal(["Resolved", "WaitingOnYou"], unread.Select(item => item.GetProperty("kind").GetString()).Order());
        Assert.All(unread, item => Assert.Equal("Arif Rahman", item.GetProperty("actorName").GetString()));
    }

    [Fact]
    public async Task Notifications_require_a_session()
    {
        using var client = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/notifications")).StatusCode);
    }
}
