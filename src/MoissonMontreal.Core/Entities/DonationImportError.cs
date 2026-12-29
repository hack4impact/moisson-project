using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Entities;

/// <summary>
/// A row of a Business Central file that an import rejected.
/// </summary>
public class DonationImportError
{
    /// <summary>
    /// Longest message.
    /// </summary>
    public const int MessageMaxLength = 500;

    /// <summary>
    /// Longest description of an item.
    /// </summary>
    public const int DescriptionMaxLength = CatalogItem.NameMaxLength;

    /// <summary>
    /// Longest unit.
    /// </summary>
    public const int UnitMaxLength = CatalogItem.UnitMaxLength;

    /// <summary>
    /// Identifier of the error.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Identifier of the import.
    /// </summary>
    public Guid DonationImportId { get; set; }

    /// <summary>
    /// The import.
    /// </summary>
    public DonationImport DonationImport { get; set; } = null!;

    /// <summary>
    /// Number of the row in the Excel file.
    /// </summary>
    public int RowNumber { get; set; }

    /// <summary>
    /// Why the row was rejected.
    /// </summary>
    public DonationImportErrorCode Code { get; set; }

    /// <summary>
    /// Explanation in English for the employee, which the app translates.
    /// </summary>
    public string Message { get; set; } = string.Empty;

    /// <summary>
    /// Business Central code of the item. Empty when it could not be read.
    /// </summary>
    public string? BusinessCentralCode { get; set; }

    /// <summary>
    /// Description of the item on the Business Central line, so an unmatched item can be shown with its label. Empty when the row could not be read.
    /// </summary>
    public string? Description { get; set; }

    /// <summary>
    /// Unit of the Business Central line, such as KG or CA. Empty when the row could not be read.
    /// </summary>
    public string? Unit { get; set; }
}
