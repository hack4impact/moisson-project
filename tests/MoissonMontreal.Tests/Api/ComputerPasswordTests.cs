using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Networks;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Tokens;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Docs;
using MoissonMontreal.Tests.Fixtures;

using Testcontainers.PostgreSql;

namespace MoissonMontreal.Tests.Api;

/// <summary>
/// Runs the Supabase function that gives the password of the database, and checks who receives it.
/// </summary>
[Trait("Category", "Integration")]
public sealed class ComputerPasswordTests : IAsyncLifetime
{
    private readonly INetwork _network = new NetworkBuilder().Build();
    private readonly PostgreSqlContainer _postgres;
    private readonly AuthenticatedApiFactory _api = new();
    private IContainer _function = null!;

    public ComputerPasswordTests() =>
        _postgres = new PostgreSqlBuilder("postgres:17").WithNetwork(_network).WithNetworkAliases("postgres").Build();

    private Uri FunctionUrl => new($"http://{_function.Hostname}:{_function.GetMappedPublicPort(8000)}/");

    public async Task InitializeAsync()
    {
        await _postgres.StartAsync();
        await ApplicationAccount.PrepareAsync(_postgres.GetConnectionString());
        var key = JsonWebKeyConverter.ConvertFromRSASecurityKey(new RsaSecurityKey(((RsaSecurityKey)_api.SigningKey).Rsa.ExportParameters(false)));
        var keys = JsonSerializer.Serialize(new { keys = new[] { new { kty = "RSA", alg = "RS256", use = "sig", n = key.N, e = key.E } } });
        _function = new ContainerBuilder("denoland/deno:2.5.6")
            .WithNetwork(_network)
            .WithPortBinding(8000, true)
            .WithEnvironment("SUPABASE_DB_URL", $"postgres://{PostgreSqlBuilder.DefaultUsername}:{PostgreSqlBuilder.DefaultPassword}@postgres/postgres")
            .WithEnvironment("ENTRA_KEYS_URL", "data:application/json;base64," + Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes(keys)))
            .WithResourceMapping(new FileInfo(Path.Combine(RepositoryPaths.Root, "infra", "supabase", "functions", "computer-password", "index.ts")), "/app/")
            .WithCommand("run", "--allow-net", "--allow-env", "/app/index.ts")
            .WithWaitStrategy(Wait.ForUnixContainer().UntilMessageIsLogged("Listening on"))
            .Build();
        await _function.StartAsync();
    }

    public async Task DisposeAsync()
    {
        await _function.DisposeAsync();
        await _postgres.DisposeAsync();
        await _network.DisposeAsync();
        await _api.DisposeAsync();
    }

    [Fact]
    public async Task Only_an_active_employee_of_moisson_receives_the_password()
    {
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_api.CreateToken()));

        await SaveUserAsync(null, isActive: true);
        using (var response = await AskAsync(_api.CreateToken()))
        {
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal(ApplicationAccount.Password, (await response.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("password").GetString());
            Assert.True(response.Headers.CacheControl!.NoStore);
        }

        string[] refused =
        [
            "", "not-a-token",
            _api.CreateToken(tenantId: "22222222-2222-2222-2222-222222222222"),
            _api.CreateToken(audience: "another-application"),
            _api.CreateToken(scope: "another_scope"),
            _api.CreateToken(expires: DateTime.UtcNow.AddMinutes(-10)),
            _api.CreateToken(signingKey: new RsaSecurityKey(RSA.Create(2048))),
        ];
        foreach (var token in refused)
        {
            Assert.Equal(HttpStatusCode.Unauthorized, await StatusAsync(token));
        }

        using var client = new HttpClient();
        Assert.Equal(HttpStatusCode.MethodNotAllowed, (await client.GetAsync(FunctionUrl)).StatusCode);

        await SaveUserAsync(null, isActive: false);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_api.CreateToken()));
        // The email is already linked to the Microsoft account of someone else.
        await SaveUserAsync(Guid.NewGuid(), isActive: true);
        Assert.Equal(HttpStatusCode.Forbidden, await StatusAsync(_api.CreateToken()));
    }

    [Fact]
    public async Task The_account_of_the_computers_cannot_read_the_table_of_the_password()
    {
        await using var database = new Npgsql.NpgsqlConnection(ApplicationAccount.ConnectionString(_postgres.GetConnectionString()));
        await database.OpenAsync();
        await using var command = new Npgsql.NpgsqlCommand("SELECT password FROM moisson_private.computer_password", database);
        var refused = await Assert.ThrowsAsync<Npgsql.PostgresException>(() => command.ExecuteScalarAsync());
        Assert.Equal(Npgsql.PostgresErrorCodes.InsufficientPrivilege, refused.SqlState);
    }

    [Fact]
    public async Task A_new_computer_connects_at_the_first_sign_in_and_again_after_the_password_changed()
    {
        var store = new MemoryPasswordStore();
        await using var computer = _api.WithWebHostBuilder(builder =>
        {
            builder.UseSetting("ConnectionStrings:Moisson", ApplicationAccount.ConnectionString(_postgres.GetConnectionString()));
            builder.UseSetting(DatabaseConnection.PasswordFileSetting, "used");
            builder.UseSetting(ComputerConnector.PasswordUrlSetting, FunctionUrl.ToString());
            builder.ConfigureTestServices(services => services.AddSingleton<IPasswordStore>(store));
        });
        using var client = computer.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _api.CreateToken());

        Assert.Equal(HttpStatusCode.Forbidden, (await client.GetAsync("/api/me")).StatusCode);
        Assert.Null(store.Password);

        await SaveUserAsync(Guid.Parse(AuthenticatedApiFactory.ObjectId), isActive: true);
        var answers = await Task.WhenAll(client.GetAsync("/api/me"), client.GetAsync("/api/dashboard"), client.GetAsync("/api/donors"));
        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.OK, answer.StatusCode));
        Assert.Equal(ApplicationAccount.Password, store.Password);

        await using (var db = CreateDbContext())
        {
            await DatabaseSetup.RunAsync(db, null, "AnotherPassword12345");
        }

        // A computer that restarts after the change.
        await using var restarted = computer.WithWebHostBuilder(_ => { });
        using var later = restarted.CreateClient();
        later.DefaultRequestHeaders.Authorization = client.DefaultRequestHeaders.Authorization;
        store.Password = "OldPassword1234567";
        Assert.Equal(HttpStatusCode.OK, (await later.GetAsync("/api/me")).StatusCode);
        Assert.Equal("AnotherPassword12345", store.Password);
    }

    private async Task<HttpStatusCode> StatusAsync(string token)
    {
        using var response = await AskAsync(token);
        return response.StatusCode;
    }

    private async Task<HttpResponseMessage> AskAsync(string token)
    {
        using var client = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, FunctionUrl);
        request.Headers.TryAddWithoutValidation("Authorization", $"Bearer {token}");
        return await client.SendAsync(request);
    }

    private MoissonDbContext CreateDbContext() =>
        new(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(_postgres.GetConnectionString()).Options);

    private async Task SaveUserAsync(Guid? objectId, bool isActive)
    {
        await using var db = CreateDbContext();
        await db.Users.ExecuteDeleteAsync();
        db.Users.Add(new User
        {
            Email = AuthenticatedApiFactory.Email,
            DisplayName = AuthenticatedApiFactory.Name,
            RoleId = await db.Roles.Where(r => r.Code == RoleCodes.Admin).Select(r => r.Id).SingleAsync(),
            IsActive = isActive,
            EntraObjectId = objectId,
        });
        await db.SaveChangesAsync();
    }
}
