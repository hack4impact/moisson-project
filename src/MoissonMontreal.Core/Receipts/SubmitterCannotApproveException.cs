namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// The employee who prepared or submitted a receipt tried to approve it.
/// </summary>
/// <param name="receiptId">Identifier of the receipt.</param>
/// <param name="action">Approval that was refused.</param>
public class SubmitterCannotApproveException(Guid receiptId, ReceiptAction action)
    : Exception($"{action} is not allowed on receipt {receiptId}: the employee who prepared or submitted a receipt cannot approve it.")
{
    /// <summary>
    /// Identifier of the receipt.
    /// </summary>
    public Guid ReceiptId { get; } = receiptId;

    /// <summary>
    /// Approval that was refused.
    /// </summary>
    public ReceiptAction Action { get; } = action;
}
