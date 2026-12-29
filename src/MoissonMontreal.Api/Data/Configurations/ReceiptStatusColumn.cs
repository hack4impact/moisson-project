using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Data.Configurations;

/// <summary>
/// Database rules for a column that holds a <see cref="ReceiptStatus"/>.
/// </summary>
public static class ReceiptStatusColumn
{
    /// <summary>
    /// Longest text the column accepts.
    /// </summary>
    public const int MaxLength = 30;

    /// <summary>
    /// Writes the SQL condition that only accepts the receipt statuses.
    /// </summary>
    /// <param name="column">Name of the column.</param>
    public static string IsValid(string column) =>
        $"{column} IN ({string.Join(", ", Enum.GetNames<ReceiptStatus>().Select(name => $"'{name}'"))})";
}
