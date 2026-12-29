using MoissonMontreal.Core.Donations;

namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A row rejected by an import.
/// </summary>
/// <param name="RowNumber">Number of the row in the Excel file.</param>
/// <param name="Code">Why the row was rejected.</param>
/// <param name="Message">Explanation in English for the employee, which the app translates.</param>
/// <param name="BusinessCentralCode">Business Central code of the item, or null when it could not be read.</param>
/// <param name="Description">Description of the item, or null when it could not be read.</param>
/// <param name="Unit">Unit of the line, or null when it could not be read.</param>
public record DonationImportErrorDto(
    int RowNumber,
    DonationImportErrorCode Code,
    string Message,
    string? BusinessCentralCode,
    string? Description = null,
    string? Unit = null);
