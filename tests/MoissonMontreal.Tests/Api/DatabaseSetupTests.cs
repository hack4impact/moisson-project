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
    public async Task A_signature_is_added_once_and_never_changed()
    {
        await using var db = new MoissonDbContext(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(postgres.ConnectionString).Options);

        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseSetup.RunAsync(db, null, signature: [1, 2, 3]));
        await DatabaseSetup.RunAsync(db, null, signature: TestReceiptIssuer.Signature);
        await DatabaseSetup.RunAsync(db, null, signature: TestReceiptIssuer.Signature);
        await DatabaseSetup.RunAsync(db, null);
        await DatabaseSetup.RunAsync(db, null, signature: TestReceiptIssuer.OtherSignature);

        var images = await db.ReceiptSignatures.OrderBy(s => s.Id).Select(s => s.Image).ToListAsync();
        Assert.Equal([TestReceiptIssuer.Signature, TestReceiptIssuer.OtherSignature], images);
        foreach (var sql in new[] { "UPDATE receipt_signatures SET added_at = now()", "DELETE FROM receipt_signatures" })
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => db.Database.ExecuteSqlRawAsync(sql));
            Assert.Equal(PostgresErrorCodes.IntegrityConstraintViolation, exception.SqlState);
        }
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

    [Fact]
    public async Task The_account_of_the_computers_can_only_do_what_the_api_needs()
    {
        await using (var owner = new NpgsqlConnection(postgres.ConnectionString))
        {
            await owner.OpenAsync();
            await using var create = new NpgsqlCommand("CREATE DATABASE computers", owner);
            await create.ExecuteNonQueryAsync();
        }

        var database = new NpgsqlConnectionStringBuilder(postgres.ConnectionString) { Database = "computers" }.ConnectionString;
        await using var db = new MoissonDbContext(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(database).Options);
        await db.Database.MigrateAsync();
        // Supabase can turn this on by itself for every new table.
        await db.Database.ExecuteSqlRawAsync("ALTER TABLE roles ENABLE ROW LEVEL SECURITY");
        await Assert.ThrowsAsync<InvalidOperationException>(() => DatabaseSetup.RunAsync(db, null, "too short"));
        await DatabaseSetup.RunAsync(db, null, "FirstPassword12345");
        await DatabaseSetup.RunAsync(db, null, ApplicationAccount.Password);
        await DatabaseSetup.RunAsync(db, null);

        await using var computer = new NpgsqlConnection(ApplicationAccount.ConnectionString(database));
        await computer.OpenAsync();
        Assert.True((long)(await RunAsync("SELECT count(*) FROM roles"))! > 0);
        string[] refused =
        [
            "CREATE TABLE extra (id int)", "DROP TABLE donors", "TRUNCATE receipts CASCADE", "ALTER TABLE receipt_events DISABLE TRIGGER ALL",
            "DELETE FROM receipts", "DELETE FROM donors", "DELETE FROM users", "DELETE FROM receipt_events", "UPDATE receipt_events SET occurred_at = now()",
            "UPDATE receipt_status_changes SET reason = ''", "DELETE FROM user_account_changes", "UPDATE roles SET code = code", "INSERT INTO receipt_signatures (image) VALUES ('x')", "DELETE FROM \"__EFMigrationsHistory\"",
        ];
        foreach (var sql in refused)
        {
            var exception = await Assert.ThrowsAsync<PostgresException>(() => RunAsync(sql));
            Assert.Equal((sql, PostgresErrorCodes.InsufficientPrivilege), (sql, exception.SqlState));
        }

        async Task<object?> RunAsync(string sql)
        {
            await using var command = new NpgsqlCommand(sql, computer);
            return await command.ExecuteScalarAsync();
        }
    }
}
