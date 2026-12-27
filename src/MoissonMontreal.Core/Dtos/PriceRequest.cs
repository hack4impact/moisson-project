namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// Fields sent when an administrator adds a price to an item. The earlier prices are kept.
/// </summary>
/// <param name="UnitPrice">Price of one unit, in dollars, with at most 4 decimals.</param>
/// <param name="EffectiveDate">First day the price applies.</param>
/// <param name="Source">Where the price comes from. Optional.</param>
public record PriceRequest(decimal? UnitPrice, DateOnly? EffectiveDate, string? Source);
