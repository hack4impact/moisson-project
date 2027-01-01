using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Choice of the date filter.
/// </summary>
/// <param name="Label">Text shown.</param>
/// <param name="Days">Days before today, or null for every date.</param>
public record PeriodOption(string Label, int? Days)
{
    /// <summary>Text shown in the list.</summary>
    public override string ToString() => Label;
}

/// <summary>
/// Choice of the status filter.
/// </summary>
/// <param name="Label">Text shown.</param>
/// <param name="Statuses">Statuses kept. Empty for all of them.</param>
public record StatusOption(string Label, IReadOnlyList<ReceiptStatus> Statuses)
{
    /// <summary>Text shown in the list.</summary>
    public override string ToString() => Label;
}

/// <summary>
/// A filter in use, with the command that removes it.
/// </summary>
/// <param name="Label">Text shown.</param>
/// <param name="RemoveCommand">Removes the filter.</param>
public record FilterChip(string Label, IRelayCommand RemoveCommand)
{
    /// <summary>Name read by a screen reader.</summary>
    public string RemoveName => $"Retirer le filtre {Label}";
}

/// <summary>
/// Logic of the history: searches every donation and receipt, shows the detail of one, and exports the results.
/// </summary>
public partial class HistoryViewModel : ViewModelBase
{
    /// <summary>
    /// Receipts per page.
    /// </summary>
    private const int PageSize = 25;

    /// <summary>
    /// Wait after the last key before searching.
    /// </summary>
    private static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    private readonly IApiClient _apiClient;
    private readonly INavigator _navigator;
    private readonly IFileService _files;

    /// <summary>
    /// Stops the search in progress when another one starts.
    /// </summary>
    private CancellationTokenSource? _search;

    /// <summary>
    /// Stops loading the detail when another receipt is chosen.
    /// </summary>
    private CancellationTokenSource? _detail;

    /// <summary>
    /// <c>true</c> while several filters change together, to search only once.
    /// </summary>
    private bool _isChangingFilters;

