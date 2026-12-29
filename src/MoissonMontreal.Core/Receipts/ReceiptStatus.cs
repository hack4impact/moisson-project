using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// Step of a receipt, from its preparation to its issue.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReceiptStatus>))]
public enum ReceiptStatus
{
    /// <summary>
    /// In preparation. It is the only status in which the receipt can be corrected.
    /// </summary>
    Draft,
    /// <summary>
    /// Waits for the first approval, by Supply.
    /// </summary>
    PendingSupplyApproval,
    /// <summary>
    /// Waits for the second approval, by Finance.
    /// </summary>
    PendingFinanceApproval,
    /// <summary>
    /// Approved twice, ready to be issued.
    /// </summary>
    Approved,
    /// <summary>
    /// Official, with its number.
    /// </summary>
    Issued,
    /// <summary>
    /// No longer valid. Nothing more can be done.
    /// </summary>
    Cancelled,
}
