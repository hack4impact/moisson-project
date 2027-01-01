using System;
using System.Collections.Generic;
using System.Linq;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Desktop.Models;

/// <summary>
/// A donation and its receipt, as shown in the lists.
/// </summary>
/// <param name="Receipt">Receipt sent by the API.</param>
public record ReceiptRow(ReceiptSummaryDto Receipt)
{
    /// <summary>Statuses of the receipts that are not issued nor cancelled.</summary>
    public static IReadOnlyList<ReceiptStatus> OpenStatuses { get; } =
        [ReceiptStatus.Draft, ReceiptStatus.PendingSupplyApproval, ReceiptStatus.PendingFinanceApproval, ReceiptStatus.PendingExecutiveApproval, ReceiptStatus.Approved];

    /// <summary>Name of the donor.</summary>
    public string Donor => Receipt.DonorName;

    /// <summary><c>true</c> while one of the two approvals is missing.</summary>
    public bool IsInReview => Receipt.Status is ReceiptStatus.PendingSupplyApproval or ReceiptStatus.PendingFinanceApproval or ReceiptStatus.PendingExecutiveApproval;

    /// <summary><c>true</c> until the receipt is issued or cancelled.</summary>
    public bool IsOpen => OpenStatuses.Contains(Receipt.Status);

    /// <summary><c>true</c> once the receipt is issued.</summary>
    public bool IsIssued => Receipt.Status == ReceiptStatus.Issued;

    /// <summary><c>true</c> when the receipt has a number, even if it was cancelled later.</summary>
    public bool HasNumber => Receipt.ReceiptNumber is not null;

    /// <summary><c>true</c> for the statuses shown on a light green badge.</summary>
    public bool IsPositive => IsInReview || Receipt.Status == ReceiptStatus.Approved;

    /// <summary><c>true</c> for the statuses shown on an orange badge.</summary>
    public bool IsNegative => (Receipt.Status == ReceiptStatus.Draft && Receipt.WasRefused) || Receipt.Status == ReceiptStatus.Cancelled;

    /// <summary>Status as shown on the badge.</summary>
    public string StatusText => Receipt is { Status: ReceiptStatus.Draft, WasRefused: true } ? "À corriger" : ReceiptText.Status(Receipt.Status);

    /// <summary>Value as shown in the lists.</summary>
    public string ValueText => DisplayText.Money(Receipt.TotalAmount);

    /// <summary>Weight as shown in the lists.</summary>
    public string WeightText => DisplayText.Weight(Receipt.WeightKg);

    /// <summary>Day of issue, or day the receipt was prepared.</summary>
    public string DateText => DisplayText.Date(Receipt.Date);

    /// <summary>Day the food was received.</summary>
    public string ReceivedText => Receipt.DonationDate is { } date ? DisplayText.Date(date) : DisplayText.None;

    /// <summary>Employee who prepared the receipt.</summary>
    public string PreparedByText => Receipt.PreparedBy ?? DisplayText.None;

    /// <summary>Receipt number, or a dash before the receipt is issued.</summary>
    public string NumberText => Receipt.ReceiptNumber ?? DisplayText.None;

    /// <summary>Second line in the list of receipts to approve.</summary>
    public string SummaryText => $"{ValueText} - {WeightText} - reçu le {ReceivedText}";
}

/// <summary>
/// A food item of a receipt, valued as weight × price per kilogram × percentage of the quality class.
/// </summary>
/// <param name="Line">Line sent by the API.</param>
public record ReceiptLineRow(ReceiptLineDto Line)
{
    /// <summary>Value before the quality class is applied.</summary>
    public decimal FullAmount => DonationValue.CalculateLine(Line.Quantity, Line.UnitPrice, 100);

    /// <summary><c>true</c> when nothing of the line counts.</summary>
    public bool IsExcluded => Line.QualityPercent == 0;

    /// <summary>Business Central code, or a dash.</summary>
    public string CodeText => Line.Code ?? DisplayText.None;

    /// <summary>Category, or a dash.</summary>
    public string CategoryText => Line.Category ?? DisplayText.None;

    /// <summary>Weight as shown in the table.</summary>
    public string WeightText => DisplayText.Weight(Line.Quantity);

    /// <summary>Price as shown in the table.</summary>
    public string PriceText => $"× {DisplayText.UnitPrice(Line.UnitPrice)}";

    /// <summary>Where the price comes from, shown when the pointer is on it.</summary>
    public string PriceSourceText => Line.PriceEffectiveDate is { } date ? $"Prix en vigueur depuis le {DisplayText.Date(date)}" : "Prix figé au moment du calcul";

    /// <summary>Quality class and its percentage.</summary>
    public string QualityText => $"{Line.QualityClass} × {DisplayText.Percent(Line.QualityPercent)}";

    /// <summary>Value as shown in the table.</summary>
    public string AmountText => $"= {DisplayText.Money(Line.Value)}";

    /// <summary>Value as shown on the receipt.</summary>
    public string ReceiptAmountText => DisplayText.Money(Line.Value);
}

/// <summary>
/// One entry of the history of a receipt.
/// </summary>
/// <param name="Title">What happened, or what is waited for.</param>
/// <param name="Detail">When, by whom, and why.</param>
/// <param name="IsCurrent"><c>true</c> for the step the receipt is waiting at.</param>
public record HistoryStep(string Title, string Detail, bool IsCurrent = false);

