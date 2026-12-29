namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// Reason sent when a receipt is refused or cancelled.
/// </summary>
/// <param name="Reason">Explanation of the employee. Required, and at most <see
/// cref="Entities.ReceiptStatusChange.ReasonMaxLength"/> characters.</param>
public record ReceiptReasonRequest(string? Reason);
