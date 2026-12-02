using Microsoft.AspNetCore.Authentication;
using System.Text.Json.Serialization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using OfficeHelpdesk.Api.Data;
using OfficeHelpdesk.Api.Features.Auth;
using OfficeHelpdesk.Api.Features.Demo;
using OfficeHelpdesk.Api.Features.Live;
using OfficeHelpdesk.Api.Features.Maintenance;
using OfficeHelpdesk.Api.Features.Workspaces;
using OfficeHelpdesk.Api.Infrastructure;

var builder = WebApplication.CreateBuilder(args);
var connectionString = builder.Configuration.GetConnectionString("Helpdesk")
    ?? throw new InvalidOperationException("ConnectionStrings:Helpdesk is required. Run scripts/setup.ps1 and scripts/start-api.ps1 for local development.");
var development = builder.Environment.IsDevelopment();

builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<HelpdeskDbContext>(options => options.UseNpgsql(connectionString));
builder.Services.AddDataProtection()
    .SetApplicationName("OfficeHelpdesk")
    .PersistKeysToDbContext<HelpdeskDbContext>();
builder.Services.AddIdentityCore<AppUser>(options => options.User.RequireUniqueEmail = true)
    .AddRoles<IdentityRole>()
    .AddEntityFrameworkStores<HelpdeskDbContext>()
    .AddSignInManager()
    .AddClaimsPrincipalFactory<AppUserClaimsFactory>();
builder.Services.AddAuthentication(IdentityConstants.ApplicationScheme).AddIdentityCookies();
builder.Services.ConfigureApplicationCookie(options =>
{
    options.Cookie.Name = "OfficeHelpdesk.Auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
    options.Events.OnRedirectToLogin = context => WriteAuthenticationProblem(context, 401, "Sign-in required.");
    options.Events.OnRedirectToAccessDenied = context => WriteAuthenticationProblem(context, 403, "Access denied.");
});
builder.Services.AddAuthorization();
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
    options.Cookie.Name = "OfficeHelpdesk.Antiforgery";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = development ? CookieSecurePolicy.SameAsRequest : CookieSecurePolicy.Always;
});
builder.Services.AddControllers(options => options.Filters.Add<CsrfValidationFilter>())
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddProblemDetails();
builder.Services.AddSignalR();
// OpenAPI reads the minimal-API JSON options, so enums are declared as strings there too.
builder.Services.ConfigureHttpJsonOptions(options => options.SerializerOptions.Converters.Add(new JsonStringEnumConverter(allowIntegerValues: false)));
builder.Services.AddOpenApi();
builder.Services.AddScoped<LiveEvents>();
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = (context, _) =>
    {
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
            context.HttpContext.Response.Headers.RetryAfter = ((int)retryAfter.TotalSeconds).ToString();
        return new ValueTask(Results.Problem(statusCode: 429, title: "Too many demo workspaces were started. Try again later.").ExecuteAsync(context.HttpContext));
    };
    options.AddPolicy("demo-start", context => RateLimitPartition.GetFixedWindowLimiter(
        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = builder.Configuration.GetValue("DemoRateLimit:PermitLimit", 10),
            Window = TimeSpan.FromMinutes(builder.Configuration.GetValue("DemoRateLimit:WindowMinutes", 60)),
            QueueLimit = 0
        }));
});
builder.Services.AddScoped<DemoWorkspaceFactory>();
builder.Services.AddSingleton<MaintenanceService>();
builder.Services.AddHostedService(services => services.GetRequiredService<MaintenanceService>());

var app = builder.Build();
if (args.Contains("--migrate", StringComparer.Ordinal))
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<HelpdeskDbContext>().Database.MigrateAsync();
    return;
}
if (args.Contains("--seed-demo", StringComparer.Ordinal))
{
    await DemoSeeder.SeedAsync(app.Services, app.Configuration);
    return;
}

app.UseExceptionHandler();
app.UseStatusCodePages();
app.UseDefaultFiles();
app.UseStaticFiles();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();
app.MapHub<HelpdeskHub>("/hubs/helpdesk");
if (development) app.MapOpenApi();
app.Map("/api/{**path}", () => Results.Problem(statusCode: 404, title: "API endpoint not found."));
app.MapFallbackToFile("index.html");
app.Run();

static Task WriteAuthenticationProblem(RedirectContext<CookieAuthenticationOptions> context, int status, string title)
    => Results.Problem(statusCode: status, title: title).ExecuteAsync(context.HttpContext);

public partial class Program;
