namespace MoissonMontreal.Api.Donations;

public record DonationImportRequest(
    string FileName,
    string FileSha256,
    string DocumentNumber,
    string DonorCode,
    DateOnly DonationDate,
    bool ConfirmDuplicate,
    DonationExport Export);
