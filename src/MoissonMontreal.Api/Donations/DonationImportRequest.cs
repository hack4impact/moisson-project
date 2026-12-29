namespace MoissonMontreal.Api.Donations;

/// <summary>
/// What an employee sends to import a Business Central file.
/// </summary>
/// <param name="FileName">Name of the file.</param>
/// <param name="FileSha256">SHA-256 checksum of the file, used to recognize a file already imported.</param>
/// <param name="DocumentNumber">Number of the purchase order in Business Central.</param>
/// <param name="DonorCode">Business Central code of the donor.</param>
/// <param name="DonationDate">Day of the donation, which decides the prices.</param>
/// <param name="ConfirmDuplicate">True to import a file that was already imported.</param>
/// <param name="Export">Rows read from the file.</param>
public record DonationImportRequest(
    string FileName,
    string FileSha256,
    string DocumentNumber,
    string DonorCode,
    DateOnly DonationDate,
    bool ConfirmDuplicate,
    DonationExport Export);
