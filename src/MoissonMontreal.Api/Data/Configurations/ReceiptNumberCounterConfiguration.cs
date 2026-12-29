using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules of the receipt_number_counters table, created with one series that starts at 0.
/// </summary>
public class ReceiptNumberCounterConfiguration : IEntityTypeConfiguration<ReceiptNumberCounter>
{
    /// <inheritdoc />
    public void Configure(EntityTypeBuilder<ReceiptNumberCounter> builder)
    {
        builder.ToTable(t => t.HasCheckConstraint(
            "ck_receipt_number_counters_last_number_in_range",
            $"last_number BETWEEN 0 AND {ReceiptNumber.LastSequence}"));

        builder.HasKey(c => c.Series);

        builder.Property(c => c.Series).HasMaxLength(10);

        builder.HasData(new ReceiptNumberCounter { Series = ReceiptNumber.Series, LastNumber = 0 });
    }
}
