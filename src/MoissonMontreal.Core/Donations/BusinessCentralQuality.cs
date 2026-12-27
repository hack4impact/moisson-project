namespace MoissonMontreal.Core.Donations;

/// <summary>
/// Turns the quality written by the operations team in Business Central (column "Qualité du test") into a quality class.
/// To confirm with Moisson Montréal: Bon is read as A, Moyen as B and Mauvais as C.
/// </summary>
public static class BusinessCentralQuality
{
    private static readonly Dictionary<string, string> Classes = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Bon"] = "A",
        ["Moyen"] = "B",
        ["Mauvais"] = "C",
    };

    public static IReadOnlyCollection<string> KnownValues => Classes.Keys;

    public static bool TryGetQualityClass(string businessCentralQuality, out string qualityClass) =>
        Classes.TryGetValue(businessCentralQuality.Trim(), out qualityClass!);
}
