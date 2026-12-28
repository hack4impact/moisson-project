using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Tests.Fixtures;

using Npgsql;

namespace MoissonMontreal.Tests.Api;

/// <summary>
/// Checks what a deployment does to a new database.
/// </summary>
[Trait("Category", "Integration")]
public class DatabaseSetupTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task The_first_admin_is_created_once()
    {
        await using var db = new MoissonDbContext(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(postgres.ConnectionString).Options);

        await DatabaseSetup.RunAsync(db, null);
        Assert.False(await db.Users.AnyAsync());
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseSetup.RunAsync(db, "not an email"));

        await DatabaseSetup.RunAsync(db, " first@example.org ");
        await DatabaseSetup.RunAsync(db, "second@example.org");

        var admin = await db.Users.Include(u => u.Role).SingleAsync();
        Assert.Equal(("first@example.org", RoleCodes.Admin, true), (admin.Email, admin.Role.Code, admin.IsActive));
    }

    [Fact]
    public async Task The_data_api_of_supabase_cannot_read_the_tables()
    {
        await using var connection = new NpgsqlConnection(postgres.ConnectionString);
        await connection.OpenAsync();
        await RunAsync("CREATE DATABASE supabase");
        await connection.ChangeDatabaseAsync("supabase");
        // What Supabase does in a new project.
        await RunAsync("CREATE ROLE anon; ALTER DEFAULT PRIVILEGES IN SCHEMA public GRANT ALL ON TABLES TO anon");
        var options = new DbContextOptionsBuilder<MoissonDbContext>()
            .UseNpgsql(new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "supabase" }.ConnectionString).Options;
        await using var db = new MoissonDbContext(options);

        await db.Database.MigrateAsync();
        Assert.Equal(true, await RunAsync("SELECT has_table_privilege('anon', 'donors', 'SELECT')"));
        await DatabaseSetup.RunAsync(db, null);

        Assert.Equal(0L, await RunAsync("SELECT count(*) FROM information_schema.role_table_grants WHERE grantee = 'anon'"));
        await RunAsync("CREATE TABLE added_later (id int)");
        Assert.Equal(false, await RunAsync("SELECT has_table_privilege('anon', 'added_later', 'SELECT')"));

        async Task<object?> RunAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, connection);
            return await command.ExecuteScalarAsync();
        }
    }
}
