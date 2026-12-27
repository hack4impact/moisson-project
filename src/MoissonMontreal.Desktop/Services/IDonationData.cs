using System.Threading;
using System.Threading.Tasks;
using MoissonMontreal.Desktop.Models;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Gives the donations and receipts to the screens. Separate from <see cref="IApiClient"/> until the API can list them.
/// </summary>
public interface IDonationData
{
    /// <summary>
    /// <c>true</c> when the data is made up for a demonstration. The main window then says so.
    /// </summary>
    bool IsSample { get; }

    /// <summary>
    /// Reads the donations.
    /// </summary>
    /// <param name="cancellationToken">Lets the caller stop early.</param>
    /// <returns>The donations, or null while the server cannot give them.</returns>
    Task<DonationOverview?> GetOverviewAsync(CancellationToken cancellationToken = default);
}

/// <summary>
/// Used by the real app until the API has routes that list the donations and the receipts: the screens show an empty state.
/// Replace it with an implementation that calls the API once these routes exist.
/// </summary>
public class PendingDonationData : IDonationData
{
    /// <inheritdoc/>
    public bool IsSample => false;

    /// <inheritdoc/>
    public Task<DonationOverview?> GetOverviewAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<DonationOverview?>(null);
}
