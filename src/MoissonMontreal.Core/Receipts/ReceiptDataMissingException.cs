namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// A receipt cannot be issued or printed because a value required on a tax receipt is missing or wrong, such as an incomplete
/// donor address. Each problem has its own message, written so an employee knows what to fix.
/// </summary>
public class ReceiptDataMissingException(Guid receiptId, IReadOnlyList<string> problems)
    : Exception($"Receipt {receiptId} cannot be generated: {string.Join(" ", problems)}")
{
    public Guid ReceiptId { get; } = receiptId;

    public IReadOnlyList<string> Problems { get; } = problems;
}
