namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// The receipt does not exist.
/// </summary>
/// <param name="receiptId">Identifier that was not found.</param>
public class ReceiptNotFoundException(Guid receiptId) : Exception($"Receipt {receiptId} does not exist.")
{
    /// <summary>
    /// Identifier that was not found.
    /// </summary>
    public Guid ReceiptId { get; } = receiptId;
}
