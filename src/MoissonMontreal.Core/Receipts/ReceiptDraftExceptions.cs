namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Thrown when the fields of a donation or of a line are refused. The keys are the names of the fields.
/// </summary>
/// <param name="errors">Messages per field.</param>
public class InvalidDonationException(IDictionary<string, string[]> errors) : Exception("The donation is not valid.")
{
    /// <summary>
    /// Messages per field.
    /// </summary>
    public IDictionary<string, string[]> Errors { get; } = errors;
}

/// <summary>
/// Thrown when a change is asked on a receipt that is no longer a draft.
/// </summary>
/// <param name="receiptId">Identifier of the receipt.</param>
/// <param name="status">Its current status.</param>
public class ReceiptNotEditableException(Guid receiptId, ReceiptStatus status)
    : Exception($"Receipt {receiptId} is {status}: only a draft can be changed.")
{
    /// <summary>
    /// Status of the receipt.
    /// </summary>
    public ReceiptStatus Status { get; } = status;
}

/// <summary>
/// Thrown when an import has no food item left to put on a receipt.
/// </summary>
public class NothingToReceiptException()
    : Exception("This import has no food item left to put on a receipt: nothing was imported, or everything is already on a receipt.");
