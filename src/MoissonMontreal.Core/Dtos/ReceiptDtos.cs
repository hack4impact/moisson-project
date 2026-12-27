using MoissonMontreal.Core.Entities;
using MoissonMontreal.Core.Receipts;

namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A receipt as shown in a list.
/// </summary>
/// <param name="Id">Identifier of the receipt.</param>
/// <param name="DonorId">Identifier of the donor.</param>
/// <param name="DonorName">Name of the donor. Frozen once the receipt is issued.</param>
/// <param name="Status">Where the receipt is in the approval process.</param>
/// <param name="WasRefused">True for a draft that an approver sent back.</param>
/// <param name="ReceiptNumber">Number of the receipt, or null before it is issued.</param>
/// <param name="Date">Day the receipt was issued, or prepared if it is not issued yet, in Montreal time.</param>
/// <param name="DonationDate">Day the food was received. The latest one when there are several. Null without any food item.</param>
/// <param name="TotalAmount">Value of the receipt, in dollars.</param>
/// <param name="WeightKg">Weight of the food items that have a value.</param>
/// <param name="LineCount">Number of food items.</param>
/// <param name="PreparedBy">Name of the employee who prepared the receipt, or null when it was not recorded.</param>
public record ReceiptSummaryDto(
    Guid Id,
    Guid DonorId,
    string DonorName,
    ReceiptStatus Status,
    bool WasRefused,
    string? ReceiptNumber,
    DateOnly Date,
    DateOnly? DonationDate,
    decimal TotalAmount,
    decimal WeightKg,
    int LineCount,
    string? PreparedBy);

/// <summary>
/// A receipt with its food items, its history and what the signed-in employee can do with it.
/// </summary>
/// <param name="Summary">The receipt as shown in a list.</param>
/// <param name="Donor">Name and address of the donor. Frozen once the receipt is issued.</param>
/// <param name="Issuer">The organization, as set on the server today. The PDF of an issued receipt uses the same settings.</param>
/// <param name="Lines">Food items, with everything used to value them.</param>
/// <param name="Documents">Business Central documents the food items come from.</param>
/// <param name="ReplacesReceiptNumber">Number of the cancelled receipt this one replaces, or null.</param>
/// <param name="ReplacedByReceiptId">Identifier of the receipt that replaces this one, or null.</param>
/// <param name="History">Everything that happened to the receipt, oldest first.</param>
/// <param name="AllowedActions">Actions the signed-in employee can do now.</param>
/// <param name="CanEditLines">True when the signed-in employee can correct the food items.</param>
/// <param name="CanViewPdf">True when the signed-in employee can generate the PDF.</param>
public record ReceiptDetailDto(
    ReceiptSummaryDto Summary,
    ReceiptDonor Donor,
    ReceiptIssuerDto Issuer,
    IReadOnlyList<ReceiptLineDto> Lines,
    IReadOnlyList<string> Documents,
    string? ReplacesReceiptNumber,
    Guid? ReplacedByReceiptId,
    IReadOnlyList<ReceiptHistoryEntryDto> History,
    IReadOnlyList<ReceiptAction> AllowedActions,
    bool CanEditLines,
    bool CanViewPdf);

/// <summary>
/// The organization that issues the receipts. A value is empty until it is set on the server.
/// </summary>
/// <param name="LegalName">Legal name.</param>
/// <param name="Address">Full address on one line.</param>
/// <param name="RegistrationNumber">Charity registration number.</param>
/// <param name="PlaceOfIssue">Place where the receipts are issued.</param>
public record ReceiptIssuerDto(string LegalName, string Address, string RegistrationNumber, string PlaceOfIssue);

/// <summary>
/// A food item of a receipt, with everything used to value it.
/// </summary>
/// <param name="FoodItemId">Identifier of the food item.</param>
/// <param name="Code">Business Central code, or null.</param>
/// <param name="Description">Name of the food item.</param>
/// <param name="Category">Category in the price grid, or null when it is not matched.</param>
/// <param name="DonationDate">Day the food was received.</param>
/// <param name="Quantity">Quantity given.</param>
/// <param name="Unit">Unit of the quantity.</param>
/// <param name="UnitPrice">Price of one unit, frozen.</param>
/// <param name="PriceEffectiveDate">Day this price started to apply, or null when it was not recorded.</param>
/// <param name="QualityClass">Code of the quality class.</param>
/// <param name="QualityPercent">Share of the price kept, frozen.</param>
/// <param name="Value">Value of the line, rounded to the cent.</param>
public record ReceiptLineDto(
    Guid FoodItemId,
    string? Code,
    string Description,
    string? Category,
    DateOnly DonationDate,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    DateOnly? PriceEffectiveDate,
    string QualityClass,
    decimal QualityPercent,
    decimal Value);

