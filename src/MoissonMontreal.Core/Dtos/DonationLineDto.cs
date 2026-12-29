namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A donation line brought in by an import, with every number used to value it, so the value can be checked by hand:
/// <paramref name="Quantity"/> × <paramref name="UnitPrice"/> × <paramref name="QualityPercent"/> / 100, rounded to the cent.
/// </summary>
/// <param name="Id">Identifier of the line.</param>
/// <param name="DonationImportId">Identifier of the import that brought the line.</param>
/// <param name="DocumentNumber">Number of the purchase order in Business Central.</param>
/// <param name="DonationDate">Day of the donation.</param>
/// <param name="DonorId">Identifier of the donor.</param>
/// <param name="DonorName">Name of the donor.</param>
/// <param name="BusinessCentralCode">Business Central code of the item.</param>
/// <param name="Name">Description of the line in Business Central.</param>
/// <param name="CatalogItemName">Catalog item that gave the price.</param>
/// <param name="Quantity">Quantity received.</param>
/// <param name="Unit">Unit of the quantity.</param>
/// <param name="UnitPrice">Price of one unit frozen when the line was imported, in dollars.</param>
/// <param name="PriceEffectiveDate">Day that price started to apply.</param>
/// <param name="QualityClass">Code of the quality class.</param>
/// <param name="QualityPercent">Percentage of the price kept for the quality class, frozen when the line was imported.</param>
/// <param name="Value">Value of the line in dollars, rounded to the cent.</param>
public record DonationLineDto(
    Guid Id,
    Guid DonationImportId,
    string DocumentNumber,
    DateOnly DonationDate,
    Guid DonorId,
    string DonorName,
    string? BusinessCentralCode,
    string Name,
    string? CatalogItemName,
    decimal Quantity,
    string Unit,
    decimal UnitPrice,
    DateOnly PriceEffectiveDate,
    string QualityClass,
    decimal QualityPercent,
    decimal Value);

/// <summary>
/// Total value of the imported donation lines of one donor.
/// </summary>
/// <param name="DonorId">Identifier of the donor.</param>
/// <param name="DonorName">Name of the donor.</param>
/// <param name="LineCount">Number of lines.</param>
/// <param name="Total">Total value of the lines, in dollars.</param>
public record DonorTotalDto(Guid DonorId, string DonorName, int LineCount, decimal Total);

/// <summary>
/// Totals of the imported donation lines: one per donor, sorted by donor name, and the grand total.
/// Each line is already rounded to the cent, so a total is the sum of the values shown line by line.
/// </summary>
/// <param name="Donors">Total of each donor.</param>
/// <param name="LineCount">Number of lines of all the donors.</param>
/// <param name="GrandTotal">Total value of all the lines, in dollars.</param>
public record DonationTotalsDto(IReadOnlyList<DonorTotalDto> Donors, int LineCount, decimal GrandTotal);
