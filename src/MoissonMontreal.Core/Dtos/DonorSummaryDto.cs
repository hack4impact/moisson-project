namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// One donor in the donor list: what is needed to recognize it and open its profile.
/// </summary>
/// <param name="Id">Identifier of the donor.</param>
/// <param name="Name">Name of the donor.</param>
/// <param name="Type">Type of the donor: individual or organization.</param>
/// <param name="City">City of the donor, or null.</param>
/// <param name="BusinessCentralCode">Code of the donor in Business Central, or null.</param>
/// <param name="IsActive"><c>false</c> when the donor is deactivated.</param>
public record DonorSummaryDto(
    Guid Id,
    string Name,
    string Type,
    string? City,
    string? BusinessCentralCode,
    bool IsActive);
