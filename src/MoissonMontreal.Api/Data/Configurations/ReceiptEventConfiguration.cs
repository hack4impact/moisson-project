using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules of the receipt_events table, the log of the changes made to the content of a receipt.
/// </summary>
public class ReceiptEventConfiguration : IEntityTypeConfiguration<ReceiptEvent>
{
    /// <summary>
    /// Longest kind of event stored, such as LineChanged.
    /// </summary>
    private const int KindMaxLength = 20;

    /// <summary>
    /// Configures the columns, the constraints and the links of the receipt_events table.
    /// </summary>
    /// <param name="builder">Builder used to configure the event entity.</param>
    public void Configure(EntityTypeBuilder<ReceiptEvent> builder)
    {
        builder.ToTable(t =>
        {
            t.HasCheckConstraint("ck_receipt_events_kind_valid", EnumColumn.IsValid<ReceiptEventKind>("kind"));
            t.HasCheckConstraint("ck_receipt_events_line_has_item", $"kind = '{nameof(ReceiptEventKind.Created)}' OR item_name IS NOT NULL");
        });

        builder.Property(e => e.Id).HasDefaultValueSql("gen_random_uuid()");
        builder.Property(e => e.Kind).HasConversion<string>().HasMaxLength(KindMaxLength);
        builder.Property(e => e.ItemName).HasMaxLength(ReceiptEvent.ItemNameMaxLength);
        builder.Property(e => e.OldValues).HasMaxLength(ReceiptEvent.ValuesMaxLength);
        builder.Property(e => e.NewValues).HasMaxLength(ReceiptEvent.ValuesMaxLength);
        builder.Property(e => e.OccurredAt).HasDefaultValueSql("now()");

        builder.HasIndex(e => new { e.ReceiptId, e.OccurredAt });

        builder.HasOne(e => e.Receipt)
            .WithMany(r => r.Events)
            .HasForeignKey(e => e.ReceiptId)
            .OnDelete(DeleteBehavior.Restrict);

        builder.HasOne(e => e.User)
            .WithMany()
            .HasForeignKey(e => e.UserId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
