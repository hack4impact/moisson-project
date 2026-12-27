namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A donation line brought in by an import, with every number used to value it, so the value can be checked by hand:
/// <paramref name="Quantity"/> × <paramref name="UnitPrice"/> × <paramref name="QualityPercent"/> / 100, rounded to the cent.
/// </summary>
/// <param name="Name">Description of the line in Business Central.</param>
/// <param name="CatalogItemName">Catalog item that gave the price.</param>
/// <param name="UnitPrice">Price of one unit frozen when the line was imported, in dollars.</param>
/// <param name="PriceEffectiveDate">Day that price started to apply.</param>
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
public record DonorTotalDto(Guid DonorId, string DonorName, int LineCount, decimal Total);

/// <summary>
/// Totals of the imported donation lines: one per donor, sorted by donor name, and the grand total.
/// Each line is already rounded to the cent, so a total is the sum of the values shown line by line.
/// </summary>
public record DonationTotalsDto(IReadOnlyList<DonorTotalDto> Donors, int LineCount, decimal GrandTotal);