/// <summary>
/// A quality class as shown under the price grid.
/// </summary>
/// <param name="Class">Class sent by the API.</param>
public record QualityClassRow(QualityClassDto Class)
{
    /// <summary>Title of the tile, such as "Classe A - Bon".</summary>
    public string Title => ReceiptText.QualityClass(Class.Code) is { } name ? $"Classe {Class.Code} - {name}" : $"Classe {Class.Code}";

    /// <summary>Percentage as shown on the tile.</summary>
    public string PercentText => DisplayText.Percent(Class.Percentage);

    /// <summary><c>true</c> when the food of this class has no value.</summary>
    public bool IsExcluded => Class.Percentage == 0;

    /// <summary><c>true</c> when the percentages can be changed.</summary>
    public bool CanChange => !Class.IsFixed;

    /// <summary>What the class means for the receipt.</summary>
    public string Note => Class.MinPercentage != Class.MaxPercentage
        ? $"Valeur réduite, de {DisplayText.Percent(Class.MinPercentage)} à {DisplayText.Percent(Class.MaxPercentage)} selon l'article"
        : IsExcluded ? "Compost ou poubelle, sans valeur sur le reçu" : "Valeur complète";

    /// <summary>Text shown in the lists of choices.</summary>
    public override string ToString() => $"{Class.Code} ({PercentText})";
}

/// <summary>
/// French texts about the receipts.
/// </summary>
public static class ReceiptText
{
    /// <summary>
    /// Name of a status.
    /// </summary>
    /// <param name="status">Status.</param>
    public static string Status(ReceiptStatus status) => status switch
    {
        ReceiptStatus.Draft => "Brouillon",
        ReceiptStatus.PendingSupplyApproval or ReceiptStatus.PendingFinanceApproval or ReceiptStatus.PendingExecutiveApproval => "En révision",
        ReceiptStatus.Approved => "Approuvé",
        ReceiptStatus.Issued => "Terminé",
        _ => "Annulé",
    };

    /// <summary>
    /// Name of a quality class, or null for a class the app does not know.
    /// </summary>
    /// <param name="code">Letter of the class.</param>
    public static string? QualityClass(string code) => code switch
    {
        "A" => "Bon",
        "B" => "Moyen",
        "C" => "Mauvais",
        _ => null,
    };

    /// <summary>
    /// Lists what happened to a receipt, latest first, starting with what it waits for.
    /// </summary>
    /// <param name="receipt">The receipt.</param>
    public static IReadOnlyList<HistoryStep> History(ReceiptDetailDto receipt)
    {
        var waiting = receipt.Summary.Status switch
        {
            ReceiptStatus.Draft => new HistoryStep("À soumettre pour révision", "Équipe de la philanthropie", true),
            ReceiptStatus.PendingSupplyApproval => new HistoryStep("En attente d'approbation", "Direction de l'approvisionnement", true),
            ReceiptStatus.PendingFinanceApproval => new HistoryStep("En attente d'approbation", "Finances", true),
            ReceiptStatus.PendingExecutiveApproval => new HistoryStep("En attente d'approbation", "Direction générale", true),
            ReceiptStatus.Approved => new HistoryStep("Prêt à être émis", "Équipe de la philanthropie", true),
            _ => null,
        };
        var past = receipt.History.Reverse().Select(ToStep);
        return waiting is null ? [.. past] : [waiting, .. past];
    }

    /// <summary>
    /// Describes one entry of the history.
    /// </summary>
    private static HistoryStep ToStep(ReceiptHistoryEntryDto entry)
    {
        var title = entry.Event switch
        {
            ReceiptEventKind.Created => "Don saisi",
            ReceiptEventKind.LineAdded => $"Article ajouté : {entry.ItemName}",
            ReceiptEventKind.LineChanged => $"Article corrigé : {entry.ItemName}",
            ReceiptEventKind.LineRemoved => $"Article retiré : {entry.ItemName}",
            _ => (entry.FromStatus, entry.ToStatus) switch
            {
                (_, ReceiptStatus.PendingSupplyApproval) => "Soumis pour révision",
                (_, ReceiptStatus.PendingFinanceApproval) => "Approuvé par l'approvisionnement",
                (_, ReceiptStatus.PendingExecutiveApproval) => "Approuvé par les finances",
                (_, ReceiptStatus.Approved) => "Approuvé par la direction générale",
                (_, ReceiptStatus.Issued) => "Reçu émis",
                (_, ReceiptStatus.Draft) => "Modifications demandées",
                _ => "Reçu annulé",
            },
        };
        var values = (entry.OldValues, entry.NewValues) switch
        {
            ({ } before, { } after) => $"\n{Values(before)} → {Values(after)}",
            ({ } before, null) => $"\n{Values(before)}",
            (null, { } after) => $"\n{Values(after)}",
            _ => string.Empty,
        };
        var reason = entry.Reason is null ? string.Empty : $"\n{entry.Reason}";
        return new HistoryStep(title, $"{DisplayText.DateTime(entry.At)} - {entry.By}{values}{reason}");
    }

    /// <summary>
    /// Shows the values written by the API, such as "12.5 KG, B, 50 %", with a decimal comma.
    /// </summary>
    private static string Values(string values) => values.Replace('.', ',');
}
