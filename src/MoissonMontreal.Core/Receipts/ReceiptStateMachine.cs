using MoissonMontreal.Core.Authorization;

namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// The only status changes a receipt can go through. Any change not listed in <see cref="Transitions"/> is refused.
/// The diagram in docs/database/receipt-statuses.md must match this list.
/// </summary>
public static class ReceiptStateMachine
{
    private static readonly ReceiptStatus[] CancellableStatuses =
    [
        ReceiptStatus.Draft,
        ReceiptStatus.PendingSupplyApproval,
        ReceiptStatus.PendingFinanceApproval,
        ReceiptStatus.PendingExecutiveApproval,
        ReceiptStatus.Approved,
        ReceiptStatus.Issued,
    ];

    /// <summary>
    /// Every status change that is allowed.
    /// </summary>
    public static IReadOnlyList<ReceiptTransition> Transitions { get; } =
    [
        new(ReceiptStatus.Draft, ReceiptAction.Submit, ReceiptStatus.PendingSupplyApproval, Permissions.ManageReceipts),
        new(ReceiptStatus.PendingSupplyApproval, ReceiptAction.ApproveLevel1, ReceiptStatus.PendingFinanceApproval, Permissions.ApproveReceiptsLevel1, ForbiddenToSubmitter: true),
        new(ReceiptStatus.PendingSupplyApproval, ReceiptAction.RefuseLevel1, ReceiptStatus.Draft, Permissions.ApproveReceiptsLevel1, RequiresReason: true),
        new(ReceiptStatus.PendingFinanceApproval, ReceiptAction.ApproveLevel2, ReceiptStatus.PendingExecutiveApproval, Permissions.ApproveReceiptsLevel2, ForbiddenToSubmitter: true),
        new(ReceiptStatus.PendingFinanceApproval, ReceiptAction.RefuseLevel2, ReceiptStatus.Draft, Permissions.ApproveReceiptsLevel2, RequiresReason: true),
        new(ReceiptStatus.PendingExecutiveApproval, ReceiptAction.ApproveLevel3, ReceiptStatus.Approved, Permissions.ApproveReceiptsLevel3, ForbiddenToSubmitter: true),
        new(ReceiptStatus.PendingExecutiveApproval, ReceiptAction.RefuseLevel3, ReceiptStatus.Draft, Permissions.ApproveReceiptsLevel3, RequiresReason: true),
        new(ReceiptStatus.Approved, ReceiptAction.Issue, ReceiptStatus.Issued, Permissions.ManageReceipts),
        .. CancellableStatuses.Select(status =>
            new ReceiptTransition(status, ReceiptAction.Cancel, ReceiptStatus.Cancelled, Permissions.ManageReceipts, RequiresReason: true)),
    ];

    /// <summary>
    /// Returns the actions possible from a status.
    /// </summary>
    public static IReadOnlyList<ReceiptAction> AllowedActions(ReceiptStatus status) =>
        [.. Transitions.Where(t => t.From == status).Select(t => t.Action)];

    /// <summary>
    /// Returns the actions possible on a receipt, given whether it replaces a cancelled receipt. A replacement cannot be
    /// cancelled before it is issued: the receipt it replaces is already cancelled and cannot be replaced again, so the donor
    /// would be left with no valid receipt. Once issued, it can be cancelled or replaced like any other receipt.
    /// </summary>
    public static IReadOnlyList<ReceiptAction> AllowedActions(ReceiptStatus status, bool replacesAnotherReceipt) =>
        replacesAnotherReceipt && status != ReceiptStatus.Issued
            ? [.. AllowedActions(status).Where(a => a != ReceiptAction.Cancel)]
            : AllowedActions(status);

    /// <summary>
    /// Returns the transition for an action on a receipt in a given status.
    /// </summary>
    /// <exception cref="InvalidReceiptTransitionException">The action is not allowed from that status.</exception>
    public static ReceiptTransition GetTransition(ReceiptStatus status, ReceiptAction action) =>
        Transitions.SingleOrDefault(t => t.From == status && t.Action == action)
        ?? throw new InvalidReceiptTransitionException(status, action, AllowedActions(status));

    /// <summary>
    /// Returns the transition for an action on a receipt, given whether it replaces a cancelled receipt.
    /// </summary>
    /// <exception cref="InvalidReceiptTransitionException">The action is not allowed on that receipt.</exception>
    public static ReceiptTransition GetTransition(ReceiptStatus status, ReceiptAction action, bool replacesAnotherReceipt)
    {
        var allowed = AllowedActions(status, replacesAnotherReceipt);
        return allowed.Contains(action)
            ? GetTransition(status, action)
            : throw new InvalidReceiptTransitionException(status, action, allowed);
    }
}
