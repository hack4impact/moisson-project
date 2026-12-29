using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// An import of a Business Central file, as shown in the history.
/// </summary>
/// <param name="Id">Identifier of the import.</param>
/// <param name="FileName">Name of the imported file.</param>
/// <param name="DocumentNumber">Number of the purchase order in Business Central.</param>
/// <param name="DonorCode">Business Central code of the donor.</param>
/// <param name="DonorName">Name of the donor, or null when no donor has this code.</param>
/// <param name="DonationDate">Day of the donation, which decides the prices.</param>
/// <param name="Status">Result of the import.</param>
/// <param name="RowsRead">Number of rows in the file that are not empty.</param>
/// <param name="RowsImported">Number of rows that became donations.</param>
/// <param name="RowsRejected">Number of rows with an error.</param>
/// <param name="RowsAlreadyImported">Number of rows skipped because an earlier import has them.</param>
/// <param name="TotalValue">Total value of the imported rows, in dollars.</param>
/// <param name="ImportedBy">Name of the employee who imported the file.</param>
/// <param name="ImportedAt">When the file was imported.</param>
public record DonationImportDto(
    Guid Id,
    string FileName,
    string DocumentNumber,
    string DonorCode,
    string? DonorName,
    DateOnly DonationDate,
    DonationImportStatus Status,
    int RowsRead,
    int RowsImported,
    int RowsRejected,
    int RowsAlreadyImported,
    decimal TotalValue,
    string ImportedBy,
    DateTimeOffset ImportedAt);

/// <summary>
/// An import with what an employee must fix before importing the file again.
/// </summary>
/// <param name="Import">The import.</param>
/// <param name="UnmappedItems">Business Central codes that are not matched to a catalog item yet.</param>
/// <param name="UnknownDonors">Business Central codes that no donor has.</param>
public record DonationImportReport(
    DonationImportDto Import,
    IReadOnlyList<string> UnmappedItems,
    IReadOnlyList<string> UnknownDonors);

/// <summary>
/// A line brought in by an import, with the price used to value it.
/// </summary>
/// <param name="SourceKey">Identifies the line in Business Central, so that it is imported only once.</param>
/// <param name="BusinessCentralCode">Business Central code of the item.</param>
/// <param name="Name">Description of the line in Business Central.</param>
/// <param name="Quantity">Quantity received.</param>
/// <param name="Unit">Unit of the quantity.</param>
/// <param name="QualityClass">Code of the quality class.</param>
/// <param name="QualityPercent">Percentage of the price kept for the quality class, frozen when the line was imported.</param>
/// <param name="UnitPrice">Price of one unit frozen when the line was imported, in dollars.</param>
/// <param name="PriceEffectiveDate">Day that price started to apply.</param>
/// <param name="Value">Value of the line in dollars, rounded to the cent.</param>
public record DonationImportLineDto(
    string SourceKey,
    string? BusinessCentralCode,
    string Name,
    decimal Quantity,
    string Unit,
    string QualityClass,
    decimal? QualityPercent,
    decimal? UnitPrice,
    DateOnly? PriceEffectiveDate,
    decimal? Value);
