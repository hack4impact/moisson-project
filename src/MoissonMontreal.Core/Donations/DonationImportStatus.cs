using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Donations;

[JsonConverter(typeof(JsonStringEnumConverter<DonationImportStatus>))]
public enum DonationImportStatus
{
    Imported,
    ImportedWithErrors,
    NothingImported,
}
