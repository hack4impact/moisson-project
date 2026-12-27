using System;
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
/// Logic of the home page: the figures of the month, the requests to approve and the latest donations.
/// </summary>
public partial class HomeViewModel : ViewModelBase
{
    /// <summary>
    /// Longest list shown in each block of the page.
    /// </summary>
    private const int MaxRows = 4;

    /// <summary>
    /// Client used to check whether the API is reachable.
    /// </summary>
    private readonly IApiClient _apiClient;

    /// <summary>
    /// Gives the donations.
    /// </summary>
    private readonly IDonationData _data;

    /// <summary>
    /// Opens the other pages.
    /// </summary>
    private readonly INavigator _navigator;

    /// <summary>
    /// Creates the home page. The data is loaded when the view is shown.
    /// </summary>
    /// <param name="apiClient">Client used to check the API.</param>
    /// <param name="data">Gives the donations.</param>
    /// <param name="navigator">Opens the other pages.</param>
    public HomeViewModel(IApiClient apiClient, IDonationData data, INavigator navigator)
    {
        _apiClient = apiClient;
        _data = data;
        _navigator = navigator;
    }

    /// <summary>
    /// Why the page could not be loaded, or null. The Retry button is shown with it.
    /// </summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary>
    /// <c>true</c> when the server cannot give the donations yet. The page then says so instead of showing zeros.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NothingToApproveText))]
    [NotifyPropertyChangedFor(nameof(NoActivityText))]
    public partial bool IsPending { get; set; }

    /// <summary>
    /// <c>true</c> when the price list is more than six months old.
    /// </summary>
    [ObservableProperty]
    public partial bool IsPriceListOutdated { get; set; }

    /// <summary>
    /// Number of donations received this month.
    /// </summary>
    [ObservableProperty]
    public partial string DonationCount { get; set; } = DisplayText.None;

    /// <summary>
    /// Value of the donations received this month.
    /// </summary>
    [ObservableProperty]
    public partial string TotalValue { get; set; } = DisplayText.None;

    /// <summary>
    /// Weight of the donations received this month.
    /// </summary>
    [ObservableProperty]
    public partial string TotalWeight { get; set; } = DisplayText.None;

    /// <summary>
    /// Title of the block of requests to approve, with their number when it is known.
    /// </summary>
    [ObservableProperty]
    public partial string ToApproveTitle { get; set; } = "À approuver";

    /// <summary>
    /// Latest requests waiting for an approval.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNothingToApprove))]
    public partial IReadOnlyList<DonationRecord> ToApprove { get; set; } = [];

    /// <summary>
    /// Latest donations, whatever their status.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoActivity))]
    public partial IReadOnlyList<DonationRecord> Recent { get; set; } = [];

    /// <summary>
    /// <c>true</c> when no request waits for an approval.
    /// </summary>
    public bool HasNothingToApprove => ToApprove.Count == 0;

    /// <summary>
    /// <c>true</c> when there is no donation to show.
    /// </summary>
    public bool HasNoActivity => Recent.Count == 0;

    /// <summary>
    /// Why the block of requests is empty.
    /// </summary>
    public string NothingToApproveText => IsPending ? "Pas encore disponible." : "Aucune demande à approuver.";

    /// <summary>
    /// Why the block of the latest donations is empty.
    /// </summary>
    public string NoActivityText => IsPending ? "Pas encore disponible." : "Aucune activité à afficher.";

    /// <summary>
    /// Checks the API, then fills the page.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var isReachable = await _apiClient.IsApiReachableAsync(cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        ErrorMessage = isReachable ? null : "Le serveur ne répond pas. Vérifiez votre connexion Internet, puis réessayez.";
        if (!isReachable)
        {
            return;
        }

        var overview = await _data.GetOverviewAsync(cancellationToken);
        IsPending = overview is null;
        if (overview is null)
        {
            return;
        }

        var today = DateTime.Today;
        var month = overview.Donations.Where(d => d.ReceivedOn.Year == today.Year && d.ReceivedOn.Month == today.Month).ToList();
        DonationCount = month.Count.ToString(DisplayText.Culture);
        TotalValue = DisplayText.Money(month.Sum(d => d.Value));
        TotalWeight = DisplayText.Weight(month.Sum(d => d.WeightKg));
        IsPriceListOutdated = overview.IsPriceListOutdated;

        var waiting = overview.Donations.Where(d => d.IsInReview).ToList();
        ToApproveTitle = $"À approuver ({waiting.Count})";
        ToApprove = waiting.Take(MaxRows).ToList();
        Recent = overview.Donations.Take(MaxRows).ToList();
    }

    /// <summary>
    /// Opens the calculation of a request.
    /// </summary>
    /// <param name="donation">Request to review.</param>
    [RelayCommand]
    private void Review(DonationRecord donation) => _navigator.OpenCalculation(donation, AppTab.Home);

    /// <summary>
    /// Opens the list of requests in progress.
    /// </summary>
    [RelayCommand]
    private void ShowRequests() => _navigator.Open(AppTab.Requests);

    /// <summary>
    /// Opens the history.
    /// </summary>
    [RelayCommand]
    private void ShowHistory() => _navigator.Open(AppTab.History);

    /// <summary>
    /// Opens the price grid.
    /// </summary>
    [RelayCommand]
    private void ShowPrices() => _navigator.Open(AppTab.Prices);
}
