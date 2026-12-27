using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Donations;

[JsonConverter(typeof(JsonStringEnumConverter<DonationImportErrorCode>))]
public enum DonationImportErrorCode
{
    ExcelError,
    NotAnItemLine,
    MissingItemCode,
    MissingQuantity,
    InvalidQuantity,
    NegativeQuantity,
    MissingUnit,
    MissingQuality,
    UnknownQuality,
    UnknownDonor,
    UnmappedItem,
    InactiveCatalogItem,
    UnitMismatch,
    NoPriceOnDate,
}
