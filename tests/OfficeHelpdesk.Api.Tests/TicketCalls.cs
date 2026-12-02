using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace OfficeHelpdesk.Api.Tests;

/// <summary>Small helpers for driving ticket endpoints as legacy Sample Office users.</summary>
internal static class TicketCalls
{
    public static async Task<(HttpClient Client, string Id)> SignInAsync(HelpdeskFixture fixture, string email)
    {
        var client = fixture.CreateClient();
        var session = await (await ApiRequests.SignInAsync(client, email)).Content.ReadFromJsonAsync<JsonElement>();
        await ApiRequests.RefreshCsrfAsync(client);
        return (client, session.GetProperty("id").GetString()!);
    }

    public static async Task<JsonElement> CreateAsync(HttpClient employee, string category = "Hardware", string impact = "MyTeam")
    {
        var response = await employee.PostAsJsonAsync("/api/tickets", new { title = $"Laptop {Guid.NewGuid()}", description = "Synthetic laptop issue.", category, impact });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static string Url(JsonElement ticket) => $"/api/tickets/{ticket.GetProperty("id").GetString()}";
    public static long Version(JsonElement ticket) => ticket.GetProperty("version").GetInt64();

    public static async Task<JsonElement> ActAsync(HttpClient client, JsonElement ticket, string action, object? extra = null)
    {
        var response = await SendAsync(client, ticket, action, extra);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Task<HttpResponseMessage> SendAsync(HttpClient client, JsonElement ticket, string action, object? extra = null)
    {
        var body = new Dictionary<string, object?> { ["version"] = Version(ticket) };
        if (extra is not null)
            foreach (var property in extra.GetType().GetProperties())
                body[property.Name] = property.GetValue(extra);
        return client.PostAsJsonAsync($"{Url(ticket)}/{action}", body);
    }
}
