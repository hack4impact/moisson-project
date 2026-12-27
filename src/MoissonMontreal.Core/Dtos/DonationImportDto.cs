using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Dtos;

public record DonationImportDto(
    Guid Id,
    string FileName,
    string DocumentNumber,
    string DonorCode,
    string? DonorName,
    DateOnly DonationDate,
    DonationImportStatus Status,
    int RowsRead,
    int RowsImported,
    int RowsRejected,
    int RowsAlreadyImported,
    decimal TotalValue,
    string ImportedBy,
    DateTimeOffset ImportedAt);

public record DonationImportReport(
    DonationImportDto Import,
    IReadOnlyList<string> UnmappedItems,
    IReadOnlyList<string> UnknownDonors);

public record DonationImportLineDto(
    string SourceKey,
    string? BusinessCentralCode,
    string Name,
    decimal Quantity,
    string Unit,
    string QualityClass,
    decimal? QualityPercent,
    decimal? UnitPrice,
    DateOnly? PriceEffectiveDate,
    decimal? Value);
