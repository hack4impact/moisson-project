namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// A receipt cannot be issued or printed because a value required on a tax receipt is missing or wrong, such as an incomplete
/// donor address. Each problem has its own message, written so an employee knows what to fix.
/// </summary>
/// <param name="receiptId">Identifier of the receipt.</param>
/// <param name="problems">What must be fixed, one message for each problem.</param>
public class ReceiptDataMissingException(Guid receiptId, IReadOnlyList<string> problems)
    : Exception($"Receipt {receiptId} cannot be generated: {string.Join(" ", problems)}")
{
    /// <summary>
    /// Identifier of the receipt.
    /// </summary>
    public Guid ReceiptId { get; } = receiptId;

    /// <summary>
    /// What must be fixed, one message for each problem.
    /// </summary>
    public IReadOnlyList<string> Problems { get; } = problems;
}
