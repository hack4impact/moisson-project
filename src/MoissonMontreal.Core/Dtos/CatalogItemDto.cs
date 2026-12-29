namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A catalog item returned by the API. QualityClass is null until someone picks it, as for items imported from Business Central.
/// </summary>
/// <param name="Id">Identifier of the catalog item.</param>
/// <param name="Name">Name of the catalog item.</param>
/// <param name="Category">Category of the catalog item.</param>
/// <param name="BusinessCentralCode">Business Central code of the item.</param>
/// <param name="Unit">Unit its price is for.</param>
/// <param name="QualityClass">Code of the quality class, or null.</param>
/// <param name="CreatedAt">When the item was added.</param>
/// <param name="UpdatedAt">When the item was last changed, or null.</param>
/// <param name="IsActive">False once the item was removed from the price grid.</param>
public record CatalogItemDto(
    Guid Id,
    string Name,
    string Category,
    string BusinessCentralCode,
    string Unit,
    string? QualityClass,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    bool IsActive = true);
