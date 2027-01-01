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
    /// Waits for the first approval, by the supply director.
    /// </summary>
    PendingSupplyApproval,
    /// <summary>
    /// Waits for the second approval, by Finance.
    /// </summary>
    PendingFinanceApproval,
    /// <summary>
    /// Waits for the third and last approval, by the executive director.
    /// </summary>
    PendingExecutiveApproval,
    /// <summary>
    /// Approved three times, ready to be issued.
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
