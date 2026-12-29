namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// A text of the receipt has characters the receipt font cannot print, such as an emoji or a non-Latin script.
/// </summary>
/// <param name="text">Text that cannot be printed, or null when it is not known.</param>
/// <param name="innerException">Error of the PDF library.</param>
public class ReceiptTextNotPrintableException(string? text, Exception innerException)
    : Exception(BuildMessage(text), innerException)
{
    /// <summary>
    /// Text that cannot be printed, or null when it is not known.
    /// </summary>
    public string? Text { get; } = text;

    private static string BuildMessage(string? text) =>
        (text is null ? "A text of the receipt" : $"The text \"{text}\"") +
        " has characters the receipt cannot print, such as an emoji or a non-Latin script. " +
        "Correct the donor profile or the food item name before generating the receipt.";
}
