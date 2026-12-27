using System;
using System.Collections.Generic;
using System.Linq;
using MoissonMontreal.Core.Pricing;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Desktop.Models;

/// <summary>
/// One line of a donation, valued as weight × price per kilogram × percentage of the quality class.
/// </summary>
/// <param name="Code">Code of the article in Business Central.</param>
/// <param name="Description">Name of the article.</param>
/// <param name="Category">Category of the article.</param>
/// <param name="Quantity">Number of units received.</param>
/// <param name="WeightKg">Weight received, in kilograms.</param>
/// <param name="PricePerKg">Price per kilogram in effect on the day the donation was received.</param>
/// <param name="QualityClass">Letter of the quality class, or null when the article has none.</param>
/// <param name="QualityPercent">Share of the price kept, from 0 to 100.</param>
public record DonationItem(
    string Code,
    string Description,
    string Category,
    int Quantity,
    decimal WeightKg,
    decimal PricePerKg,
    string? QualityClass = null,
    decimal QualityPercent = 100)
{
    /// <summary>
    /// Value before the quality class is applied.
    /// </summary>
    public decimal FullAmount => DonationValue.CalculateLine(WeightKg, PricePerKg, 100);

    /// <summary>
    /// Value kept on the receipt.
    /// </summary>
    public decimal Amount => DonationValue.CalculateLine(WeightKg, PricePerKg, QualityPercent);

    /// <summary>
    /// <c>true</c> when nothing of the line counts, so it is left out of the receipt.
    /// </summary>
    public bool IsExcluded => QualityPercent == 0;

    /// <summary>Weight as shown in the table.</summary>
    public string WeightText => DisplayText.Weight(WeightKg);

    /// <summary>Price as shown in the table.</summary>
    public string PriceText => $"× {DisplayText.Money(PricePerKg)}";

    /// <summary>Quality class and its percentage, or "s.o." when the article has none.</summary>
    public string QualityText => QualityClass is null ? "s.o." : $"{QualityClass} × {DisplayText.Percent(QualityPercent)}";

    /// <summary>Value as shown in the table.</summary>
    public string AmountText => $"= {DisplayText.Money(Amount)}";

    /// <summary>Description on the receipt, with the quality class when there is one.</summary>
    public string ReceiptText => QualityClass is null ? Category : $"{Category} (classe de qualité {QualityClass})";

    /// <summary>Value as shown on the receipt.</summary>
    public string ReceiptAmountText => DisplayText.Money(Amount);
}

/// <summary>
/// One step of the life of a donation, such as its submission.
/// </summary>
/// <param name="Title">What happened, or what is waited for.</param>
/// <param name="Detail">When and by whom.</param>
/// <param name="IsCurrent"><c>true</c> for the step the donation is waiting at.</param>
public record DonationStep(string Title, string Detail, bool IsCurrent = false);

