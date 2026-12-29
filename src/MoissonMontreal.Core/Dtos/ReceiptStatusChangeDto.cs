using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// Answer of the API after an action changed the status of a receipt.
/// </summary>
/// <param name="ReceiptId">Identifier of the receipt.</param>
/// <param name="ReceiptNumber">Number of the receipt, or null until it is issued.</param>
/// <param name="FromStatus">Status before the action.</param>
/// <param name="ToStatus">Status after the action.</param>
/// <param name="ChangedBy">Name of the employee who did the action.</param>
/// <param name="ChangedAt">When the status changed.</param>
/// <param name="Reason">Reason given by the employee, or null.</param>
/// <param name="AllowedActions">Actions possible from the new status.</param>
public record ReceiptStatusChangeDto(
    Guid ReceiptId,
    string? ReceiptNumber,
    ReceiptStatus FromStatus,
    ReceiptStatus ToStatus,
    string ChangedBy,
    DateTimeOffset ChangedAt,
    string? Reason,
    IReadOnlyList<ReceiptAction> AllowedActions);
