namespace MoissonMontreal.Core.Receipts;

/// <summary>
/// The reason of a refusal or a cancellation is missing or too long.
/// </summary>
/// <param name="message">What is wrong with the reason.</param>
public class InvalidReceiptReasonException(string message) : Exception(message);
