using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;

using Npgsql;

namespace MoissonMontreal.Tests.Fixtures;

/// <summary>
/// Prepares a test database as the real one, so the API of the tests has the same limited access as on the computers.
/// </summary>
public static class ApplicationAccount
{
    public const string Password = "TestPassword12345";

    /// <summary>
    /// Applies the migrations and returns the connection string of the account of the computers.
    /// </summary>
    /// <param name="ownerConnectionString">Connection string of the owner of the database.</param>
    public static async Task<string> PrepareAsync(string ownerConnectionString)
    {
        await using var db = new MoissonDbContext(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(ownerConnectionString).Options);
        await DatabaseSetup.RunAsync(db, null, Password, TestReceiptIssuer.Signature);
        return ConnectionString(ownerConnectionString);
    }

    public static string ConnectionString(string ownerConnectionString) => new NpgsqlConnectionStringBuilder(ownerConnectionString)
    {
        Username = DatabaseSetup.ApplicationRole,
        Password = Password,
    }.ConnectionString;
}
