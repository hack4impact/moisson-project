using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules of the receipt_signatures table, the signatures printed on the receipts.
/// </summary>
public class ReceiptSignatureConfiguration : IEntityTypeConfiguration<ReceiptSignature>
{
    /// <summary>
    /// Configures the columns and the constraints of the receipt_signatures table.
    /// </summary>
    /// <param name="builder">Builder used to configure the signature entity.</param>
    public void Configure(EntityTypeBuilder<ReceiptSignature> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_receipt_signatures_image_size", $"octet_length(image) BETWEEN 1 AND {ReceiptSignature.ImageMaxBytes}"));
        builder.Property(s => s.AddedAt).HasDefaultValueSql("now()");
    }
}
