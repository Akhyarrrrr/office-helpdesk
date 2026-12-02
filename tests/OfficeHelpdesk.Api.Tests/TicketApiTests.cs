using System.Data.Common;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using OfficeHelpdesk.Api.Data;

namespace OfficeHelpdesk.Api.Tests;

[Collection("Helpdesk API")]
public sealed class TicketApiTests(HelpdeskFixture fixture)
{
    [Fact]
    public async Task Create_ticket_returns_201_with_open_status_and_one_created_activity()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        await ApiRequests.RefreshCsrfAsync(client);
        var title = $"Printer queue {Guid.NewGuid():N}";

        var response = await client.PostAsJsonAsync("/api/tickets", new
        {
            title,
            description = "The original document is stuck in the shared printer queue.",
            category = "Printer",
            impact = "MyTeam"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ticket = (await response.Content.ReadFromJsonAsync<TicketDocument>())!;
        Assert.NotEqual(Guid.Empty, ticket.Id);
        Assert.Matches("^HD-[0-9]{4,}$", ticket.Reference);
        Assert.Equal(title, ticket.Title);
        Assert.Equal("New", ticket.Status);
        Assert.Equal("Printer", ticket.Category);
        Assert.Equal("Normal", ticket.Priority);
        Assert.Equal(TimeSpan.Zero, ticket.CreatedAt.Offset);
        Assert.Equal($"/api/tickets/{ticket.Id}", response.Headers.Location?.AbsolutePath);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync(response.Headers.Location)).StatusCode);

        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync();
        await using var command = new NpgsqlCommand("""
            SELECT COUNT(*) FROM "TicketActivities" WHERE "TicketId" = @id AND "Action" = 'Created'
            """, database);
        command.Parameters.AddWithValue("id", ticket.Id);
        Assert.Equal(1L, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Employees_cannot_read_each_others_detail_or_list_entries()
    {
        using var employeeA = fixture.CreateClient();
        using var employeeB = fixture.CreateClient();
        await ApiRequests.SignInAsync(employeeA);
        await ApiRequests.SignInAsync(employeeB, "employee.b@example.test");
        var ticket = await CreateAsync(employeeA);

        Assert.Equal(HttpStatusCode.NotFound, (await employeeB.GetAsync($"/api/tickets/{ticket.Id}")).StatusCode);
        var page = (await employeeB.GetFromJsonAsync<TicketPageDocument>("/api/tickets"))!;
        Assert.DoesNotContain(page.Items, item => item.Id == ticket.Id);
        Assert.Equal(HttpStatusCode.OK, (await employeeA.GetAsync($"/api/tickets/{ticket.Id}")).StatusCode);
    }

    [Fact]
    public async Task Creator_status_and_timestamps_are_owned_by_the_server()
    {
        using var client = fixture.CreateClient();
        var user = (await (await ApiRequests.SignInAsync(client)).Content.ReadFromJsonAsync<JsonElement>()).GetProperty("id").GetString();
        await ApiRequests.RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/tickets", new
        {
            title = "Synthetic printer ownership test",
            description = "A synthetic printer problem.",
            category = "Printer",
            impact = "MyTeam",
            createdById = "a-different-user",
            status = "Resolved",
            createdAt = "2000-01-01T00:00:00Z"
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ticket = (await response.Content.ReadFromJsonAsync<TicketDocument>())!;
        Assert.Equal("New", ticket.Status);
        Assert.Equal("Normal", ticket.Priority);
        Assert.True(ticket.CreatedAt > DateTimeOffset.UtcNow.AddMinutes(-1));

        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT \"CreatedById\" FROM \"Tickets\" WHERE \"Id\" = @id", database);
        command.Parameters.AddWithValue("id", ticket.Id);
        Assert.Equal(user, await command.ExecuteScalarAsync());
    }

    [Fact]
    public async Task Technician_can_read_queue_but_cannot_create_employee_tickets()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client, "technician.a@example.test");
        await ApiRequests.RefreshCsrfAsync(client);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/tickets/{Guid.NewGuid()}")).StatusCode);
        var response = await client.PostAsJsonAsync("/api/tickets", ValidRequest());
        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Anonymous_requests_are_unauthorized_and_missing_csrf_does_not_create_a_ticket()
    {
        using var anonymous = fixture.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/tickets")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/tickets", ValidRequest())).StatusCode);

        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        client.DefaultRequestHeaders.Remove("X-XSRF-TOKEN");
        var before = (await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets"))!.TotalCount;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tickets", ValidRequest())).StatusCode);
        Assert.Equal(before, (await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets"))!.TotalCount);
    }

    [Theory]
    [InlineData("title", "")]
    [InlineData("title", "   ")]
    [InlineData("description", " \r\n ")]
    [InlineData("category", "Unknown")]
    [InlineData("impact", "Urgent")]
    public async Task Invalid_ticket_fields_return_400_without_writes(string field, string value)
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        await ApiRequests.RefreshCsrfAsync(client);
        var payload = ValidRequest();
        payload[field] = value;
        var before = (await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets"))!.TotalCount;
        var response = await client.PostAsJsonAsync("/api/tickets", payload);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        Assert.Equal(before, (await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets"))!.TotalCount);
    }

    [Theory]
    [InlineData("title", 121)]
    [InlineData("description", 4001)]
    public async Task Oversized_text_is_rejected(string field, int length)
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        await ApiRequests.RefreshCsrfAsync(client);
        var payload = ValidRequest();
        payload[field] = new string('x', length);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tickets", payload)).StatusCode);
    }

    [Theory]
    [InlineData("category", null)]
    [InlineData("category", 0)]
    [InlineData("impact", null)]
    [InlineData("impact", 99)]
    public async Task Category_is_required_and_numeric_enum_values_are_rejected(string field, object? value)
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        await ApiRequests.RefreshCsrfAsync(client);
        var payload = ValidRequest();
        if (value is null) payload.Remove(field);
        else payload[field] = value;
        Assert.Equal(HttpStatusCode.BadRequest, (await client.PostAsJsonAsync("/api/tickets", payload)).StatusCode);
    }

    [Theory]
    [InlineData("?page=0")]
    [InlineData("?pageSize=0")]
    [InlineData("?pageSize=51")]
    [InlineData("?page=2147483647&pageSize=50")]
    public async Task Invalid_pagination_returns_400(string query)
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        Assert.Equal(HttpStatusCode.BadRequest, (await client.GetAsync("/api/tickets" + query)).StatusCode);
    }

    [Fact]
    public async Task Pagination_is_bounded_and_sorted_and_empty_pages_are_valid()
    {
        using var client = fixture.CreateClient();
        await ApiRequests.SignInAsync(client);
        var first = await CreateAsync(client);
        var second = await CreateAsync(client);
        var latest = (await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets?page=1&pageSize=1"))!;
        var next = (await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets?page=2&pageSize=1"))!;
        Assert.Equal(second.Id, Assert.Single(latest.Items).Id);
        Assert.Equal(first.Id, Assert.Single(next.Items).Id);
        Assert.Equal(1, latest.Page);
        Assert.Equal(1, latest.PageSize);
        Assert.Equal(latest.TotalCount, next.TotalCount);
        Assert.Empty((await client.GetFromJsonAsync<TicketPageDocument>("/api/tickets?page=100000&pageSize=50"))!.Items);
    }

    [Fact]
    public async Task A_failure_after_insert_commands_rolls_back_both_ticket_and_history()
    {
        using var failedHost = fixture.Factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddDbContext<HelpdeskDbContext>(options => options.AddInterceptors(new FailBeforeCommit()))));
        using var client = failedHost.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost"), AllowAutoRedirect = false });
        await ApiRequests.SignInAsync(client);
        await ApiRequests.RefreshCsrfAsync(client);
        var title = $"Atomic printer test {Guid.NewGuid():N}";
        var payload = ValidRequest();
        payload["title"] = title;
        var response = await client.PostAsJsonAsync("/api/tickets", payload);
        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);

        await using var database = new NpgsqlConnection(fixture.ConnectionString);
        await database.OpenAsync();
        await using var command = new NpgsqlCommand("SELECT COUNT(*) FROM \"Tickets\" WHERE \"Title\" = @title", database);
        command.Parameters.AddWithValue("title", title);
        Assert.Equal(0L, await command.ExecuteScalarAsync());
        command.CommandText = "SELECT COUNT(*) FROM \"TicketActivities\" a LEFT JOIN \"Tickets\" t ON a.\"TicketId\" = t.\"Id\" WHERE t.\"Id\" IS NULL";
        Assert.Equal(0L, await command.ExecuteScalarAsync());
    }

    private static Dictionary<string, object?> ValidRequest() => new()
    {
        ["title"] = "Documents are stuck in the office printer queue.",
        ["description"] = "The original document has not printed from the shared office printer.",
        ["category"] = "Printer",
        ["impact"] = "MyTeam"
    };

    private static async Task<TicketDocument> CreateAsync(HttpClient client)
    {
        await ApiRequests.RefreshCsrfAsync(client);
        var response = await client.PostAsJsonAsync("/api/tickets", ValidRequest());
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<TicketDocument>())!;
    }

    internal sealed class FailBeforeCommit : DbCommandInterceptor
    {
        public override async ValueTask<DbDataReader> ReaderExecutedAsync(DbCommand command, CommandExecutedEventData eventData,
            DbDataReader result, CancellationToken cancellationToken = default)
        {
            if (command.CommandText.Contains("INSERT INTO \"TicketActivities\"", StringComparison.Ordinal))
            {
                await result.DisposeAsync();
                throw new InvalidOperationException("Synthetic failure before the ticket transaction commits.");
            }
            return result;
        }
    }
}

public sealed record TicketDocument(Guid Id, string Reference, string Title, string Description, string Category,
    string Priority, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt);
public sealed record TicketPageDocument(TicketDocument[] Items, int Page, int PageSize, int TotalCount);
