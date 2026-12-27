using System;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Made-up donations for the IDE previewer and the demonstration mode, with the names used in the mockups.
/// </summary>
public class SampleDonationData : IDonationData
{
    /// <summary>
    /// Employee who entered every sample donation.
    /// </summary>
    private const string Employee = "Marie L.";

    /// <inheritdoc/>
    public bool IsSample => true;

    /// <inheritdoc/>
    public Task<DonationOverview?> GetOverviewAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<DonationOverview?>(Create(DateOnly.FromDateTime(DateTime.Today)));

    /// <summary>
    /// Builds the sample donations, dated from a day so the "last 30 days" filter always has results.
    /// </summary>
    /// <param name="today">Day the dates are counted from.</param>
    /// <returns>The sample data.</returns>
    public static DonationOverview Create(DateOnly today)
    {
        DonationRecord[] donations =
        [
            Donation("Compagnie ABC", today, 2, ReceiptStatus.PendingSupplyApproval, null, 4521,
                new("10234", "Soupe aux tomates 12×540 ml", "Soupes en conserve", 10, 95, 2.10m),
                new("20871", "Spaghetti 20×450 g", "Pâtes sèches", 5, 45, 2.40m),
                new("30412", "Pommes McIntosh, caisse de 15 kg", "Fruits frais", 8, 120, 1.85m, "B", 60),
                new("40556", "Laitue romaine, 24 unités", "Légumes frais", 4, 30, 1.60m, "C", 0)),
            Donation("Épicerie Métro", today, 3, ReceiptStatus.PendingFinanceApproval, null, 4518,
                new("20871", "Spaghetti 20×450 g", "Pâtes sèches", 34, 310, 2.40m),
                new("40118", "Carottes, sac de 10 kg", "Légumes frais", 30, 300, 1.60m, "A", 100)),
            Donation("Ferme Leblanc", today, 8, ReceiptStatus.Draft, null, 4502,
                new("30412", "Pommes McIntosh, caisse de 15 kg", "Fruits frais", 7, 100, 1.85m, "A", 100),
                new("40118", "Carottes, sac de 10 kg", "Légumes frais", 8, 80, 1.60m, "A", 100)),
            Donation("Costco Laval", today, 14, ReceiptStatus.Issued, "DEN_000002", 4487,
                new("10234", "Soupe aux tomates 12×540 ml", "Soupes en conserve", 105, 1000, 2.10m),
                new("40118", "Carottes, sac de 10 kg", "Légumes frais", 45, 450, 1.60m, "A", 100)),
            Donation("Boulangerie Roy", today, 21, ReceiptStatus.Issued, "DEN_000001", 4460,
                new DonationItem("50020", "Céréales de blé, boîte de 1 kg", "Céréales", 90, 90, 3.05m)),
        ];
        QualityClassInfo[] classes =
        [
            new("A", "Très bon", 100, "Valeur complète"),
            new("B", "Bon", 60, "Valeur réduite"),
            new("C", "Plus bon", 0, "Compost ou poubelle, exclu du reçu"),
        ];
        return new DonationOverview(donations, classes, true);
    }

    /// <summary>
    /// Builds one sample donation, with the steps that match its status.
    /// </summary>
    /// <param name="donor">Name of the donor.</param>
    /// <param name="today">Day the dates are counted from.</param>
    /// <param name="daysAgo">Days since the submission.</param>
    /// <param name="status">Status of the receipt.</param>
    /// <param name="number">Receipt number, or null before it is issued.</param>
    /// <param name="order">Number used for the purchase order.</param>
    /// <param name="items">Lines of the donation.</param>
    /// <returns>The donation.</returns>
    private static DonationRecord Donation(
        string donor, DateOnly today, int daysAgo, ReceiptStatus status, string? number, int order, params DonationItem[] items)
    {
        var submitted = today.AddDays(-daysAgo);
        var entered = submitted.AddDays(-2);
        DonationStep submission = new("Soumis pour révision", $"{DisplayText.Date(submitted)} - {Employee}");
        DonationStep entry = new("Don saisi", $"{DisplayText.Date(entered)} - {Employee}");
        DonationStep[] steps = status switch
        {
            ReceiptStatus.PendingSupplyApproval =>
                [new("En attente d'approbation", "Direction de l'approvisionnement", true), submission, entry],
            ReceiptStatus.PendingFinanceApproval =>
                [new("En attente d'approbation", "Finances", true), new("Approuvé par l'approvisionnement", DisplayText.Date(submitted.AddDays(1))), submission, entry],
            ReceiptStatus.Draft =>
                [new("Modifications demandées", "Le poids des pommes est à vérifier.", true), submission, entry],
            _ =>
                [new("Reçu émis", DisplayText.Date(submitted.AddDays(3)), true), new("Approuvé par les finances", DisplayText.Date(submitted.AddDays(2))), new("Approuvé par l'approvisionnement", DisplayText.Date(submitted.AddDays(1))), submission, entry],
        };
        return new DonationRecord(
            donor, entered.AddDays(-1), submitted, Employee, status, number, $"PO-{order}", $"ORD-{order - 4423:0000}",
            "Mai 2026", items, steps, status == ReceiptStatus.Draft);
    }
}
