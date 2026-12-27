namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A catalog item returned by the API. QualityClass is null until someone picks it, as for items imported from Business Central.
/// </summary>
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
