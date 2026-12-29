namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// A donor returned by the API.
/// </summary>
/// <param name="Id">Identifier of the donor.</param>
/// <param name="Name">Name of the person or organization.</param>
/// <param name="Type">Type of donor, one of <see cref="Entities.DonorTypes"/>.</param>
/// <param name="Address">Number and street.</param>
/// <param name="City">City.</param>
/// <param name="Province">Province.</param>
/// <param name="PostalCode">Postal code.</param>
/// <param name="ContactPerson">Person to contact.</param>
/// <param name="Email">Email address.</param>
/// <param name="Phone">Phone number.</param>
/// <param name="Notes">Free text about the donor.</param>
/// <param name="BusinessCentralCode">Code of the donor in Business Central, used by the imports.</param>
/// <param name="CreatedAt">When the donor was added.</param>
/// <param name="UpdatedAt">When the donor was last changed, or null.</param>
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
