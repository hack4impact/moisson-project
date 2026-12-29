using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules of the donation_import_errors table and its link to the import.
/// </summary>
public class DonationImportErrorConfiguration : IEntityTypeConfiguration<DonationImportError>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DonationImportError> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_donation_import_errors_row_number_positive", "row_number >= 1");
            t.HasCheckConstraint("ck_donation_import_errors_code_valid", EnumColumn.IsValid<DonationImportErrorCode>("code"));
            t.HasCheckConstraint("ck_donation_import_errors_message_not_empty", "length(message) > 0");
        });

        builder.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(e => e.Code).HasConversion<string>().HasMaxLength(30);

        builder.Property(e => e.Message).HasMaxLength(DonationImportError.MessageMaxLength);

        builder.Property(e => e.BusinessCentralCode).HasMaxLength(50);

        builder.Property(e => e.Description).HasMaxLength(DonationImportError.DescriptionMaxLength);

        builder.Property(e => e.Unit).HasMaxLength(DonationImportError.UnitMaxLength);

        builder.HasIndex(e => new { e.DonationImportId, e.RowNumber });

        builder.HasOne(e => e.DonationImport)
            .WithMany(i => i.Errors)
            .HasForeignKey(e => e.DonationImportId)
            .OnDelete(DeleteBehavior.Cascade);
    }
}
