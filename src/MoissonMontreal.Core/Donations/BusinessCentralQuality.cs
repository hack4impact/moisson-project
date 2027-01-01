namespace MoissonMontreal.Core.Donations;

/// <summary>
/// Turns the quality written by the operations team in Business Central (column "Qualité du test") into a quality class.
/// Bon is read as A, Moyen as B and Mauvais as C. Moisson Montréal uses Bon and Moyen: food that is not good is thrown away
/// or composted without being entered in Business Central.
/// </summary>
public static class BusinessCentralQuality
{
    private static readonly Dictionary<string, string> Classes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bon"] = "A",
        ["Moyen"] = "B",
        ["Mauvais"] = "C",
    };

    /// <summary>
    /// Qualities the import understands, as written in Business Central.
    /// </summary>
    public static IReadOnlyCollection<string> KnownValues => Classes.Keys;

    /// <summary>
    /// Finds the quality class of a Business Central quality. Spaces around it and its case are ignored.
    /// </summary>
    /// <param name="businessCentralQuality">Quality written in Business Central, such as Bon.</param>
    /// <param name="qualityClass">Code of the quality class, such as A.</param>
    /// <returns>False when the quality is unknown.</returns>
    public static bool TryGetQualityClass(string businessCentralQuality, out string qualityClass) =>
        Classes.TryGetValue(businessCentralQuality.Trim(), out qualityClass!);
}
