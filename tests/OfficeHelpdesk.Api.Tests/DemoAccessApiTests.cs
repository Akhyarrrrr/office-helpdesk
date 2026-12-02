using System.Net;
using System.Net.Http.Json;
using OfficeHelpdesk.Api.Features.Auth;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class DemoAccessApiTests(HelpdeskFixture fixture)
{
    [Fact]
    public async Task Credentials_are_not_disclosed_without_explicit_opt_in()
    {
        using var client = fixture.CreateClient();
        var response = await client.GetAsync("/api/auth/demo-access");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
        Assert.True(response.Headers.CacheControl?.NoStore);
    }

    [Fact]
    public async Task Published_demo_credentials_authenticate_only_allowlisted_accounts()
    {
        await using var factory = new HelpdeskFactory(fixture.ConnectionString, exposeDemoCredentials: true);
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync("/api/auth/demo-access");
        var access = await response.Content.ReadFromJsonAsync<DemoAccess>();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoStore);
        Assert.NotNull(access);
        Assert.Equal(HelpdeskFixture.DemoPassword, access.Password);
        Assert.Contains(access.Accounts, account => account.Email == "employee.a@example.test");
        Assert.Contains(access.Accounts, account => account.Email == "technician.a@example.test");

        foreach (var account in access.Accounts)
        {
            Assert.Contains(DemoSeeder.Accounts, allowed => allowed.Email == account.Email && allowed.Role == account.Role);
            await ApiRequests.RefreshCsrfAsync(client);
            var login = await client.PostAsJsonAsync("/api/auth/login", new { account.Email, access.Password });
            Assert.Equal(HttpStatusCode.OK, login.StatusCode);
            Assert.Equal(account.Role, (await login.Content.ReadFromJsonAsync<SessionUser>())?.Role);
        }
    }

    [Fact]
    public async Task Stale_seed_password_is_not_published_as_working_demo_access()
    {
        await using var factory = new HelpdeskFactory(fixture.ConnectionString,
            exposeDemoCredentials: true, demoPassword: "DifferentFixtureOnly!2026");
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync("/api/auth/demo-access");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Missing_demo_configuration_does_not_publish_credentials()
    {
        await using var factory = new HelpdeskFactory(fixture.ConnectionString,
            exposeDemoCredentials: true, demoPassword: "");
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://localhost") });
        var response = await client.GetAsync("/api/auth/demo-access");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
