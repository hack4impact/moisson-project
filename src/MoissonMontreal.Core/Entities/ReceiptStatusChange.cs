using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Core.Entities;

/// <summary>
/// One change of the status of a receipt. With <see cref="ReceiptEvent"/>, it forms the audit log of the receipt.
/// </summary>
public class ReceiptStatusChange
{
    /// <summary>
    /// Longest reason.
    /// </summary>
    public const int ReasonMaxLength = 1000;

    /// <summary>
    /// Identifier of the change.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identifier of the receipt.
    /// </summary>
    public Guid ReceiptId { get; set; }

    /// <summary>
    /// The receipt.
    /// </summary>
    public Receipt Receipt { get; set; } = null!;

    /// <summary>
    /// Status before the change.
    /// </summary>
    public ReceiptStatus FromStatus { get; set; }

    /// <summary>
    /// Status after the change.
    /// </summary>
    public ReceiptStatus ToStatus { get; set; }

    /// <summary>
    /// Identifier of the employee who made the change.
    /// </summary>
    public int ChangedByUserId { get; set; }

    /// <summary>
    /// The employee who made the change.
    /// </summary>
    public User ChangedBy { get; set; } = null!;

    /// <summary>
    /// When the status changed.
    /// </summary>
    public DateTimeOffset ChangedAt { get; set; }

    /// <summary>
    /// Why the receipt was refused or cancelled. Empty for the other changes.
    /// </summary>
    public string? Reason { get; set; }
}
