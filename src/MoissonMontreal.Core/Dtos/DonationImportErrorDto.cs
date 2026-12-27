using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Dtos;

public record DonationImportErrorDto(
    int RowNumber,
    DonationImportErrorCode Code,
    string Message,
    string? BusinessCentralCode,
    string? Description = null,
    string? Unit = null);
