using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Desktop.Services;
using MoissonMontreal.Tests.Fixtures;

using Npgsql;

namespace MoissonMontreal.Tests.Api;

/// <summary>
/// Checks when the API of a computer refuses to work on the shared database.
/// </summary>
[Trait("Category", "Integration")]
public class DatabaseGateTests(CatalogApiFactory factory) : IClassFixture<CatalogApiFactory>
{
    private const string AddedLater = "29991231235959_AddedLater";

    [Fact]
    public async Task A_computer_that_was_not_updated_is_refused_within_a_minute()
    {
        await factory.SignInAsAsync(RoleCodes.Admin);
        var clock = new Clock();
        await using var computer = Computer(services => services.AddSingleton<TimeProvider>(clock));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(computer)).StatusCode);

        await ExecuteAsync($"INSERT INTO \"__EFMigrationsHistory\" VALUES ('{AddedLater}', '10.0.0')");
        try
        {
            clock.Now += TimeSpan.FromMinutes(1);
            await AssertRefusedAsync(computer, DatabaseGate.ApplicationTooOld);
        }
        finally
        {
            await ExecuteAsync($"DELETE FROM \"__EFMigrationsHistory\" WHERE migration_id = '{AddedLater}'");
        }

        Assert.Equal(HttpStatusCode.OK, (await GetAsync(computer)).StatusCode);
    }

    [Fact]
    public async Task A_database_that_was_not_updated_is_refused()
    {
        await ExecuteAsync("CREATE DATABASE not_updated");
        await using var computer = Computer(database: new NpgsqlConnectionStringBuilder(factory.OwnerConnectionString) { Database = "not_updated" }.ConnectionString);

        await AssertRefusedAsync(computer, DatabaseGate.DatabaseTooOld);
    }

    [Fact]
    public async Task A_computer_without_a_password_is_refused()
    {
        await using var computer = Computer(passwordFile: Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString(), "database.bin"));

        await AssertRefusedAsync(computer, DatabaseGate.NotConfigured);
    }

    [Fact]
    public async Task A_database_that_does_not_answer_gives_a_message()
    {
        await using var computer = Computer(database: "Host=127.0.0.1;Port=1;Database=unused;Username=test;Timeout=2");

        await AssertRefusedAsync(computer, DatabaseGate.Unreachable);
    }

    private WebApplicationFactory<Program> Computer(Action<IServiceCollection>? services = null, string? database = null, string? passwordFile = null) =>
        factory.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Moisson", database ?? factory.ConnectionString);
            if (passwordFile is not null)
            {
                builder.UseSetting(DatabaseConnection.PasswordFileSetting, passwordFile);
            }

            builder.ConfigureServices(collection => services?.Invoke(collection));
        });

    private async Task<HttpResponseMessage> GetAsync(WebApplicationFactory<Program> computer)
    {
        var client = computer.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", factory.CreateToken());
        return await client.GetAsync("/api/me");
    }

    private async Task AssertRefusedAsync(WebApplicationFactory<Program> computer, string message)
    {
        var response = await GetAsync(computer);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal(message, (await response.Content.ReadFromJsonAsync<ProblemDetails>())!.Detail);
        Assert.NotEqual(ApiMessages.Unknown, ApiMessages.ToFrench(message));
    }

    private async Task ExecuteAsync(string sql)
    {
        await using var connection = new NpgsqlConnection(factory.OwnerConnectionString);
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow() => Now;
    }
}
