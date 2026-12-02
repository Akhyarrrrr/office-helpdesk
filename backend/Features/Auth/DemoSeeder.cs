using Microsoft.AspNetCore.Identity;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Workspaces;

namespace OfficeHelpdesk.Api.Features.Auth;

public static class DemoSeeder
{
    public static IReadOnlyList<DemoAccount> Accounts { get; } =
    [
        new("Employee A", "employee.a@example.test", Roles.Employee),
        new("Employee B", "employee.b@example.test", Roles.Employee),
        new("Technician A", "technician.a@example.test", Roles.Technician),
        new("Technician B", "technician.b@example.test", Roles.Technician)
    ];

    public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
    {
        var password = configuration["DemoAccounts:Password"];
        if (string.IsNullOrWhiteSpace(password))
            throw new InvalidOperationException("DemoAccounts:Password is required to seed demo accounts.");

        await using var scope = services.CreateAsyncScope();
        var roles = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
        var users = scope.ServiceProvider.GetRequiredService<UserManager<AppUser>>();
        var database = scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>();

        foreach (var role in new[] { Roles.Employee, Roles.Technician })
        {
            if (!await roles.RoleExistsAsync(role))
                EnsureSuccess(await roles.CreateAsync(new IdentityRole(role)));
        }

        foreach (var account in Accounts)
        {
            if (await users.FindByEmailAsync(account.Email) is not null)
                continue;

            await using var transaction = await database.Database.BeginTransactionAsync();
            var user = new AppUser
            {
                UserName = account.Email,
                Email = account.Email,
                DisplayName = account.Name,
                WorkspaceId = Workspace.SampleOfficeId,
                EmailConfirmed = true
            };
            EnsureSuccess(await users.CreateAsync(user, password));
            EnsureSuccess(await users.AddToRoleAsync(user, account.Role));
            await transaction.CommitAsync();
        }
    }

    private static void EnsureSuccess(IdentityResult result)
    {
        if (!result.Succeeded)
            throw new InvalidOperationException(string.Join("; ", result.Errors.Select(error => error.Description)));
    }
}

public sealed record DemoAccount(string Name, string Email, string Role);
public sealed record DemoAccess(string Password, IReadOnlyList<DemoAccount> Accounts);
