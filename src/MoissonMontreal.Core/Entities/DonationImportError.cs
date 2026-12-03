using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Entities;

public class DonationImportError
{
    public const int MessageMaxLength = 500;

    public Guid Id { get; set; }

    public Guid DonationImportId { get; set; }

    public DonationImport DonationImport { get; set; } = null!;

    public int RowNumber { get; set; }

    public DonationImportErrorCode Code { get; set; }

    public string Message { get; set; } = string.Empty;

    public string? BusinessCentralCode { get; set; }
}
