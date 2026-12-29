using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Donations;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules of the donation_imports table and its links to the donor and the employee.
/// </summary>
public class DonationImportConfiguration : IEntityTypeConfiguration<DonationImport>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<DonationImport> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_donation_imports_file_name_not_empty", "length(file_name) > 0");
            t.HasCheckConstraint("ck_donation_imports_file_sha256_format", "file_sha256 ~ '^[0-9a-f]{64}$'");
            t.HasCheckConstraint("ck_donation_imports_document_number_not_empty", "length(document_number) > 0");
            t.HasCheckConstraint("ck_donation_imports_donor_code_not_empty", "length(donor_code) > 0");
            t.HasCheckConstraint("ck_donation_imports_status_valid", EnumColumn.IsValid<DonationImportStatus>("status"));
            t.HasCheckConstraint(
                "ck_donation_imports_counts_add_up",
                "rows_imported >= 0 AND rows_rejected >= 0 AND rows_already_imported >= 0 AND rows_read = rows_imported + rows_rejected + rows_already_imported");
            t.HasCheckConstraint("ck_donation_imports_total_value_not_negative", "total_value >= 0");
        });

        builder.Property(i => i.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(i => i.FileName).HasMaxLength(DonationImport.FileNameMaxLength);

        builder.Property(i => i.FileSha256).HasMaxLength(64).IsFixedLength();

        builder.HasIndex(i => i.FileSha256);

        builder.Property(i => i.DocumentNumber).HasMaxLength(DonationImport.DocumentNumberMaxLength);

        builder.Property(i => i.DonorCode).HasMaxLength(DonationImport.DonorCodeMaxLength);

        builder.Property(i => i.Status).HasConversion<string>().HasMaxLength(30);

        builder.Property(i => i.TotalValue).HasPrecision(14, 2);

        builder.Property(i => i.ImportedAt).HasDefaultValueSql("now()");

        builder.HasIndex(i => i.ImportedAt);

        builder.HasOne(i => i.Donor)
            .WithMany()
            .HasForeignKey(i => i.DonorId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(i => i.ImportedBy)
            .WithMany()
            .HasForeignKey(i => i.ImportedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
