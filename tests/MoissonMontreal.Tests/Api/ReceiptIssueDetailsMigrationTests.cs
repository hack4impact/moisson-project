using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using MoissonMontreal.Api.Data;
using MoissonMontreal.Tests.Fixtures;

namespace MoissonMontreal.Tests.Api;

[Trait("Category", "Integration")]
public class ReceiptIssueDetailsMigrationTests(PostgresFixture postgres) : IClassFixture<PostgresFixture>
{
    [Fact]
    public async Task Migrate_FreezesTheReceiptsIssuedBeforeIt_AndLeavesTheOthersEmpty()
    {
        await using var context = CreateContext("receipt_issue_details_existing");
        await context.GetService<IMigrator>().MigrateAsync("20261204063259_AddDonationImports");
        await context.Database.ExecuteSqlRawAsync("""
            INSERT INTO users (email, display_name, role_id) VALUES ('philanthropy@moissonmontreal.org', 'Sam Philanthropy', 1);
            INSERT INTO donors (name, search_name, type, address, city, province, postal_code)
            VALUES ('Boulangerie Saint-Éloi', 'boulangerie saint-eloi', 'organization', '4500, boulevard Saint-Laurent', 'Montréal', 'QC', 'H2T 1R2');
            INSERT INTO food_items (donor_id, name, quantity, unit, donation_date, quality)
            SELECT id, 'Pain', 12.50, 'kg', '2026-11-03', 'B' FROM donors;
            INSERT INTO food_items (donor_id, name, quantity, unit, donation_date, quality)
            SELECT id, 'Pommes', 3, 'kg', '2026-11-04', 'A' FROM donors;
            INSERT INTO receipts (donor_id, total_amount, status, receipt_number, created_at)
            SELECT id, 37.50, 'Issued', 'DEN_000001', '2026-11-05T10:00:00Z' FROM donors;
            INSERT INTO receipts (donor_id, total_amount, status, created_at)
            SELECT id, 7.47, 'Approved', '2026-11-06T10:00:00Z' FROM donors;
            INSERT INTO receipt_items (receipt_id, food_item_id, donor_id, quantity, unit, unit_price, quality_percent)
            SELECT r.id, f.id, r.donor_id, 12.50, 'kg', 4.00, 75 FROM receipts r, food_items f WHERE r.total_amount = 37.50 AND f.name = 'Pain';
            INSERT INTO receipt_items (receipt_id, food_item_id, donor_id, quantity, unit, unit_price, quality_percent)
            SELECT r.id, f.id, r.donor_id, 3, 'kg', 2.49, 100 FROM receipts r, food_items f WHERE r.total_amount = 7.47 AND f.name = 'Pommes';
            INSERT INTO receipt_status_changes (receipt_id, from_status, to_status, changed_by_user_id, changed_at)
            SELECT r.id, 'Approved', 'Issued', u.id, '2026-11-07T15:00:00Z' FROM receipts r, users u WHERE r.total_amount = 37.50;
            """);

        await context.Database.MigrateAsync();

        var receipts = await context.Receipts.AsNoTracking().Include(r => r.Items).OrderBy(r => r.TotalAmount).ToListAsync();
        var approved = receipts[0];
        var issued = receipts[1];
        Assert.Equal("Boulangerie Saint-Éloi", issued.DonorName);
        Assert.Equal("4500, boulevard Saint-Laurent", issued.DonorAddress);
        Assert.Equal("H2T 1R2", issued.DonorPostalCode);
        Assert.Equal(new DateTimeOffset(2026, 11, 7, 15, 0, 0, TimeSpan.Zero), issued.IssuedAt);
        Assert.Equal(0m, issued.AdvantageAmount);
        var line = Assert.Single(issued.Items);
        Assert.Equal("Pain", line.Description);
        Assert.Equal(new DateOnly(2026, 11, 3), line.DonationDate);
        Assert.Null(approved.DonorName);
        Assert.Null(approved.IssuedAt);
        Assert.Null(Assert.Single(approved.Items).Description);
    }

    private MoissonDbContext CreateContext(string database)
    {
        var builder = new DbConnectionStringBuilder { ConnectionString = postgres.ConnectionString };
        builder["Database"] = database;
        return new MoissonDbContext(new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(builder.ConnectionString).Options);
    }
}
