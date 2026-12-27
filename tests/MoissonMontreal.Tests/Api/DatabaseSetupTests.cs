using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Tests.Fixtures;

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
}
