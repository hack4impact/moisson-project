using System.Text.Json.Serialization;

namespace MoissonMontreal.Core.Donations;

/// <summary>
/// Why a row of a Business Central file was rejected.
/// </summary>
[JsonConverter(typeof(JsonStringEnumConverter<DonationImportErrorCode>))]
public enum DonationImportErrorCode
{
    /// <summary>
    /// A cell of the row holds an Excel error, such as #N/A.
    /// </summary>
    ExcelError,
    /// <summary>
    /// The line type is not Article, so the row is not a donated item.
    /// </summary>
    NotAnItemLine,
    /// <summary>
    /// The item code is empty.
    /// </summary>
    MissingItemCode,
    /// <summary>
    /// The quantity is empty.
    /// </summary>
    MissingQuantity,
    /// <summary>
    /// The quantity is not a number, is too large or has more than 2 decimals.
    /// </summary>
    InvalidQuantity,
    /// <summary>
    /// The quantity is zero or negative, such as a return.
    /// </summary>
    NegativeQuantity,
    /// <summary>
    /// The unit is empty.
    /// </summary>
    MissingUnit,
    /// <summary>
    /// The quality is empty.
    /// </summary>
    MissingQuality,
    /// <summary>
    /// The quality is not one of <see cref="BusinessCentralQuality.KnownValues"/>.
    /// </summary>
    UnknownQuality,
    /// <summary>
    /// No donor has the Business Central code given for the import.
    /// </summary>
    UnknownDonor,
    /// <summary>
    /// The Business Central item is not matched to a catalog item yet.
    /// </summary>
    UnmappedItem,
    /// <summary>
    /// The matched catalog item was removed from the price grid.
    /// </summary>
    InactiveCatalogItem,
    /// <summary>
    /// The line is not in kg, or not in the unit of the catalog item, so the price cannot be used.
    /// </summary>
    UnitMismatch,
    /// <summary>
    /// The catalog item has no price on the donation date.
    /// </summary>
    NoPriceOnDate,
}