    /// <summary>
    /// Creates the page.
    /// </summary>
    /// <param name="apiClient">Client used to call the API.</param>
    /// <param name="navigator">Opens the other pages.</param>
    /// <param name="files">Saves the exported file.</param>
    public HistoryViewModel(IApiClient apiClient, INavigator navigator, IFileService files)
    {
        _apiClient = apiClient;
        _navigator = navigator;
        _files = files;
        _isChangingFilters = true;
        DonorPicker = new DonorPicker(apiClient);
        SelectedPeriod = Periods[0];
        SelectedStatus = Statuses[0];
        _isChangingFilters = false;
        DonorPicker.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(DonorPicker.Selected))
            {
                Restart(TimeSpan.Zero);
            }
        };
    }

    /// <summary>Choices of the date filter.</summary>
    public IReadOnlyList<PeriodOption> Periods { get; } =
    [
        new("Toutes les dates", null),
        new("7 derniers jours", 7),
        new("30 derniers jours", 30),
        new("90 derniers jours", 90),
        new("12 derniers mois", 365),
    ];

    /// <summary>Choices of the status filter.</summary>
    public IReadOnlyList<StatusOption> Statuses { get; } =
    [
        new("Tous les statuts", []),
        new("Brouillon ou à corriger", [ReceiptStatus.Draft]),
        new("En révision", [ReceiptStatus.PendingSupplyApproval, ReceiptStatus.PendingFinanceApproval, ReceiptStatus.PendingExecutiveApproval]),
        new("Approuvé", [ReceiptStatus.Approved]),
        new("Terminé", [ReceiptStatus.Issued]),
        new("Annulé", [ReceiptStatus.Cancelled]),
    ];

    /// <summary>Donor filter.</summary>
    public DonorPicker DonorPicker { get; }

    /// <summary><c>true</c> when the role can export the results.</summary>
    public bool CanExport => _navigator.Access.CanExport;

    /// <summary>Text searched in the donor name, the receipt number and the purchase order.</summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>Date filter.</summary>
    [ObservableProperty]
    public partial PeriodOption? SelectedPeriod { get; set; }

    /// <summary>Status filter.</summary>
    [ObservableProperty]
    public partial StatusOption? SelectedStatus { get; set; }

    /// <summary>Filters in use.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasFilters))]
    public partial IReadOnlyList<FilterChip> Filters { get; set; } = [];

    /// <summary><c>true</c> when a filter is in use.</summary>
    public bool HasFilters => Filters.Count > 0;

    /// <summary>Receipts of the page.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasResults))]
    public partial IReadOnlyList<ReceiptRow> Results { get; set; } = [];

    /// <summary>Number of receipts found, or null before the first answer.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText))]
    [NotifyPropertyChangedFor(nameof(HasNoMatch))]
    public partial int? TotalCount { get; set; }

    /// <summary>Number of the page shown.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int Page { get; set; } = 1;

    /// <summary>Number of pages.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int TotalPages { get; set; }

    /// <summary>Receipt chosen in the list, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    public partial ReceiptRow? Selected { get; set; }

    /// <summary>History of the receipt chosen.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<HistoryStep> Steps { get; set; } = [];

    /// <summary>Message shown when something fails, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary><c>true</c> when a receipt is chosen.</summary>
    public bool HasSelection => Selected is not null;

    /// <summary><c>true</c> when the page has receipts.</summary>
    public bool HasResults => Results.Count > 0;

    /// <summary><c>true</c> when there is more than one page.</summary>
    public bool HasPages => TotalPages > 1;

    /// <summary><c>true</c> when nothing matches the filters.</summary>
    public bool HasNoMatch => TotalCount == 0;

    /// <summary>Number of results.</summary>
    public string CountText => TotalCount switch
    {
        null => string.Empty,
        0 => "0 résultat",
        1 => "1 résultat",
        var count => $"{count} résultats - plus récents en premier",
    };

    /// <summary>Loads the current page.</summary>
    [RelayCommand]
    private Task LoadAsync() => LoadPageAsync(Page, TimeSpan.Zero);

    /// <summary>Opens the previous page.</summary>
    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private Task PreviousPageAsync() => LoadPageAsync(Page - 1, TimeSpan.Zero);

    /// <summary>Opens the next page.</summary>
    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private Task NextPageAsync() => LoadPageAsync(Page + 1, TimeSpan.Zero);

    /// <summary>Removes every filter.</summary>
    [RelayCommand]
    private void ClearFilters()
    {
        _isChangingFilters = true;
        SearchText = string.Empty;
        SelectedPeriod = Periods[0];
        SelectedStatus = Statuses[0];
        DonorPicker.Clear();
        _isChangingFilters = false;
        Restart(TimeSpan.Zero);
    }

    /// <summary>Closes the detail.</summary>
    [RelayCommand]
    private void CloseDetail() => Selected = null;

    /// <summary>Opens a receipt.</summary>
    [RelayCommand]
    private void Open(ReceiptRow row) => _navigator.OpenReceipt(row.Receipt.Id);

    /// <summary>Saves the results as a CSV file for Excel.</summary>
    [RelayCommand]
    private async Task ExportAsync()
    {
        var export = await _apiClient.ExportReceiptsAsync(Query());
        ErrorMessage = export.ErrorMessage;
        if (export.Value is { } file)
        {
            ErrorMessage = await FileActions.SaveAsync(_files, file);
        }
    }

    /// <summary>
    /// Stops the requests in progress, when the page is left.
    /// </summary>
    public void Stop()
    {
        _search?.Cancel();
        _detail?.Cancel();
    }

    private bool CanGoToPreviousPage() => Page > 1;

    private bool CanGoToNextPage() => Page < TotalPages;

    partial void OnSearchTextChanged(string value) => Restart(SearchDelay);

    partial void OnSelectedPeriodChanged(PeriodOption? value) => Restart(TimeSpan.Zero);

    partial void OnSelectedStatusChanged(StatusOption? value) => Restart(TimeSpan.Zero);

    partial void OnSelectedChanged(ReceiptRow? value)
    {
        _detail?.Cancel();
        Steps = [];
        if (value is not null)
        {
            _detail = new CancellationTokenSource();
            _ = LoadStepsAsync(value, _detail.Token);
        }
    }

    /// <summary>
    /// Searches again from the first page.
    /// </summary>
    private void Restart(TimeSpan delay)
    {
        if (!_isChangingFilters)
        {
            _ = LoadPageAsync(1, delay);
        }
    }

    /// <summary>
    /// Reads the history of the receipt chosen.
    /// </summary>
    private async Task LoadStepsAsync(ReceiptRow row, CancellationToken cancellationToken)
    {
        var detail = await _apiClient.GetReceiptAsync(row.Receipt.Id, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        ErrorMessage = detail.ErrorMessage;
        Steps = detail.Value is null ? [] : ReceiptText.History(detail.Value);
    }

    /// <summary>
    /// Builds the query from the filters.
    /// </summary>
    private ReceiptQuery Query() => new(
        SearchText,
        DonorPicker.Donor?.Id,
        SelectedPeriod?.Days is { } days ? DateOnly.FromDateTime(DateTime.Today).AddDays(-days) : null,
        null,
        SelectedStatus?.Statuses);

    /// <summary>
    /// Loads a page after a delay, unless another search starts in the meantime.
    /// </summary>
    private async Task LoadPageAsync(int page, TimeSpan delay)
    {
        _search?.Cancel();
        _search = new CancellationTokenSource();
        var cancellationToken = _search.Token;
        ShowFilters();
        if (delay > TimeSpan.Zero)
        {
            await Task.Delay(delay, cancellationToken).ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
        }

        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        var result = await _apiClient.GetReceiptsAsync(Query(), page, PageSize, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        ErrorMessage = result.ErrorMessage;
        if (result.Value is not { } loaded)
        {
            return;
        }

        if (page > 1 && page > loaded.TotalPages)
        {
            await LoadPageAsync(Math.Max(1, loaded.TotalPages), TimeSpan.Zero);
            return;
        }

        var selectedId = Selected?.Receipt.Id;
        Results = [.. loaded.Items.Select(r => new ReceiptRow(r))];
        Page = page;
        TotalPages = loaded.TotalPages;
        TotalCount = loaded.TotalCount;
        Selected = Results.FirstOrDefault(r => r.Receipt.Id == selectedId);
    }

    /// <summary>
    /// Shows one chip per filter in use.
    /// </summary>
    private void ShowFilters()
    {
        List<FilterChip> filters = [];
        if (SelectedPeriod is { Days: not null } period)
        {
            filters.Add(new FilterChip(period.Label, new RelayCommand(() => SelectedPeriod = Periods[0])));
        }

        if (DonorPicker.Donor is { } donor)
        {
            filters.Add(new FilterChip(donor.Name, new RelayCommand(DonorPicker.Clear)));
        }

        if (SelectedStatus is { Statuses.Count: > 0 } status)
        {
            filters.Add(new FilterChip(status.Label, new RelayCommand(() => SelectedStatus = Statuses[0])));
        }

        Filters = filters;
    }
}
