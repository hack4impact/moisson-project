namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// Fields sent when a donor is created or edited.
/// </summary>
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
/// <param name="Version">Version of the donor that was edited. Required to change a donor, ignored to create one.</param>
public record DonorRequest(
    string? Name,
    string? Type,
    string? Address,
    string? City,
    string? Province,
    string? PostalCode,
    string? ContactPerson,
    string? Email,
    string? Phone,
    string? Notes,
    string? BusinessCentralCode,
    uint? Version = null);
