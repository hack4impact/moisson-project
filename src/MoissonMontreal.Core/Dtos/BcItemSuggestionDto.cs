using MoissonMontreal.Core.Catalog;

namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A catalog item proposed for a Business Central item. It is only a proposal: nothing is saved until a person confirms it.
/// </summary>
/// <param name="CatalogItemId">Identifier of the catalog item.</param>
/// <param name="Name">Name of the catalog item.</param>
/// <param name="BusinessCentralCode">Business Central code of the catalog item.</param>
/// <param name="Unit">Unit its price is for.</param>
/// <param name="Category">Category of the catalog item.</param>
/// <param name="QualityClass">Quality class of the catalog item, or null when nobody picked one.</param>
/// <param name="Level">How the catalog item was found.</param>
/// <param name="Score">From 0 to 100. 100 for the same code or the same name. A similar name scores 99 at most,
/// even when only the word order differs, so it never looks as sure as the same name.</param>
/// <param name="UnitDiffers">True when the catalog item is priced in another unit than the Business Central line.</param>
/// <param name="SizeDiffers">True when the two names hold different numbers, such as Lait 1 L and Lait 4 L.</param>
public record BcItemSuggestionDto(
    Guid CatalogItemId,
    string Name,
    string BusinessCentralCode,
    string Unit,
    string Category,
    string? QualityClass,
    BcItemSuggestionLevel Level,
    int Score,
    bool UnitDiffers,
    bool SizeDiffers);
