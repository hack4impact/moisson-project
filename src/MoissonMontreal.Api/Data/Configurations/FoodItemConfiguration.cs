using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Column settings for the food_items table, including the links to the donor, to the catalog item and to the quality class.
/// </summary>
public class FoodItemConfiguration : IEntityTypeConfiguration<FoodItem>
{
    /// <summary>
    /// Name of the unique index on the source key, used to recognize a line that was already imported.
    /// </summary>
    public const string SourceKeyIndex = "ix_food_items_source_key";

    /// <summary>
    /// Longest source key.
    /// </summary>
    public const int SourceKeyMaxLength = 120;

    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<FoodItem> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_food_items_quantity_positive", "quantity > 0");
            t.HasCheckConstraint("ck_food_items_name_not_empty", "length(name) > 0");
            t.HasCheckConstraint("ck_food_items_unit_not_empty", "length(unit) > 0");
            t.HasCheckConstraint("ck_food_items_unit_price_positive", "unit_price > 0");
            t.HasCheckConstraint("ck_food_items_quality_percent_range", "quality_percent BETWEEN 0 AND 100");
            t.HasCheckConstraint("ck_food_items_value_not_negative", "value >= 0");
            t.HasCheckConstraint(
                "ck_food_items_frozen_value_complete",
                "(unit_price IS NULL) = (price_effective_date IS NULL) AND (unit_price IS NULL) = (quality_percent IS NULL) AND (unit_price IS NULL) = (value IS NULL)");
            t.HasCheckConstraint("ck_food_items_imported_has_source_key", "(donation_import_id IS NULL) = (source_key IS NULL)");
        });

        builder.Property(f => f.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(f => f.Name).HasMaxLength(255);

        builder.Property(f => f.Quantity).HasPrecision(12, 2);

        builder.Property(f => f.Unit).HasMaxLength(20);

        builder.Property(f => f.Quality).HasMaxLength(1);

        builder.Property(f => f.CreatedAt).HasDefaultValueSql("now()");

        builder.Property(f => f.BusinessCentralCode).HasMaxLength(50);

        builder.Property(f => f.UnitPrice).HasPrecision(12, 4);

        builder.Property(f => f.QualityPercent).HasPrecision(5, 2);

        builder.Property(f => f.Value).HasPrecision(12, 2);

        builder.Property(f => f.SourceKey).HasMaxLength(SourceKeyMaxLength);

        builder.HasIndex(f => f.SourceKey)
            .IsUnique()
            .HasDatabaseName(SourceKeyIndex);

        builder.HasOne(f => f.DonationImport)
            .WithMany(i => i.FoodItems)
            .HasForeignKey(f => f.DonationImportId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.Donor)
            .WithMany(d => d.FoodItems)
            .HasForeignKey(f => f.DonorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.CatalogItem)
            .WithMany()
            .HasForeignKey(f => f.CatalogItemId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(f => f.QualityClass)
            .WithMany()
            .HasForeignKey(f => f.Quality)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
