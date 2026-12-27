namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Only an issued receipt can be cancelled and replaced. A receipt not issued yet is corrected in Draft instead.
/// </summary>
public class ReceiptNotReplaceableException(Guid receiptId, ReceiptStatus status)
    : Exception($"Receipt {receiptId} is {status}: only an issued receipt can be cancelled and replaced.")
{
    public Guid ReceiptId { get; } = receiptId;

    public ReceiptStatus Status { get; } = status;
}
