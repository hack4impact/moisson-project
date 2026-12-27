namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Thrown when the PDF of a receipt cancelled before it was issued is asked for. There is no official document to print.
/// </summary>
/// <param name="receiptId">Identifier of the receipt.</param>
public class ReceiptNeverIssuedException(Guid receiptId)
    : Exception($"Receipt {receiptId} was cancelled before it was issued, so it has no PDF.");
