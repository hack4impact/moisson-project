namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A quality class and the share of the price it keeps.
/// </summary>
/// <param name="Code">Code of the class, such as B.</param>
/// <param name="Name">Name of the class.</param>
/// <param name="Percentage">Share of the price applied by default.</param>
/// <param name="MinPercentage">Lowest share allowed.</param>
/// <param name="MaxPercentage">Highest share allowed.</param>
/// <param name="IsFixed">True for a class whose percentages never change (A and C).</param>
public record QualityClassDto(string Code, string Name, decimal Percentage, decimal MinPercentage, decimal MaxPercentage, bool IsFixed);

/// <summary>
/// Fields sent when an administrator changes the percentages of a quality class.
/// </summary>
/// <param name="Percentage">Share of the price applied by default.</param>
/// <param name="MinPercentage">Lowest share allowed.</param>
/// <param name="MaxPercentage">Highest share allowed.</param>
public record QualityClassRequest(decimal? Percentage, decimal? MinPercentage, decimal? MaxPercentage);
