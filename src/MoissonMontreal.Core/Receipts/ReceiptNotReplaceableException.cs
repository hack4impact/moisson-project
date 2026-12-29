namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Only an issued receipt can be cancelled and replaced. A receipt not issued yet is corrected in Draft instead.
/// </summary>
/// <param name="receiptId">Identifier of the receipt.</param>
/// <param name="status">Current status of the receipt.</param>
public class ReceiptNotReplaceableException(Guid receiptId, ReceiptStatus status)
    : Exception($"Receipt {receiptId} is {status}: only an issued receipt can be cancelled and replaced.")
{
    /// <summary>
    /// Identifier of the receipt.
    /// </summary>
    public Guid ReceiptId { get; } = receiptId;

    /// <summary>
    /// Current status of the receipt.
    /// </summary>
    public ReceiptStatus Status { get; } = status;
}
