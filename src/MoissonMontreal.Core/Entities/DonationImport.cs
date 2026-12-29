using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Entities;

/// <summary>
/// One import of a Business Central file, kept with its counts so the history can be shown.
/// </summary>
public class DonationImport
{
    /// <summary>
    /// Longest file name.
    /// </summary>
    public const int FileNameMaxLength = 255;

    /// <summary>
    /// Longest purchase order number.
    /// </summary>
    public const int DocumentNumberMaxLength = 50;

    /// <summary>
    /// Longest Business Central code of a donor.
    /// </summary>
    public const int DonorCodeMaxLength = Donor.BusinessCentralCodeMaxLength;

    /// <summary>
    /// Identifier of the import.
    /// </summary>
    public Guid Id { get; set; }

    /// <summary>
    /// Name of the imported file.
    /// </summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>
    /// SHA-256 checksum of the file, in lowercase hexadecimal. Two identical files have the same checksum, which is how a
    /// second import of the same file is detected.
    /// </summary>
    public string FileSha256 { get; set; } = string.Empty;

    /// <summary>
    /// Number of the purchase order in Business Central.
    /// </summary>
    public string DocumentNumber { get; set; } = string.Empty;

    /// <summary>
    /// Business Central code of the donor, as typed for the import.
    /// </summary>
    public string DonorCode { get; set; } = string.Empty;

    /// <summary>
    /// Donor found from <see cref="DonorCode"/>, or empty when no donor has that Business Central code.
    /// </summary>
    public Guid? DonorId { get; set; }

    /// <summary>
    /// The donor, or null when no donor has the code.
    /// </summary>
    public Donor? Donor { get; set; }

    /// <summary>
    /// Day of the donation, which decides the prices.
    /// </summary>
    public DateOnly DonationDate { get; set; }

    /// <summary>
    /// Result of the import.
    /// </summary>
    public DonationImportStatus Status { get; set; }

    /// <summary>
    /// Number of rows in the file that are not empty. It is the sum of the three other counts.
    /// </summary>
    public int RowsRead { get; set; }

    /// <summary>
    /// Number of rows that became donations.
    /// </summary>
    public int RowsImported { get; set; }

    /// <summary>
    /// Number of rows with an error.
    /// </summary>
    public int RowsRejected { get; set; }

    /// <summary>
    /// Number of rows skipped because an earlier import has them.
    /// </summary>
    public int RowsAlreadyImported { get; set; }

    /// <summary>
    /// Total value of the imported rows, in dollars.
    /// </summary>
    public decimal TotalValue { get; set; }

    /// <summary>
    /// Identifier of the employee who imported the file.
    /// </summary>
    public int ImportedByUserId { get; set; }

    /// <summary>
    /// The employee who imported the file.
    /// </summary>
    public User ImportedBy { get; set; } = null!;

    /// <summary>
    /// When the file was imported.
    /// </summary>
    public DateTimeOffset ImportedAt { get; set; }

    /// <summary>
    /// Rejected rows.
    /// </summary>
    public ICollection<DonationImportError> Errors { get; set; } = [];

    /// <summary>
    /// Donations created by the import.
    /// </summary>
    public ICollection<FoodItem> FoodItems { get; set; } = [];
}