/// <summary>
/// One entry of the audit log of a receipt: either a change of its content (<paramref name="Event"/>) or a change of its status
/// (<paramref name="ToStatus"/>).
/// </summary>
/// <param name="At">Date and time.</param>
/// <param name="By">Name of the employee.</param>
/// <param name="Event">What was done to the content, or null for a change of status.</param>
/// <param name="ItemName">Food item concerned, or null.</param>
/// <param name="OldValues">Quantity, class and percentage before, or null.</param>
/// <param name="NewValues">Quantity, class and percentage after, or null.</param>
/// <param name="FromStatus">Status before, or null for a change of content.</param>
/// <param name="ToStatus">Status after, or null for a change of content.</param>
/// <param name="Reason">Why the receipt was refused or cancelled, or null.</param>
public record ReceiptHistoryEntryDto(
    DateTimeOffset At,
    string By,
    ReceiptEventKind? Event,
    string? ItemName,
    string? OldValues,
    string? NewValues,
    ReceiptStatus? FromStatus,
    ReceiptStatus? ToStatus,
    string? Reason);

/// <summary>
/// Fields sent to prepare a receipt from an imported Business Central document.
/// </summary>
/// <param name="DonationImportId">Identifier of the import.</param>
public record ReceiptFromImportRequest(Guid? DonationImportId);

/// <summary>
/// Answer when a receipt was prepared.
/// </summary>
/// <param name="ReceiptId">Identifier of the draft.</param>
public record ReceiptPreparedDto(Guid ReceiptId);

/// <summary>
/// A donation typed by hand, for food that is not in Business Central.
/// </summary>
/// <param name="DonorId">Identifier of the donor.</param>
/// <param name="DonationDate">Day the food was received.</param>
/// <param name="Lines">Food items given.</param>
public record ManualDonationRequest(Guid? DonorId, DateOnly? DonationDate, IReadOnlyList<ManualDonationLineRequest>? Lines);

/// <summary>
/// A food item of a donation typed by hand.
/// </summary>
/// <param name="CatalogItemId">Identifier of the item in the price grid.</param>
/// <param name="Quantity">Quantity given, in the unit of the item.</param>
/// <param name="QualityClass">Code of the quality class.</param>
/// <param name="QualityPercent">Share of the price kept, or null for the default of the class.</param>
public record ManualDonationLineRequest(Guid? CatalogItemId, decimal? Quantity, string? QualityClass, decimal? QualityPercent);

/// <summary>
/// Correction of a food item of a draft.
/// </summary>
/// <param name="Quantity">Corrected quantity.</param>
/// <param name="QualityClass">Corrected quality class.</param>
/// <param name="QualityPercent">Corrected share of the price, or null for the default of the class.</param>
public record ReceiptLineRequest(decimal? Quantity, string? QualityClass, decimal? QualityPercent);

/// <summary>
/// Figures of the home page.
/// </summary>
/// <param name="DonationCount">Donations received this month.</param>
/// <param name="TotalValue">Their value, in dollars.</param>
/// <param name="TotalWeightKg">Their weight.</param>
/// <param name="IsPriceGridOutdated">True when no price took effect in the last 6 months.</param>
public record DashboardDto(int DonationCount, decimal TotalValue, decimal TotalWeightKg, bool IsPriceGridOutdated);

/// <summary>
/// Activity of a donor.
/// </summary>
/// <param name="DonationCount">Number of donations received.</param>
/// <param name="IssuedReceiptCount">Number of receipts issued and still valid.</param>
/// <param name="IssuedValue">Total value of these receipts, in dollars.</param>
public record DonorActivityDto(int DonationCount, int IssuedReceiptCount, decimal IssuedValue);
