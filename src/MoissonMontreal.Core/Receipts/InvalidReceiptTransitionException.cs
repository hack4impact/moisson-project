namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// The action is not allowed from the current status of the receipt.
/// </summary>
/// <param name="status">Current status of the receipt.</param>
/// <param name="action">Action that was refused.</param>
/// <param name="allowedActions">Actions possible from the current status.</param>
public class InvalidReceiptTransitionException(
    ReceiptStatus status,
    ReceiptAction action,
    IReadOnlyList<ReceiptAction> allowedActions)
    : Exception(BuildMessage(status, action, allowedActions))
{
    /// <summary>
    /// Current status of the receipt.
    /// </summary>
    public ReceiptStatus Status { get; } = status;

    /// <summary>
    /// Action that was refused.
    /// </summary>
    public ReceiptAction Action { get; } = action;

    /// <summary>
    /// Actions possible from the current status.
    /// </summary>
    public IReadOnlyList<ReceiptAction> AllowedActions { get; } = allowedActions;

    private static string BuildMessage(ReceiptStatus status, ReceiptAction action, IReadOnlyList<ReceiptAction> allowedActions) =>
        allowedActions.Count == 0
            ? $"{action} is not allowed on a receipt in status {status}: no action is possible in this status."
            : $"{action} is not allowed on a receipt in status {status}. Allowed actions: {string.Join(", ", allowedActions)}.";
}
