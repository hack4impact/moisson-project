using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// What an employee can do to change the status of a receipt. <see cref="ReceiptStateMachine"/> lists when each one is allowed.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<ReceiptAction>))]
public enum ReceiptAction
{
    /// <summary>
    /// Sends a draft for approval.
    /// </summary>
    Submit,
    /// <summary>
    /// First approval, by the supply director.
    /// </summary>
    ApproveLevel1,
    /// <summary>
    /// Refusal at the first approval. The receipt returns to draft.
    /// </summary>
    RefuseLevel1,
    /// <summary>
    /// Second approval, by Finance.
    /// </summary>
    ApproveLevel2,
    /// <summary>
    /// Refusal at the second approval. The receipt returns to draft.
    /// </summary>
    RefuseLevel2,
    /// <summary>
    /// Third and last approval, by the executive director.
    /// </summary>
    ApproveLevel3,
    /// <summary>
    /// Refusal at the third approval. The receipt returns to draft.
    /// </summary>
    RefuseLevel3,
    /// <summary>
    /// Gives the receipt its number and makes it official.
    /// </summary>
    Issue,
    /// <summary>
    /// Cancels the receipt.
    /// </summary>
    Cancel,
}
