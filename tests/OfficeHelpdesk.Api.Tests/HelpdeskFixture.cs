using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using Testcontainers.PostgreSql;

namespace OfficeHelpdesk.Api.Tests;

public sealed class HelpdeskFactory(string connectionString, bool exposeDemoCredentials = false, string? demoPassword = null) : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:Helpdesk", connectionString);
        builder.UseSetting("DemoAccounts:Password", demoPassword ?? HelpdeskFixture.DemoPassword);
        builder.UseSetting("DemoAccounts:ExposeCredentials", exposeDemoCredentials.ToString());
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
    }
}

public sealed class HelpdeskFixture : IAsyncLifetime
{
    public const string DemoPassword = "TestFixtureOnly!2026";
    private readonly PostgreSqlContainer database = new PostgreSqlBuilder("postgres:17").Build();

    public HelpdeskFactory Factory { get; private set; } = null!;
    public string ConnectionString => database.GetConnectionString();

    public async Task InitializeAsync()
    {
        await database.StartAsync();
        var options = new DbContextOptionsBuilder<HelpdeskDbContext>().UseNpgsql(ConnectionString).Options;
        await using (var context = new HelpdeskDbContext(options))
            await context.Database.MigrateAsync();
        Factory = new HelpdeskFactory(ConnectionString);
        await DemoSeeder.SeedAsync(Factory.Services, Factory.Services.GetRequiredService<IConfiguration>());
    }

    public HttpClient CreateClient() => Factory.CreateClient(new WebApplicationFactoryClientOptions
    {
        BaseAddress = new Uri("https://localhost"),
        AllowAutoRedirect = false
    });

    public async Task DisposeAsync()
    {
        await Factory.DisposeAsync();
        await database.DisposeAsync();
    }
}

[CollectionDefinition("Helpdesk API")]
public sealed class HelpdeskCollection : ICollectionFixture<HelpdeskFixture>;
