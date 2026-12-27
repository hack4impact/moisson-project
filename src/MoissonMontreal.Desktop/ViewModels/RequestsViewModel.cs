using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Logic of the page of requests in progress: the donations whose receipt is not issued yet.
/// </summary>
/// <param name="data">Gives the donations.</param>
/// <param name="navigator">Opens the other pages.</param>
public partial class RequestsViewModel(IDonationData data, INavigator navigator) : ViewModelBase
{
    /// <summary>
    /// Donations whose receipt is not issued yet, latest first.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequests))]
    public partial IReadOnlyList<DonationRecord> Requests { get; set; } = [];

    /// <summary>
    /// Why the page is empty, or null when it has requests.
    /// </summary>
    [ObservableProperty]
    public partial string? EmptyMessage { get; set; }

    /// <summary>
    /// <c>true</c> when there is at least one request.
    /// </summary>
    public bool HasRequests => Requests.Count > 0;

    /// <summary>
    /// Loads the requests.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var overview = await data.GetOverviewAsync(cancellationToken);
        Requests = overview?.Donations.Where(d => d.IsOpen).ToList() ?? [];
        EmptyMessage = overview is null
            ? "Les demandes s'afficheront ici dès que le serveur pourra les fournir."
            : HasRequests ? null : "Tous les reçus ont été émis.";
    }

    /// <summary>
    /// Opens the calculation of a request.
    /// </summary>
    /// <param name="donation">Request to open.</param>
    [RelayCommand]
    private void Open(DonationRecord donation) => navigator.OpenCalculation(donation, AppTab.Requests);
}
