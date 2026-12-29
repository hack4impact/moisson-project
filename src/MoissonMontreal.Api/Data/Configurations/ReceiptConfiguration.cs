using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules of the receipts table and its link to the donors table.
/// </summary>
public class ReceiptConfiguration : IEntityTypeConfiguration<Receipt>
{
    /// <summary>
    /// Name of the unique index on the receipt number.
    /// </summary>
    public const string ReceiptNumberIndex = "ix_receipts_receipt_number";

    /// <summary>
    /// Name of the unique index on the replaced receipt, so that a receipt is replaced only once.
    /// </summary>
    public const string ReplacesReceiptIdIndex = "ix_receipts_replaces_receipt_id";

    /// <summary>
    /// Configures the columns, constraint and donor relationship of the receipts table.
    /// </summary>
    /// <param name="builder">Builder used to configure the receipt entity.</param>
    public void Configure(EntityTypeBuilder<Receipt> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_receipts_total_amount_not_negative", "total_amount >= 0");
            t.HasCheckConstraint("ck_receipts_status_valid", ReceiptStatusColumn.IsValid("status"));
            t.HasCheckConstraint(
                "ck_receipts_receipt_number_format",
                $"receipt_number ~ '^{ReceiptNumber.Series}_[0-9]{{{ReceiptNumber.Digits}}}$'");
            t.HasCheckConstraint(
                "ck_receipts_issued_has_receipt_number",
                $"status <> '{nameof(ReceiptStatus.Issued)}' OR receipt_number IS NOT NULL");
            t.HasCheckConstraint(
                "ck_receipts_receipt_number_only_once_issued",
                $"status IN ('{nameof(ReceiptStatus.Issued)}', '{nameof(ReceiptStatus.Cancelled)}') OR receipt_number IS NULL");
            t.HasCheckConstraint(
                "ck_receipts_advantage_amount_range",
                "advantage_amount >= 0 AND (advantage_amount = 0 OR advantage_amount <= total_amount)");
            t.HasCheckConstraint(
                "ck_receipts_issued_details_frozen",
                "receipt_number IS NULL OR (issued_at IS NOT NULL AND donor_name IS NOT NULL)");
            t.HasCheckConstraint("ck_receipts_replaces_another_receipt", "replaces_receipt_id <> id");
        });

        builder.Property(r => r.Id).HasDefaultValueSql("gen_random_uuid()");

        builder.Property(r => r.TotalAmount).HasPrecision(12, 2);

        builder.Property(r => r.ReceiptDate).HasDefaultValueSql("(now() AT TIME ZONE 'America/Montreal')::date");

        builder.Property(r => r.CreatedAt).HasDefaultValueSql("now()");

        builder.Property(r => r.Status)
            .HasConversion<string>()
            .HasMaxLength(ReceiptStatusColumn.MaxLength)
            .HasDefaultValue(ReceiptStatus.Draft);

        builder.Property(r => r.ReceiptNumber).HasMaxLength(ReceiptNumber.MaxLength);

        builder.HasIndex(r => r.ReceiptNumber)
            .IsUnique()
            .HasDatabaseName(ReceiptNumberIndex);

        builder.Property(r => r.AdvantageAmount).HasPrecision(12, 2).HasDefaultValue(0m);

        builder.Property(r => r.DonorName).HasMaxLength(Donor.NameMaxLength);

        builder.Property(r => r.DonorCity).HasMaxLength(Donor.CityMaxLength);

        builder.Property(r => r.DonorProvince).HasMaxLength(Donor.ProvinceMaxLength);

        builder.Property(r => r.DonorPostalCode).HasMaxLength(Donor.PostalCodeMaxLength);

        builder.HasIndex(r => r.ReplacesReceiptId)
            .IsUnique()
            .HasDatabaseName(ReplacesReceiptIdIndex);

        builder.HasOne(r => r.ReplacesReceipt)
            .WithOne()
            .HasForeignKey<Receipt>(r => r.ReplacesReceiptId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(r => r.Donor)
            .WithMany()
            .HasForeignKey(r => r.DonorId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}