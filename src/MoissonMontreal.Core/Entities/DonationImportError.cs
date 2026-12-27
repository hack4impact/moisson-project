using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Entities;

public class DonationImportError
{
    public const int MessageMaxLength = 500;

    public const int DescriptionMaxLength = CatalogItem.NameMaxLength;

    public const int UnitMaxLength = CatalogItem.UnitMaxLength;

    public Guid Id { get; set; }

    public Guid DonationImportId { get; set; }

    public DonationImport DonationImport { get; set; } = null!;

    public int RowNumber { get; set; }

    public DonationImportErrorCode Code { get; set; }

    public string Message { get; set; } = string.Empty;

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
