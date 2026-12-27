namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A donor returned by the API.
/// </summary>
/// <param name="Version">Version of the donor, to send back with the next change.</param>
public record DonorDto(
    Guid Id,
    string Name,
    string Type,
    string? Address,
    string? City,
    string? Province,
    string? PostalCode,
    string? ContactPerson,
    string? Email,
    string? Phone,
    string? Notes,
    string? BusinessCentralCode,
    DateTimeOffset CreatedAt,
    DateTimeOffset? UpdatedAt,
    uint Version = 0);
