namespace MoissonMontreal.Core.Dtos;

/// <summary>
/// Fields sent when a donor is created or edited.
/// </summary>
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
