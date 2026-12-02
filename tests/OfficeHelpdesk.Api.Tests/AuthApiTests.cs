using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class AuthApiTests(HelpdeskFixture fixture)
{
    [Fact]
    public async Task Anonymous_session_returns_json_401_instead_of_a_redirect()
    {
        using var client = fixture.CreateClient();
        var response = await client.GetAsync("/api/auth/session");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Null(response.Headers.Location);
    }

    [Fact]
    public async Task Csrf_bootstrap_sets_a_readable_request_token_and_an_httponly_antiforgery_cookie()
    {
        using var client = fixture.CreateClient();
        var response = await client.GetAsync("/api/auth/csrf");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var cookies = response.Headers.GetValues("Set-Cookie").ToArray();
        var requestToken = Assert.Single(cookies, value => value.StartsWith("XSRF-TOKEN="));
        Assert.DoesNotContain("httponly", requestToken, StringComparison.OrdinalIgnoreCase);
        var antiforgeryCookie = Assert.Single(cookies, value => value.StartsWith("OfficeHelpdesk.Antiforgery="));
        Assert.Contains("httponly", antiforgeryCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", requestToken, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("employee.a@example.test", "Employee")]
    [InlineData("technician.a@example.test", "Technician")]
    public async Task Login_returns_the_actual_user_role_and_session_survives_another_request(string email, string role)
    {
        using var client = fixture.CreateClient();
        var login = await ApiRequests.SignInAsync(client, email);
        var user = await login.Content.ReadFromJsonAsync<SessionUser>();
        Assert.NotNull(user);
        Assert.Equal(email, user.Email);
        Assert.Equal(role, user.Role);

        var authCookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("OfficeHelpdesk.Auth="));
        Assert.Contains("httponly", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("secure", authCookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=lax", authCookie, StringComparison.OrdinalIgnoreCase);

        var session = await client.GetAsync("/api/auth/session");
        Assert.Equal(HttpStatusCode.OK, session.StatusCode);
        Assert.Equal(user, await session.Content.ReadFromJsonAsync<SessionUser>());
        Assert.Contains("no-store", session.Headers.CacheControl?.ToString() ?? string.Empty);
    }

    [Theory]
    [InlineData("employee.a@example.test", "WrongFixturePassword!2026")]
    [InlineData("nobody@example.test", HelpdeskFixture.DemoPassword)]
    public async Task Invalid_credentials_return_401_and_do_not_create_a_session(string email, string password)
    {
        using var client = fixture.CreateClient();
        await ApiRequests.RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Login_without_a_valid_csrf_token_is_rejected(bool invalidToken)
    {
        using var client = fixture.CreateClient();
        if (invalidToken)
        {
            await ApiRequests.RefreshCsrfAsync(client);
            client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
            client.DefaultRequestHeaders.Add("X-XSRF-TOKEN", "not-a-valid-token");
        }
        var response = await client.PostAsJsonAsync("/api/auth/login", new
        {
            email = "employee.a@example.test",
            password = HelpdeskFixture.DemoPassword
        });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
    }

    [Theory]
    [InlineData("", "password")]
    [InlineData("not-an-email", "password")]
    [InlineData("employee.a@example.test", "")]
    public async Task Login_validates_required_fields(string email, string password)
    {
        using var client = fixture.CreateClient();
        await ApiRequests.RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/auth/login", new { email, password });
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Logout_requires_a_refreshed_csrf_token_after_login_and_then_clears_the_session()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);

        var staleTokenLogout = await client.PostAsJsonAsync("/api/auth/logout", new { });
        Assert.Equal(HttpStatusCode.BadRequest, staleTokenLogout.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/auth/session")).StatusCode);

        await ApiRequests.RefreshCsrfAsync(client);
        var logout = await client.PostAsJsonAsync("/api/auth/logout", new { });
        Assert.Equal(HttpStatusCode.NoContent, logout.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await client.GetAsync("/api/auth/session")).StatusCode);
        await ApiRequests.RefreshCsrfAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await ApiRequests.SignInAsync(client)).StatusCode);
    }

    [Fact]
    public async Task A_cookie_from_another_application_host_is_valid_with_the_same_database()
    {
        using var client = fixture.CreateClient();
        var login = await ApiRequests.SignInAsync(client);
        var cookie = Assert.Single(login.Headers.GetValues("Set-Cookie"), value => value.StartsWith("OfficeHelpdesk.Auth="))
            .Split(';', 2)[0];

        await using var restarted = new HelpdeskFactory(fixture.ConnectionString);
        using var nextClient = restarted.CreateClient(new() { BaseAddress = new Uri("https://localhost"), HandleCookies = false, AllowAutoRedirect = false });
        nextClient.DefaultRequestHeaders.Add("Cookie", cookie);
        Assert.Equal(HttpStatusCode.OK, (await nextClient.GetAsync("/api/auth/session")).StatusCode);
    }

    [Fact]
    public async Task Repeated_seed_preserves_existing_passwords_and_user_changes()
    {
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
            var user = (await users.FindByEmailAsync("technician.b@example.test"))!;
            Assert.True((await users.ChangePasswordAsync(user, HelpdeskFixture.DemoPassword, "ChangedFixtureOnly!2026")).Succeeded);
            user.DisplayName = "Updated synthetic technician";
            Assert.True((await users.UpdateAsync(user)).Succeeded);
        }

        var configuration = fixture.Factory.Services.GetRequiredService<IConfiguration>();
        await DemoSeeder.SeedAsync(fixture.Factory.Services, configuration);
        await DemoSeeder.SeedAsync(fixture.Factory.Services, configuration);

        await using var check = fixture.Factory.Services.CreateAsyncScope();
        var manager = check.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var existing = (await manager.FindByEmailAsync("technician.b@example.test"))!;
        Assert.Equal("Updated synthetic technician", existing.DisplayName);
        Assert.True(await manager.CheckPasswordAsync(existing, "ChangedFixtureOnly!2026"));
        Assert.Equal(4, await check.ServiceProvider.GetRequiredService<HelpdeskDbContext>().Users.CountAsync(item => item.WorkspaceId == Workspace.SampleOfficeId));
    }

    [Fact]
    public async Task An_unknown_api_route_returns_json_404()
    {
        using var client = fixture.CreateClient();
        var response = await client.GetAsync("/api/does-not-exist");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
