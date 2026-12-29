using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Donations;

/// <summary>
/// Result of the import of a Business Central file.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DonationImportStatus>))]
public enum DonationImportStatus
{
    /// <summary>
    /// No row was rejected.
    /// </summary>
    Imported,
    /// <summary>
    /// Some rows were imported and others were rejected.
    /// </summary>
    ImportedWithErrors,
    /// <summary>
    /// No row was imported.
    /// </summary>
    NothingImported,
}