/// <summary>
/// A donation with its receipt, as shown on the home page, in the history and in the review of a request.
/// </summary>
/// <param name="Donor">Name of the donor.</param>
/// <param name="ReceivedOn">Day the food was received.</param>
/// <param name="SubmittedOn">Day of the last submission.</param>
/// <param name="EnteredBy">Employee who entered the donation.</param>
/// <param name="Status">Status of the receipt.</param>
/// <param name="ReceiptNumber">Number of the receipt, given only when it is issued, or null.</param>
/// <param name="PurchaseOrder">Purchase order number.</param>
/// <param name="OrderNumber">Order number.</param>
/// <param name="PriceList">Price list used for the calculation.</param>
/// <param name="Items">Lines of the donation.</param>
/// <param name="Steps">What happened to the donation, latest first.</param>
/// <param name="WasRefused"><c>true</c> when an approver sent the draft back.</param>
public record DonationRecord(
    string Donor,
    DateOnly ReceivedOn,
    DateOnly SubmittedOn,
    string EnteredBy,
    ReceiptStatus Status,
    string? ReceiptNumber,
    string PurchaseOrder,
    string OrderNumber,
    string PriceList,
    IReadOnlyList<DonationItem> Items,
    IReadOnlyList<DonationStep> Steps,
    bool WasRefused = false)
{
    /// <summary>
    /// Value of the donation, in Canadian dollars.
    /// </summary>
    public decimal Value => Items.Sum(item => item.Amount);

    /// <summary>
    /// Weight that counts, in kilograms: the excluded lines are left out.
    /// </summary>
    public decimal WeightKg => Items.Where(item => !item.IsExcluded).Sum(item => item.WeightKg);

    /// <summary>
    /// <c>true</c> while one of the two approvals is missing.
    /// </summary>
    public bool IsInReview => Status is ReceiptStatus.PendingSupplyApproval or ReceiptStatus.PendingFinanceApproval;

    /// <summary>
    /// <c>true</c> until the receipt is issued or cancelled.
    /// </summary>
    public bool IsOpen => Status is not (ReceiptStatus.Issued or ReceiptStatus.Cancelled);

    /// <summary>
    /// <c>true</c> once the receipt is issued.
    /// </summary>
    public bool IsIssued => Status == ReceiptStatus.Issued;

    /// <summary>
    /// <c>true</c> for the statuses shown on a light green badge.
    /// </summary>
    public bool IsPositive => IsInReview || Status == ReceiptStatus.Approved;

    /// <summary>
    /// <c>true</c> for the statuses shown on an orange badge.
    /// </summary>
    public bool IsNegative => (Status == ReceiptStatus.Draft && WasRefused) || Status == ReceiptStatus.Cancelled;

    /// <summary>Status as shown on the badge.</summary>
    public string StatusText => Status switch
    {
        ReceiptStatus.Draft => WasRefused ? "À corriger" : "Brouillon",
        ReceiptStatus.PendingSupplyApproval or ReceiptStatus.PendingFinanceApproval => "En révision",
        ReceiptStatus.Approved => "Approuvé",
        ReceiptStatus.Issued => "Terminé",
        _ => "Annulé",
    };

    /// <summary>Value as shown in the lists.</summary>
    public string ValueText => DisplayText.Money(Value);

    /// <summary>Weight as shown in the lists.</summary>
    public string WeightText => DisplayText.Weight(WeightKg);

    /// <summary>Day of the submission as shown in the lists.</summary>
    public string SubmittedText => DisplayText.Date(SubmittedOn);

    /// <summary>Day of the reception as shown in the details.</summary>
    public string ReceivedText => DisplayText.Date(ReceivedOn);

    /// <summary>Receipt number, or a dash before the receipt is issued.</summary>
    public string NumberText => ReceiptNumber ?? DisplayText.None;

    /// <summary>Second line in the list of requests to approve.</summary>
    public string SummaryText => $"{ValueText} - {WeightText} - soumis le {SubmittedText}";
}

/// <summary>
/// Share of the price kept for a quality class.
/// </summary>
/// <param name="Code">Letter of the class.</param>
/// <param name="Name">Name of the class.</param>
/// <param name="Percent">Share of the price kept, from 0 to 100.</param>
/// <param name="Note">What the class means for the receipt.</param>
public record QualityClassInfo(string Code, string Name, decimal Percent, string Note)
{
    /// <summary>Title of the tile, such as "Classe A - Très bon".</summary>
    public string Title => $"Classe {Code} - {Name}";

    /// <summary>Percentage as shown on the tile.</summary>
    public string PercentText => DisplayText.Percent(Percent);

    /// <summary><c>true</c> when the food of this class is left out of the receipt.</summary>
    public bool IsExcluded => Percent == 0;
}

/// <summary>
/// Everything the donation screens show.
/// </summary>
/// <param name="Donations">Every donation, latest first.</param>
/// <param name="QualityClasses">Quality classes with their percentages.</param>
/// <param name="IsPriceListOutdated"><c>true</c> when the price list is more than six months old.</param>
public record DonationOverview(
    IReadOnlyList<DonationRecord> Donations,
    IReadOnlyList<QualityClassInfo> QualityClasses,
    bool IsPriceListOutdated);
