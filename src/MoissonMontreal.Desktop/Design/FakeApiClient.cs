using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.Design;

/// <summary>
/// Fake API client for the IDE previewer. Always reports the API as online, without any network call.
/// </summary>
public class FakeApiClient : IApiClient
{
    /// <inheritdoc/>
    public Task<bool> IsApiReachableAsync(CancellationToken cancellationToken = default)
    {
        return Task.FromResult(true);
    }

    /// <inheritdoc/>
    public Task<CurrentUserDto?> GetCurrentUserAsync(CancellationToken cancellationToken = default)
    {
        var user = new CurrentUserDto(
            ObjectId: "00000000-0000-0000-0000-000000000000",
            Name: "Preview User",
            Email: "preview@example.org",
            TenantId: null);
        return Task.FromResult<CurrentUserDto?>(user);
    }

    /// <inheritdoc/>
    public Task<DonorResult> GetDonorAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(DonorResult.Of(DonorResultStatus.NotFound));
    }

    /// <inheritdoc/>
    public Task<DonorListResult> GetDonorsAsync(string search, int page, CancellationToken cancellationToken = default)
    {
        DonorSummaryDto[] donors =
        [
            new(Guid.NewGuid(), "Boulangerie Saint-Laurent", "organization", "Montréal", "C-100", true),
            new(Guid.NewGuid(), "Hélène Roy", "individual", "Laval", null, true),
            new(Guid.NewGuid(), "Marché Jean-Talon", "organization", "Montréal", "C-200", true),
        ];
        return Task.FromResult(new DonorListResult(DonorResultStatus.Success, new PagedResult<DonorSummaryDto>(donors, page, 25, 53, 3)));
    }

    /// <inheritdoc/>
    public Task<DonorResult> CreateDonorAsync(DonorRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Saved(Guid.NewGuid(), request, null));
    }

    /// <inheritdoc/>
    public Task<DonorResult> UpdateDonorAsync(Guid id, DonorRequest request, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Saved(id, request, DateTimeOffset.UtcNow));
    }

    /// <summary>
    /// Returns the request as if the API had saved it.
    /// </summary>
    /// <param name="id">Identifier given to the donor.</param>
    /// <param name="request">Fields of the donor.</param>
    /// <param name="updatedAt">Date and time of the change, or null for a new donor.</param>
    /// <returns>A successful result.</returns>
    private static DonorResult Saved(Guid id, DonorRequest request, DateTimeOffset? updatedAt)
    {
        var donor = new DonorDto(
            id,
            request.Name ?? string.Empty,
            request.Type ?? string.Empty,
            request.Address,
            request.City,
            request.Province,
            request.PostalCode,
            request.ContactPerson,
            request.Email,
            request.Phone,
            request.Notes,
            request.BusinessCentralCode,
            DateTimeOffset.UtcNow,
            updatedAt);
        return new DonorResult(DonorResultStatus.Success, donor, new Dictionary<string, string[]>());
    }
}
