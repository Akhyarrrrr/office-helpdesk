using System.Collections.Concurrent;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Http.Connections;
using Microsoft.AspNetCore.SignalR.Client;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class LiveEventsTests(HelpdeskFixture fixture)
{
    private sealed class Listener(HubConnection connection) : IAsyncDisposable
    {
        public ConcurrentQueue<(string Name, JsonElement Payload)> Events { get; } = new();

        public async Task<(string Name, JsonElement Payload)> NextAsync(string name)
        {
            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline)
            {
                if (Events.FirstOrDefault(item => item.Name == name) is { Name: not null } found) return found;
                await Task.Delay(25);
            }
            throw new TimeoutException($"No '{name}' event arrived.");
        }

        public ValueTask DisposeAsync() => connection.DisposeAsync();
    }

    private async Task<(HttpClient Client, Listener Listener)> Connect(string email)
    {
        var client = fixture.CreateClient();
        var login = await ApiRequests.SignInAsync(client, email);
        await ApiRequests.RefreshCsrfAsync(client);
        var cookie = login.Headers.GetValues("Set-Cookie").Single(value => value.StartsWith("OfficeHelpdesk.Auth=")).Split(';', 2)[0];
        var connection = new HubConnectionBuilder().WithUrl("https://localhost/hubs/helpdesk", options =>
        {
            options.HttpMessageHandlerFactory = _ => fixture.Factory.Server.CreateHandler();
            options.Transports = HttpTransportType.LongPolling;
            options.Headers["Cookie"] = cookie;
        }).Build();
        var listener = new Listener(connection);
        foreach (var name in new[] { "ticketChanged", "notificationsChanged" })
            connection.On<JsonElement>(name, payload => listener.Events.Enqueue((name, payload)));
        await connection.StartAsync();
        return (client, listener);
    }

    [Fact]
    public async Task A_technician_connection_receives_ticketChanged_when_an_employee_creates_a_ticket()
    {
        var (employee, _) = await TicketCalls.SignInAsync(fixture, "employee.a@example.test");
        await using var technician = (await Connect("technician.a@example.test")).Listener;

        var ticket = await TicketCalls.CreateAsync(employee);

        var (_, payload) = await technician.NextAsync("ticketChanged");
        Assert.Equal(ticket.GetProperty("id").GetString(), payload.GetProperty("ticketId").GetString());
        Assert.Equal(ticket.GetProperty("version").GetInt64(), payload.GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task An_employee_connection_receives_notificationsChanged_when_a_technician_replies_and_others_receive_nothing()
    {
        var (employee, _) = await TicketCalls.SignInAsync(fixture, "employee.a@example.test");
        var (technician, _) = await TicketCalls.SignInAsync(fixture, "technician.a@example.test");
        var ticket = await TicketCalls.ActAsync(technician, await TicketCalls.CreateAsync(employee), "claim");
        await using var owner = (await Connect("employee.a@example.test")).Listener;
        await using var bystander = (await Connect("employee.b@example.test")).Listener;

        await TicketCalls.ActAsync(technician, ticket, "comments", new { body = "On it.", @internal = false });

        var (_, payload) = await owner.NextAsync("notificationsChanged");
        var unread = (await employee.GetFromJsonAsync<JsonElement>("/api/notifications")).GetProperty("unreadCount").GetInt32();
        Assert.Equal(unread, payload.GetProperty("unreadCount").GetInt32());
        await owner.NextAsync("ticketChanged");
        await Task.Delay(1000);
        Assert.Empty(bystander.Events);
    }

    [Fact]
    public async Task Internal_notes_never_reach_the_reporters_connection()
    {
        var (employee, _) = await TicketCalls.SignInAsync(fixture, "employee.a@example.test");
        var (first, _) = await TicketCalls.SignInAsync(fixture, "technician.a@example.test");
        var (second, _) = await TicketCalls.SignInAsync(fixture, "technician.b@example.test");
        var ticket = await TicketCalls.ActAsync(first, await TicketCalls.CreateAsync(employee), "claim");
        await using var owner = (await Connect("employee.a@example.test")).Listener;
        await using var colleague = (await Connect("technician.b@example.test")).Listener;

        await TicketCalls.ActAsync(second, ticket, "comments", new { body = "Warranty expired.", @internal = true });

        await colleague.NextAsync("ticketChanged");
        await Task.Delay(1000);
        Assert.Empty(owner.Events);
    }

    [Fact]
    public async Task The_hub_requires_a_session()
    {
        var connection = new HubConnectionBuilder().WithUrl("https://localhost/hubs/helpdesk", options =>
        {
            options.HttpMessageHandlerFactory = _ => fixture.Factory.Server.CreateHandler();
            options.Transports = HttpTransportType.LongPolling;
        }).Build();
        await using var _ = connection;

        await Assert.ThrowsAnyAsync<HttpRequestException>(() => connection.StartAsync());
    }
}
