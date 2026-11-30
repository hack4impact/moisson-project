using System;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Talks to the central Moisson Montréal API.
/// </summary>
public interface IApiClient
{
    /// <summary>
    /// Checks whether the API and its database are ready, by calling the API's <c>/health</c> endpoint.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the check early (for example when leaving the page). If cancelled, the method returns <c>false</c>.</param>
    /// <returns><c>true</c> if <c>/health</c> answered 200 (API and database both work); <c>false</c> if the API is unreachable, the database is down (503), or any other error occurs.</returns>
    Task<bool> IsApiReachableAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets the signed-in user from the API's <c>api/me</c> endpoint, which requires a valid access token.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The current user, or <c>null</c> if the API refused the request (for example 401 without a valid token) or could not be reached.</returns>
    Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one donor.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The donor, or the reason it could not be read.</returns>
    Task<DonorResult> GetDonorAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a donor.
    /// </summary>
    /// <param name="request">Fields of the new donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The saved donor, or the reason it was refused.</returns>
    Task<DonorResult> CreateDonorAsync(DonorRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the fields of a donor.
    /// </summary>
    /// <param name="id">Identifier of the donor.</param>
    /// <param name="request">New fields of the donor.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The saved donor, or the reason it was refused.</returns>
    Task<DonorResult> UpdateDonorAsync(Guid id, DonorRequest request, CancellationToken cancellationToken = default);

    /// <summary>
    /// Gets one page of the active donors, sorted by name.
    /// </summary>
    /// <param name="search">Words to find in the name, or an empty text for every donor.</param>
    /// <param name="page">Number of the page, starting at 1.</param>
    /// <param name="cancellationToken">Lets the caller stop the request early.</param>
    /// <returns>The page of donors, or the reason it could not be read.</returns>
    Task<DonorListResult> GetDonorsAsync(string search, int page, CancellationToken cancellationToken = default);
}
