namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// Result of the cancellation and replacement of an issued receipt.
/// </summary>
/// <param name="CancelledReceiptId">Identifier of the issued receipt, now cancelled.</param>
/// <param name="CancelledReceiptNumber">Number of the cancelled receipt, kept and never given again.</param>
/// <param name="ReplacementReceiptId">Identifier of the new receipt, in Draft, which goes through approval before it is issued.</param>
public record ReceiptReplacementDto(Guid CancelledReceiptId, string? CancelledReceiptNumber, Guid ReplacementReceiptId);
