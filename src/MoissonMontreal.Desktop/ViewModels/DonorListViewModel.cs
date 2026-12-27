using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Logic of the temporary donor list page: shows the donors one page at a time, searches them by name,
/// and opens a donor or an empty profile for a new donor.
/// </summary>
public partial class DonorListViewModel : ViewModelBase
{
    /// <summary>
    /// Time the search waits after the last key before asking the API, so typing a name sends one request instead of one per letter.
    /// </summary>
    public static readonly TimeSpan SearchDelay = TimeSpan.FromMilliseconds(300);

    /// <summary>
    /// <c>true</c> when the role can add a donor.
    /// </summary>
    public bool CanAdd { get; }

    /// <summary>
    /// Client used to read the donors.
    /// </summary>
    private readonly IApiClient _apiClient;

    /// <summary>
    /// Opens the profile of a donor, or an empty profile when given null.
    /// </summary>
    private readonly Action<Guid?> _openDonor;

    /// <summary>
    /// Cancels the wait before the search, when the user types another key or leaves the page.
    /// </summary>
    private CancellationTokenSource? _searchWait;

    /// <summary>
    /// Cancels the page being loaded, when a newer page is asked for or the user leaves the page.
    /// </summary>
    private CancellationTokenSource? _loading;

    /// <summary>
    /// Creates the donor list page.
    /// </summary>
    /// <param name="apiClient">Client used to call the API.</param>
    /// <param name="openDonor">Opens the profile of a donor, or an empty profile when given null.</param>
    /// <param name="canAdd"><c>true</c> when the role can add a donor.</param>
    public DonorListViewModel(IApiClient apiClient, Action<Guid?> openDonor, bool canAdd)
    {
        CanAdd = canAdd;
        _apiClient = apiClient;
        _openDonor = openDonor;
    }

    /// <summary>
    /// Title shown at the top of the page.
    /// </summary>
    public string Title => "Donateurs";

    /// <summary>
    /// Words typed in the search field. The list reloads from the first page after <see cref="SearchDelay"/>.
    /// </summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>
    /// Donors of the current page.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<DonorSummaryDto> Donors { get; set; } = [];

    /// <summary>
    /// Number of the current page, starting at 1.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int Page { get; set; } = 1;

    /// <summary>
    /// Number of pages in the whole list.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int TotalPages { get; set; }

    /// <summary>
    /// Number of donors in the whole list.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CountText))]
    [NotifyPropertyChangedFor(nameof(HasDonors))]
    public partial int TotalCount { get; set; }

    /// <summary>
    /// <c>true</c> when the list has donors. Shows the column headers and the page buttons.
    /// </summary>
    public bool HasDonors => TotalCount > 0;

    /// <summary>
    /// <c>true</c> while a page is being loaded.
    /// </summary>
    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    /// <summary>
    /// Why the list could not be loaded, or null. The Retry button is shown with it.
    /// </summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary>
    /// Message shown when the list is empty: no donor yet, or no donor matches the search. Null when the list has donors.
    /// </summary>
    [ObservableProperty]
    public partial string? EmptyMessage { get; set; }

    /// <summary>
    /// Number of donors in the whole list, such as "53 donateurs", shown next to the page. Empty when the list is empty.
    /// </summary>
    public string CountText => TotalCount == 0
        ? string.Empty
        : $"{TotalCount} {(TotalCount == 1 ? "donateur" : "donateurs")}";

    /// <summary>
    /// Waits <see cref="SearchDelay"/> after each key, then loads the first page of the search.
    /// </summary>
    /// <param name="value">New search text.</param>
    partial void OnSearchTextChanged(string value)
    {
        _searchWait?.Cancel();
        _searchWait = new CancellationTokenSource();
        _ = SearchAfterDelayAsync(_searchWait.Token);
    }

    /// <summary>
    /// Loads the current page again, for example when the page opens or after an error.
    /// </summary>
    [RelayCommand]
    private Task LoadAsync() => LoadPageAsync(Page);

    /// <summary>
    /// Loads the previous page.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private Task PreviousPageAsync() => LoadPageAsync(Page - 1);

    /// <summary>
    /// Loads the next page.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private Task NextPageAsync() => LoadPageAsync(Page + 1);

    /// <summary>
    /// Opens the profile of a donor of the list.
    /// </summary>
    /// <param name="donor">Donor to open.</param>
    [RelayCommand]
    private void Open(DonorSummaryDto donor) => _openDonor(donor.Id);

    /// <summary>
    /// Opens an empty profile to create a donor.
    /// </summary>
    [RelayCommand]
    private void New() => _openDonor(null);

    /// <summary>
    /// Stops the search wait and the page being loaded, when the user leaves the page.
    /// </summary>
    public void Stop()
    {
        _searchWait?.Cancel();
        _loading?.Cancel();
        IsLoading = false;
    }

    /// <summary>
    /// Tells whether there is a page before the current one.
    /// </summary>
    /// <returns><c>true</c> when the current page is not the first.</returns>
    private bool CanGoToPreviousPage() => Page > 1;

    /// <summary>
    /// Tells whether there is a page after the current one.
    /// </summary>
    /// <returns><c>true</c> when the current page is not the last.</returns>
    private bool CanGoToNextPage() => Page < TotalPages;

    /// <summary>
    /// Waits <see cref="SearchDelay"/>, then loads the first page, unless another key was typed meanwhile.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when another key is typed or the user leaves the page.</param>
    private async Task SearchAfterDelayAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(SearchDelay, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await LoadPageAsync(1);
    }

    /// <summary>
    /// Loads one page of the search and shows it, or shows why it could not be loaded.
    /// A newer request cancels this one, so an old answer never replaces a newer one.
    /// </summary>
    /// <param name="page">Number of the page to load.</param>
    private async Task LoadPageAsync(int page)
    {
        _loading?.Cancel();
        _loading = new CancellationTokenSource();
        var cancellationToken = _loading.Token;
        IsLoading = true;
        ErrorMessage = null;

        var search = SearchText;
        var result = await _apiClient.GetDonorsAsync(search, page, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        IsLoading = false;
        if (result.Status != DonorResultStatus.Success || result.Page is null)
        {
            Donors = [];
            TotalCount = 0;
            TotalPages = 0;
            EmptyMessage = null;
            ErrorMessage = result.Status switch
            {
                DonorResultStatus.Unauthorized => "Connectez-vous pour voir les donateurs.",
                DonorResultStatus.Forbidden => "Votre rôle ne permet pas de voir les donateurs.",
                _ => "Impossible de charger les donateurs. Vérifiez votre connexion, puis réessayez.",
            };
            return;
        }

        var loaded = result.Page;
        if (loaded.Items.Count == 0 && loaded.TotalPages > 0 && page > loaded.TotalPages)
        {
            await LoadPageAsync(loaded.TotalPages);
            return;
        }

        Donors = loaded.Items;
        Page = loaded.Page;
        TotalPages = loaded.TotalPages;
        TotalCount = loaded.TotalCount;
        EmptyMessage = loaded.TotalCount > 0
            ? null
            : string.IsNullOrWhiteSpace(search)
                ? "Aucun donateur pour l'instant."
                : $"Aucun donateur ne correspond à « {search.Trim()} ».";
    }
}
