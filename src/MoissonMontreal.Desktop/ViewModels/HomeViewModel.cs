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
/// Logic of the home page: the figures of the month, what the employee can approve, and the latest donations.
/// </summary>
/// <param name="apiClient">Client used to call the API.</param>
/// <param name="navigator">Opens the other pages.</param>
public partial class HomeViewModel(IApiClient apiClient, INavigator navigator) : ViewModelBase
{
    /// <summary>
    /// Rows shown in each of the two lists.
    /// </summary>
    private const int MaxRows = 4;

    /// <summary>Message shown when the page cannot be loaded, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary><c>true</c> when no price took effect in the last 6 months.</summary>
    [ObservableProperty]
    public partial bool IsPriceListOutdated { get; set; }

    /// <summary>Donations received this month.</summary>
    [ObservableProperty]
    public partial string DonationCount { get; set; } = DisplayText.None;

    /// <summary>Value of the donations received this month.</summary>
    [ObservableProperty]
    public partial string TotalValue { get; set; } = DisplayText.None;

    /// <summary>Weight of the donations received this month.</summary>
    [ObservableProperty]
    public partial string TotalWeight { get; set; } = DisplayText.None;

    /// <summary>Title of the first list, with the number of receipts to approve.</summary>
    [ObservableProperty]
    public partial string ToApproveTitle { get; set; } = "À approuver";

    /// <summary>First receipts the employee can approve.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNothingToApprove))]
    public partial IReadOnlyList<ReceiptRow>? ToApprove { get; set; }

    /// <summary>Latest receipts.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasNoActivity))]
    public partial IReadOnlyList<ReceiptRow>? Recent { get; set; }

    /// <summary><c>true</c> once loaded, when there is nothing to approve.</summary>
    public bool HasNothingToApprove => ToApprove is { Count: 0 };

    /// <summary><c>true</c> once loaded, when there is no donation yet.</summary>
    public bool HasNoActivity => Recent is { Count: 0 };

    /// <summary>
    /// Loads the page.
    /// </summary>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        var dashboard = apiClient.GetDashboardAsync(cancellationToken);
        var toApprove = apiClient.GetReceiptsAsync(new ReceiptQuery(ToApprove: true), 1, MaxRows, cancellationToken);
        var recent = apiClient.GetReceiptsAsync(new ReceiptQuery(), 1, MaxRows, cancellationToken);
        await Task.WhenAll(dashboard, toApprove, recent);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        ErrorMessage = (await dashboard).ErrorMessage ?? (await toApprove).ErrorMessage ?? (await recent).ErrorMessage;
        if ((await dashboard).Value is { } month)
        {
            DonationCount = month.DonationCount.ToString(DisplayText.Culture);
            TotalValue = DisplayText.Money(month.TotalValue);
            TotalWeight = DisplayText.Weight(month.TotalWeightKg);
            IsPriceListOutdated = month.IsPriceGridOutdated;
        }

        if ((await toApprove).Value is { } waiting)
        {
            ToApproveTitle = $"À approuver ({waiting.TotalCount})";
            ToApprove = [.. waiting.Items.Select(r => new ReceiptRow(r))];
        }

        if ((await recent).Value is { } latest)
        {
            Recent = [.. latest.Items.Select(r => new ReceiptRow(r))];
        }
    }

    /// <summary>Opens a receipt to approve it.</summary>
    [RelayCommand]
    private void Review(ReceiptRow row) => navigator.OpenReceipt(row.Receipt.Id);

    /// <summary>Opens the receipts not issued yet.</summary>
    [RelayCommand]
    private void ShowRequests() => navigator.Open(AppTab.Requests);

    /// <summary>Opens the history.</summary>
    [RelayCommand]
    private void ShowHistory() => navigator.Open(AppTab.History);

    /// <summary>Opens the price grid.</summary>
    [RelayCommand]
    private void ShowPrices() => navigator.Open(AppTab.Prices);
}
