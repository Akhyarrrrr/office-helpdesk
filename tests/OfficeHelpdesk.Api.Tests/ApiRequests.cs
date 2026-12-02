using System.Net;
using System.Net.Http.Json;

namespace OfficeHelpdesk.Api.Tests;

internal static class ApiRequests
{
    public static async Task RefreshCsrfAsync(HttpClient client)
    {
        var response = await client.GetAsync("/api/auth/csrf");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"), value => value.StartsWith("XSRF-TOKEN="));
        var token = cookie.Split(';', 2)[0]["XSRF-TOKEN=".Length..];
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", token);
    }

    public static async Task<HttpResponseMessage> SignInAsync(HttpClient client, string email = "employee.a@example.test")
    {
        await RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password = HelpdeskFixture.DemoPassword });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return response;
    }
}
