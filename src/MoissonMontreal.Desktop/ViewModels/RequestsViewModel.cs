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
/// Logic of the requests in progress: every receipt not issued nor cancelled.
/// </summary>
/// <param name="apiClient">Client used to call the API.</param>
/// <param name="navigator">Opens the other pages.</param>
public partial class RequestsViewModel(IApiClient apiClient, INavigator navigator) : ViewModelBase
{
    /// <summary>
    /// Receipts per page.
    /// </summary>
    private const int PageSize = 25;

    /// <summary>Receipts of the page.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRequests))]
    public partial IReadOnlyList<ReceiptRow> Requests { get; set; } = [];

    /// <summary><c>true</c> to keep only the receipts the employee can approve now.</summary>
    [ObservableProperty]
    public partial bool OnlyToApprove { get; set; }

    /// <summary>Text shown when the list is empty, or null.</summary>
    [ObservableProperty]
    public partial string? EmptyMessage { get; set; }

    /// <summary>Message shown when the list cannot be loaded, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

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

    /// <summary><c>true</c> when the page has receipts.</summary>
    public bool HasRequests => Requests.Count > 0;

    /// <summary><c>true</c> when there is more than one page.</summary>
    public bool HasPages => TotalPages > 1;

    /// <summary>Loads the current page.</summary>
    [RelayCommand]
    private Task LoadAsync(CancellationToken cancellationToken) => LoadPageAsync(Page, cancellationToken);

    /// <summary>Opens the previous page.</summary>
    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private Task PreviousPageAsync() => LoadPageAsync(Page - 1, default);

    /// <summary>Opens the next page.</summary>
    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private Task NextPageAsync() => LoadPageAsync(Page + 1, default);

    /// <summary>Opens a receipt.</summary>
    [RelayCommand]
    private void Open(ReceiptRow row) => navigator.OpenReceipt(row.Receipt.Id);

    private bool CanGoToPreviousPage() => Page > 1;

    private bool CanGoToNextPage() => Page < TotalPages;

    partial void OnOnlyToApproveChanged(bool value) => _ = LoadPageAsync(1, default);

    /// <summary>
    /// Loads a page. A page that no longer exists falls back to the last one.
    /// </summary>
    private async Task LoadPageAsync(int page, CancellationToken cancellationToken)
    {
        var onlyToApprove = OnlyToApprove;
        var result = await apiClient.GetReceiptsAsync(
            new ReceiptQuery(Statuses: ReceiptRow.OpenStatuses, ToApprove: onlyToApprove), page, PageSize, cancellationToken);
        if (cancellationToken.IsCancellationRequested || onlyToApprove != OnlyToApprove)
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
            await LoadPageAsync(System.Math.Max(1, loaded.TotalPages), cancellationToken);
            return;
        }

        Requests = [.. loaded.Items.Select(r => new ReceiptRow(r))];
        Page = page;
        TotalPages = loaded.TotalPages;
        EmptyMessage = HasRequests ? null : onlyToApprove ? "Vous n'avez rien à approuver pour l'instant." : "Tous les reçus ont été émis.";
    }
}
