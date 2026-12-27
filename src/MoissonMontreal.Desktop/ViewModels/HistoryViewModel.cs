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
/// A choice of the date filter.
/// </summary>
/// <param name="Label">Text of the choice.</param>
/// <param name="Days">Number of days kept, or null for every date.</param>
public record PeriodOption(string Label, int? Days)
{
    /// <inheritdoc/>
    public override string ToString() => Label;
}

/// <summary>
/// A filter in use, shown under the fields.
/// </summary>
/// <param name="Label">What is filtered.</param>
/// <param name="RemoveCommand">Removes this filter only.</param>
public record FilterChip(string Label, IRelayCommand RemoveCommand)
{
    /// <summary>
    /// Name of the button for screen readers.
    /// </summary>
    public string RemoveName => $"Retirer le filtre {Label}";
}

/// <summary>
/// Logic of the history page: filters the donations and shows the selected one in a side panel.
/// </summary>
public partial class HistoryViewModel : ViewModelBase
{
    /// <summary>
    /// First choice of the donor filter.
    /// </summary>
    private const string AllDonors = "Tous les donateurs";

    /// <summary>
    /// First choice of the status filter.
    /// </summary>
    private const string AllStatuses = "Tous les statuts";

    /// <summary>
    /// Gives the donations.
    /// </summary>
    private readonly IDonationData _data;

    /// <summary>
    /// Opens the other pages.
    /// </summary>
    private readonly INavigator _navigator;

    /// <summary>
    /// Every donation, before the filters.
    /// </summary>
    private IReadOnlyList<DonationRecord> _all = [];

    /// <summary>
    /// <c>true</c> while several filters change at once, so the list is computed only once.
    /// </summary>
    private bool _isResetting;

    /// <summary>
    /// Creates the history page.
    /// </summary>
    /// <param name="data">Gives the donations.</param>
    /// <param name="navigator">Opens the other pages.</param>
    public HistoryViewModel(IDonationData data, INavigator navigator)
    {
        _data = data;
        _navigator = navigator;
        SelectedPeriod = Periods[2];
    }

    /// <summary>
    /// Choices of the date filter, from every date to the shortest period.
    /// </summary>
    public IReadOnlyList<PeriodOption> Periods { get; } =
    [
        new("Toutes les dates", null),
        new("7 derniers jours", 7),
        new("30 derniers jours", 30),
        new("90 derniers jours", 90),
        new("12 derniers mois", 365),
    ];

    /// <summary>
    /// Choices of the donor filter.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Donors { get; set; } = [AllDonors];

    /// <summary>
    /// Choices of the status filter.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Statuses { get; set; } = [AllStatuses];

    /// <summary>
    /// Donor name or receipt number typed in the search field.
    /// </summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>
    /// Selected period.
    /// </summary>
    [ObservableProperty]
    public partial PeriodOption? SelectedPeriod { get; set; }

    /// <summary>
    /// Selected donor.
    /// </summary>
    [ObservableProperty]
    public partial string? SelectedDonor { get; set; } = AllDonors;

    /// <summary>
    /// Selected status.
    /// </summary>
    [ObservableProperty]
    public partial string? SelectedStatus { get; set; } = AllStatuses;

    /// <summary>
    /// Filters in use.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilters))]
    public partial IReadOnlyList<FilterChip> Filters { get; set; } = [];

    /// <summary>
    /// <c>true</c> when a filter is in use.
    /// </summary>
    public bool HasFilters => Filters.Count > 0;

    /// <summary>
    /// Donations that match the filters, latest first.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    [NotifyPropertyChangedFor(nameof(CountText))]
    public partial IReadOnlyList<DonationRecord> Results { get; set; } = [];

    /// <summary>
    /// Donation shown in the side panel, or null when the panel is closed.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial DonationRecord? Selected { get; set; }

    /// <summary>
    /// <c>true</c> when the server cannot give the donations yet.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    public partial bool IsPending { get; set; }

    /// <summary>
    /// <c>true</c> when the side panel is open.
    /// </summary>
    public bool HasSelection => Selected is not null;

    /// <summary>
    /// <c>true</c> when at least one donation matches.
    /// </summary>
    public bool HasResults => Results.Count > 0;

    /// <summary>
    /// <c>true</c> when no donation matches the filters.
    /// </summary>
    public bool HasNoMatch => !IsPending && Results.Count == 0;

