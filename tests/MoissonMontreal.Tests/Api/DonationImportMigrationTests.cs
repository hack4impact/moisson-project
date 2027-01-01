using System.Data.Common;

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class DonationImportMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Migrate_KeepsTheExistingDonations_WithoutAFrozenValue()
    {
        await using var context = CreateContext("donation_imports_existing");
        await context.GetService<IMigrator>().MigrateAsync("20261128005314_AddDonorProfile");
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO donors (name, type) VALUES ('Boulangerie Saint-Laurent', 'organization');
            INSERT INTO food_items (donor_id, name, quantity, unit, donation_date, quality)
            SELECT id, 'Pain', 12.5, 'kg', '2026-11-03', 'B' FROM donors;
            """);

        await context.Database.MigrateAsync();

        var item = await context.FoodItems.SingleAsync();
        Assert.Equal((null, null, null, null, null), (item.UnitPrice, item.QualityPercent, item.Value, item.SourceKey, item.DonationImportId));
    }

    [Fact]
    public async Task FoodItem_StoresTheFrozenValueAsExactDecimals()
    {
        var seed = await SeedAsync();

        await using (var context = CreateContext())
        {
            context.FoodItems.Add(ImportedItem(seed, "DOC-1/1000094#1", unitPrice: 0.1235m, percent: 62.50m, value: 0.08m));
            await context.SaveChangesAsync();
        }

        await using var check = CreateContext();
        var item = await check.FoodItems.SingleAsync(f => f.SourceKey == "DOC-1/1000094#1");
        Assert.Equal((0.1235m, 62.50m, 0.08m), (item.UnitPrice, item.QualityPercent, item.Value));
    }

    [Fact]
    public async Task FoodItem_RejectsTheSameSourceLineTwice()
    {
        var seed = await SeedAsync();
        await using (var context = CreateContext())
        {
            context.FoodItems.Add(ImportedItem(seed, "DOC-2/1000094#1"));
            await context.SaveChangesAsync();
        }

        await using var again = CreateContext();
        again.FoodItems.Add(ImportedItem(seed, "DOC-2/1000094#1"));

        await PostgresConstraintAssertions.AssertViolatesConstraintAsync(again, "ix_food_items_source_key");
    }

    [Fact]
    public async Task FoodItem_RejectsAPartlyFrozenValue()
    {
        var seed = await SeedAsync();
        await using var context = CreateContext();
        var item = ImportedItem(seed, "DOC-3/1000094#1");
        item.Value = null;
        context.FoodItems.Add(item);

        await PostgresConstraintAssertions.AssertViolatesConstraintAsync(context, "ck_food_items_frozen_value_complete");
    }

    [Fact]
    public async Task FoodItem_RejectsAnImportedLineWithoutSourceKey()
    {
        var seed = await SeedAsync();
        await using var context = CreateContext();
        var item = ImportedItem(seed, "DOC-4/1000094#1");
        item.SourceKey = null;
        context.FoodItems.Add(item);

        await PostgresConstraintAssertions.AssertViolatesConstraintAsync(context, "ck_food_items_imported_has_source_key");
    }

    [Fact]
    public async Task DonationImport_RejectsCountsThatDoNotAddUp()
    {
        var seed = await SeedAsync();
        await using var context = CreateContext();
        var import = NewImport(seed);
        import.RowsRead = 10;
        context.DonationImports.Add(import);

        await PostgresConstraintAssertions.AssertViolatesConstraintAsync(context, "ck_donation_imports_counts_add_up");
    }

    [Fact]
    public async Task DonationImport_RejectsAChecksumThatIsNotSha256()
    {
        var seed = await SeedAsync();
        await using var context = CreateContext();
        var import = NewImport(seed);
        import.FileSha256 = new string('Z', 64);
        context.DonationImports.Add(import);

        await PostgresConstraintAssertions.AssertViolatesConstraintAsync(context, "ck_donation_imports_file_sha256_format");
    }

    [Fact]
    public async Task DonationImport_KeepsItsErrors_AndDeletesThemWithIt()
    {
        var seed = await SeedAsync();
        await using var context = CreateContext();
        await context.DonationImportErrors.Where(e => e.DonationImportId == seed.ImportId).ExecuteDeleteAsync();
        context.DonationImportErrors.Add(new DonationImportError
        {
            DonationImportId = seed.ImportId,
            RowNumber = 4,
            Code = DonationImportErrorCode.UnmappedItem,
            Message = "The Business Central item 9999 is not matched to a catalog item yet.",
            BusinessCentralCode = "9999",
        });
        await context.SaveChangesAsync();

        Assert.Equal(DonationImportErrorCode.UnmappedItem, (await context.DonationImportErrors.SingleAsync(e => e.DonationImportId == seed.ImportId)).Code);
    }

    private async Task<Seed> SeedAsync()
    {
        await using var context = CreateContext();
        await context.Database.MigrateAsync();
        var roleId = await context.Roles.Where(r => r.Code == RoleCodes.Philanthropy).Select(r => r.Id).SingleAsync();
        var user = new User { Email = $"{Guid.NewGuid():N}@moissonmontreal.org", DisplayName = "Sam Philanthropy", RoleId = roleId };
        var donor = new Donor { Name = "Boulangerie Saint-Laurent" };
        context.Users.Add(user);
        context.Donors.Add(donor);
        await context.SaveChangesAsync();
        var import = NewImport(new Seed(donor.Id, user.Id, Guid.Empty));
        context.DonationImports.Add(import);
        await context.SaveChangesAsync();
        return new Seed(donor.Id, user.Id, import.Id);
    }

    private static DonationImport NewImport(Seed seed) => new()
    {
        FileName = "COMA-000295.xlsx",
        FileSha256 = new string('a', 64),
        DocumentNumber = "COMA-000295",
        DonorCode = "F-100",
        DonorId = seed.DonorId,
        DonationDate = new DateOnly(2026, 11, 15),
        Status = DonationImportStatus.Imported,
        RowsRead = 1,
        RowsImported = 1,
        TotalValue = 600.00m,
        ImportedByUserId = seed.UserId,
    };

    private static FoodItem ImportedItem(Seed seed, string sourceKey, decimal unitPrice = 12.50m, decimal percent = 100m, decimal value = 600.00m) => new()
    {
        DonorId = seed.DonorId,
        Name = "Citron lime",
        Quantity = 48m,
        Unit = "CA",
        DonationDate = new DateOnly(2026, 11, 15),
        Quality = "A",
        BusinessCentralCode = "1000094",
        UnitPrice = unitPrice,
        PriceEffectiveDate = new DateOnly(2026, 11, 1),
        QualityPercent = percent,
        Value = value,
        DonationImportId = seed.ImportId,
        SourceKey = sourceKey,
    };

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

    private sealed record Seed(Guid DonorId, int UserId, Guid ImportId);
}
