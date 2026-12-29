using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Result of an action on a receipt.
/// </summary>
/// <param name="Change">Status change that was saved.</param>
/// <param name="ReceiptNumber">Number of the receipt, or null until it is issued.</param>
/// <param name="AllowedActions">Actions possible from the new status.</param>
public sealed record AppliedReceiptAction(
    ReceiptStatusChange Change,
    string? ReceiptNumber,
    IReadOnlyList<ReceiptAction> AllowedActions);