    /// <summary>
    /// Number of results, such as "5 résultats - plus récents en premier".
    /// </summary>
    public string CountText => Results.Count switch
    {
        0 => "0 résultat",
        1 => "1 résultat",
        var count => $"{count} résultats - plus récents en premier",
    };

    /// <summary>
    /// Loads the donations.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var overview = await _data.GetOverviewAsync(cancellationToken);
        IsPending = overview is null;
        _all = overview?.Donations ?? [];
        _isResetting = true;
        Donors = [AllDonors, .. _all.Select(d => d.Donor).Distinct().Order(StringComparer.Create(DisplayText.Culture, true))];
        Statuses = [AllStatuses, .. _all.Select(d => d.StatusText).Distinct()];
        SelectedDonor = AllDonors;
        SelectedStatus = AllStatuses;
        _isResetting = false;
        Apply();
    }

    /// <summary>
    /// Removes every filter.
    /// </summary>
    [RelayCommand]
    private void ClearFilters()
    {
        _isResetting = true;
        SearchText = string.Empty;
        SelectedPeriod = Periods[0];
        SelectedDonor = AllDonors;
        SelectedStatus = AllStatuses;
        _isResetting = false;
        Apply();
    }

    /// <summary>
    /// Closes the side panel.
    /// </summary>
    [RelayCommand]
    private void CloseDetail() => Selected = null;

    /// <summary>
    /// Opens the calculation of a donation.
    /// </summary>
    /// <param name="donation">Donation to show.</param>
    [RelayCommand]
    private void ShowCalculation(DonationRecord donation) => _navigator.OpenCalculation(donation, AppTab.History);

    /// <summary>
    /// Opens the receipt of a donation.
    /// </summary>
    /// <param name="donation">Donation whose receipt is shown.</param>
    [RelayCommand]
    private void ShowReceipt(DonationRecord donation) => _navigator.OpenReceipt(donation, AppTab.History);

    /// <summary>
    /// Filters again after a change of the search.
    /// </summary>
    /// <param name="value">New search.</param>
    partial void OnSearchTextChanged(string value) => Apply();

    /// <summary>
    /// Filters again after a change of the period.
    /// </summary>
    /// <param name="value">New period.</param>
    partial void OnSelectedPeriodChanged(PeriodOption? value) => Apply();

    /// <summary>
    /// Filters again after a change of the donor.
    /// </summary>
    /// <param name="value">New donor.</param>
    partial void OnSelectedDonorChanged(string? value) => Apply();

    /// <summary>
    /// Filters again after a change of the status.
    /// </summary>
    /// <param name="value">New status.</param>
    partial void OnSelectedStatusChanged(string? value) => Apply();

    /// <summary>
    /// Computes the results and the filters in use.
    /// </summary>
    private void Apply()
    {
        if (_isResetting)
        {
            return;
        }

        var search = SearchText.Trim();
        var days = SelectedPeriod?.Days;
        var donor = SelectedDonor == AllDonors ? null : SelectedDonor;
        var status = SelectedStatus == AllStatuses ? null : SelectedStatus;
        var firstDay = days is { } count ? DateOnly.FromDateTime(DateTime.Today).AddDays(-count) : DateOnly.MinValue;

        var selected = Selected;
        Results = _all
            .Where(d => d.SubmittedOn >= firstDay)
            .Where(d => donor is null || d.Donor == donor)
            .Where(d => status is null || d.StatusText == status)
            .Where(d => DisplayText.Contains(d.Donor, search) || DisplayText.Contains(d.ReceiptNumber, search))
            .OrderByDescending(d => d.SubmittedOn)
            .ToList();
        Selected = Results.Contains(selected) ? selected : null;

        List<FilterChip> filters = [];
        if (days is not null)
        {
            filters.Add(new FilterChip(SelectedPeriod!.Label, new RelayCommand(() => SelectedPeriod = Periods[0])));
        }

        if (donor is not null)
        {
            filters.Add(new FilterChip(donor, new RelayCommand(() => SelectedDonor = AllDonors)));
        }

        if (status is not null)
        {
            filters.Add(new FilterChip(status, new RelayCommand(() => SelectedStatus = AllStatuses)));
        }

        Filters = filters;
    }
}
