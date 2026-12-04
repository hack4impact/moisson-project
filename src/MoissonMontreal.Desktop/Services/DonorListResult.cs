using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Answer of the API to a request for one page of the donor list.
/// </summary>
/// <param name="Status">How the request ended. Only Success, Unauthorized, Forbidden and Unavailable are used.</param>
/// <param name="Page">The page of donors, when <paramref name="Status"/> is <see cref="DonorResultStatus.Success"/>.</param>
public record DonorListResult(DonorResultStatus Status, PagedResult<DonorSummaryDto>? Page)
{
    /// <summary>
    /// Creates a result with no page.
    /// </summary>
    /// <param name="status">How the request ended.</param>
    /// <returns>The result.</returns>
    public static DonorListResult Of(DonorResultStatus status) => new(status, null);
}
