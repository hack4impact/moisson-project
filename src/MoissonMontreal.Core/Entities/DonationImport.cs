using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Entities;

public class DonationImport
{
    public const int FileNameMaxLength = 255;

    public const int DocumentNumberMaxLength = 50;

    public const int DonorCodeMaxLength = Donor.BusinessCentralCodeMaxLength;

    public Guid Id { get; set; }

    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// SHA-256 checksum of the file, in lowercase hexadecimal. Two identical files have the same checksum, which is how a
    /// second import of the same file is detected.
    /// </summary>
    public string FileSha256 { get; set; } = string.Empty;

    public string DocumentNumber { get; set; } = string.Empty;

    public string DonorCode { get; set; } = string.Empty;

    /// <summary>
    /// Donor found from <see cref="DonorCode"/>, or empty when no donor has that Business Central code.
    /// </summary>
    public Guid? DonorId { get; set; }

    public Donor? Donor { get; set; }

    public DateOnly DonationDate { get; set; }

    public DonationImportStatus Status { get; set; }

    public int RowsRead { get; set; }

    public int RowsImported { get; set; }

    public int RowsRejected { get; set; }

    public int RowsAlreadyImported { get; set; }

    public decimal TotalValue { get; set; }

    public int ImportedByUserId { get; set; }

    public User ImportedBy { get; set; } = null!;

    public DateTimeOffset ImportedAt { get; set; }

    public ICollection<DonationImportError> Errors { get; set; } = [];

    public ICollection<FoodItem> FoodItems { get; set; } = [];
}
