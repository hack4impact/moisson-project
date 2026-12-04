using System.Data.Common;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Api.Data.Configurations;
using MoissonMontreal.Core.Donors;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class DonorListSearchMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    private const string MigrationBeforeListSearch = "20261128005314_AddDonorProfile";

    [Fact]
    public async Task Migrate_FillsTheSearchName_OfExistingDonors_AndKeepsThemActive()
    {
        await using var context = CreateContext("donor_list_search_upgrade");
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeListSearch);
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO donors (name, type) VALUES
              ('Hélène  Tremblay', 'individual'),
              ('ÉCOLE Saint-Jérôme', 'organization'),
              ('O''Brien & Fils', 'organization');
            """);

        await context.Database.MigrateAsync();

        var donors = await context.Donors.AsNoTracking().ToDictionaryAsync(d => d.Name);
        Assert.Equal(3, donors.Count);
        Assert.Equal("helene tremblay", donors["Hélène  Tremblay"].SearchName);
        Assert.Equal("ecole saint-jerome", donors["ÉCOLE Saint-Jérôme"].SearchName);
        Assert.Equal("o'brien & fils", donors["O'Brien & Fils"].SearchName);
        Assert.All(donors.Values, donor => Assert.True(donor.IsActive));
    }

    [Fact]
    public async Task Migrate_FillsTheSearchName_LikeTheApp_ForEveryLatinLetter()
    {
        await using var context = CreateContext("donor_list_search_letters");
        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeListSearch);
        var letters = new StringBuilder();
        for (var code = 0xC0; code <= 0x24F; code++)
        {
            letters.Append((char)code);
        }

        var names = letters.ToString().Chunk(Donor.NameMaxLength).Select(chunk => new string(chunk)).ToList();
        foreach (var name in names)
        {
            await context.Database.ExecuteSqlAsync($"INSERT INTO donors (name, type) VALUES ({name}, 'organization')");
        }

        await context.Database.MigrateAsync();

        foreach (var name in names)
        {
            var searchName = await context.Database
                .SqlQuery<string>($"SELECT search_name AS \"Value\" FROM donors WHERE name = {name}")
                .SingleAsync();
            Assert.Equal(DonorSearch.Normalize(name), searchName);
        }
    }

    [Fact]
    public async Task Migrate_RemovesTheSearchNameDefault_SoADonorWithoutSearchNameIsRefused()
    {
        await using var context = CreateContext("donor_list_search_no_default");
        await context.Database.MigrateAsync();

        var exception = await Assert.ThrowsAsync<Npgsql.PostgresException>(() =>
            context.Database.ExecuteSqlRawAsync("INSERT INTO donors (name, type) VALUES ('Sans nom de recherche', 'organization');"));

        Assert.Equal(Npgsql.PostgresErrorCodes.NotNullViolation, exception.SqlState);
        Assert.Equal("search_name", exception.ColumnName);
    }

    [Fact]
    public async Task Migrate_CreatesTheTrigramIndexOnTheSearchName()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();

        var definition = await context.Database
            .SqlQuery<string>($"SELECT indexdef AS \"Value\" FROM pg_indexes WHERE indexname = {DonorConfiguration.SearchNameIndex}")
            .SingleAsync();

        Assert.Equal("CREATE INDEX ix_donors_search_name ON public.donors USING gin (search_name gin_trgm_ops)", definition);
    }

    [Fact]
    public async Task Donor_StoresTheSearchName_AndIsActiveByDefault()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        var active = new Donor { Name = "Hélène Roy " + Guid.NewGuid().ToString("N")[..8] };
        var inactive = new Donor { Name = "Ancien donateur", IsActive = false };
        context.Donors.AddRange(active, inactive);
        await context.SaveChangesAsync();

        await using var reader = CreateContext();
        var savedActive = await reader.Donors.SingleAsync(d => d.Id == active.Id);
        var savedInactive = await reader.Donors.SingleAsync(d => d.Id == inactive.Id);

        Assert.Equal(DonorSearch.Normalize(active.Name), savedActive.SearchName);
        Assert.StartsWith("helene roy ", savedActive.SearchName);
        Assert.True(savedActive.IsActive);
        Assert.False(savedInactive.IsActive);
    }

    [Fact]
    public async Task RollingBack_RemovesTheNewColumns_AndKeepsTheDonors()
    {
        await using var context = CreateContext("donor_list_search_rollback");
        await context.Database.MigrateAsync();
        context.Donors.Add(new Donor { Name = "Marie Tremblay", IsActive = false });
        await context.SaveChangesAsync();

        await context.GetService<IMigrator>().MigrateAsync(MigrationBeforeListSearch);

        var columns = await ColumnsAsync(context, "donors");
        Assert.DoesNotContain("is_active", columns);
        Assert.DoesNotContain("search_name", columns);
        var names = await context.Database.SqlQueryRaw<string>("SELECT name AS \"Value\" FROM donors").ToListAsync();
        Assert.Equal(["Marie Tremblay"], names);
    }

    private static async Task<List<string>> ColumnsAsync(MoissonDbContext context, string table) =>
        await context.Database
            .SqlQueryRaw<string>(
                "SELECT column_name::text AS \"Value\" FROM information_schema.columns WHERE table_name = {0} ORDER BY column_name",
                table)
            .ToListAsync();

    private MoissonDbContext CreateContext(string? database = null)
    {
        var connectionString = postgres.ConnectionString;
        if (database is not null)
        {
            var builder = new DbConnectionStringBuilder { ConnectionString = connectionString };
            builder["Database"] = database;
            connectionString = builder.ConnectionString;
        }

        return new MoissonDbContext(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(connectionString).Options);
    }
}
