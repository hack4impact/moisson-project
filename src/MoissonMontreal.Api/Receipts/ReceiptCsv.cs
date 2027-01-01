using System.Globalization;
using System.Text;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Api.Receipts;

/// <summary>
/// Writes receipts as a CSV file that Excel opens directly in Canadian French: semicolons, decimal commas and a UTF-8 mark.
/// </summary>
public static class ReceiptCsv
{
    /// <summary>
    /// Headers of the file, in order.
    /// </summary>
    public static IReadOnlyList<string> Headers { get; } =
    [
        "Numéro de reçu", "Statut", "Date d'émission", "Date du don", "Donateur", "Bon de commande", "Code article", "Article", "Catégorie",
        "Quantité", "Unité", "Prix unitaire ($)", "Classe de qualité", "Pourcentage", "Valeur ($)", "Remplace le reçu",
    ];

    /// <summary>
    /// Writes one row per food item.
    /// </summary>
    /// <param name="rows">Lines of the receipts.</param>
    /// <returns>Content of the file.</returns>
    public static byte[] Write(IEnumerable<ReceiptExportRow> rows)
    {
        var csv = new StringBuilder();
        csv.Append(string.Join(';', Headers.Select(Text))).Append("\r\n");
        foreach (var row in rows)
        {
            csv.Append(string.Join(
                ';',
                Text(row.ReceiptNumber),
                Text(StatusName(row.Status)),
                Date(row.IssueDate),
                Date(row.DonationDate),
                Text(row.DonorName),
                Text(row.Document),
                Text(row.Code),
                Text(row.Description),
                Text(row.Category),
                Number(row.Quantity),
                Text(row.Unit),
                Number(row.UnitPrice),
                Text(row.QualityClass),
                Number(row.QualityPercent),
                Number(row.Value),
                Text(row.ReplacesReceiptNumber))).Append("\r\n");
        }

        return [.. Encoding.UTF8.GetPreamble(), .. Encoding.UTF8.GetBytes(csv.ToString())];
    }

    /// <summary>
    /// Name of a status, as shown in the app.
    /// </summary>
    private static string StatusName(ReceiptStatus status) => status switch
    {
        ReceiptStatus.Draft => "Brouillon",
        ReceiptStatus.PendingSupplyApproval => "En attente de la direction de l'approvisionnement",
        ReceiptStatus.PendingFinanceApproval => "En attente des finances",
        ReceiptStatus.PendingExecutiveApproval => "En attente de la direction générale",
        ReceiptStatus.Approved => "Approuvé",
        ReceiptStatus.Issued => "Émis",
        _ => "Annulé",
    };

    /// <summary>
    /// Writes a date Excel recognizes.
    /// </summary>
    private static string Date(DateOnly? date) => date?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? string.Empty;

    /// <summary>
    /// Writes a number with a decimal comma and no thousands separator.
    /// </summary>
    private static string Number(decimal value) => value.ToString("0.00##", CultureInfo.InvariantCulture).Replace('.', ',');

    /// <summary>
    /// Writes a text between quotes. A text that Excel would run as a formula gets an apostrophe first.
    /// </summary>
    private static string Text(string? value)
    {
        var text = value ?? string.Empty;
        if (text.Length > 0 && (text[0] is '=' or '+' or '-' or '@' or '\t' or '\r' or '\n'))
        {
            text = "'" + text;
        }

        return $"\"{text.Replace("\"", "\"\"")}\"";
    }
}
