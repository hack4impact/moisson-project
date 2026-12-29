namespace MoissonMontreal.Core.Entities;

/// <summary>
/// Last receipt number given in a series, so that numbers follow each other without a gap or a repeat.
/// </summary>
public class ReceiptNumberCounter
{
    /// <summary>
    /// Series of the receipts, such as <see cref="Receipts.ReceiptNumber.Series"/>.
    /// </summary>
    public string Series { get; set; } = string.Empty;

    /// <summary>
    /// Last number given, or 0 before the first receipt.
    /// </summary>
    public int LastNumber { get; set; }
}
