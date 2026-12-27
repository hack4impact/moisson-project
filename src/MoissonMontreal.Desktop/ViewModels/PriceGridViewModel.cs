using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// One item of the price grid. Its prices are read after the item is shown.
/// </summary>
/// <param name="item">Item of the price grid.</param>
public partial class PriceRow(CatalogItemDto item) : ObservableObject
{
    /// <summary>
    /// Item of the price grid.
    /// </summary>
    public CatalogItemDto Item { get; } = item;

    /// <summary>
    /// Letter of the quality class, or a dash until someone picks it.
    /// </summary>
    public string QualityText => Item.QualityClass ?? DisplayText.None;

    /// <summary>
    /// Price in effect today.
    /// </summary>
    [ObservableProperty]
    public partial string PriceText { get; set; } = "…";

    /// <summary>
    /// First day of the price in effect.
    /// </summary>
    [ObservableProperty]
    public partial string SinceText { get; set; } = string.Empty;

    /// <summary>
    /// Price planned after the one in effect, or a dash.
    /// </summary>
    [ObservableProperty]
    public partial string NextText { get; set; } = string.Empty;

    /// <summary>
    /// <c>true</c> when a price is planned.
    /// </summary>
    [ObservableProperty]
    public partial bool HasNext { get; set; }

    /// <summary>
    /// <c>true</c> once the prices were asked for.
    /// </summary>
    public bool IsRequested { get; set; }

    /// <summary>
    /// Shows the prices of the item.
    /// </summary>
    /// <param name="history">Prices of the item, or null when they could not be read.</param>
    /// <param name="today">Day the price in effect is chosen for.</param>
    public void Show(PriceHistoryDto? history, DateOnly today)
    {
        var current = history?.Prices.Where(p => p.EffectiveDate <= today).MaxBy(p => p.EffectiveDate);
        var next = history?.Prices.Where(p => p.EffectiveDate > today).MinBy(p => p.EffectiveDate);
        PriceText = history is null ? "Indisponible" : current is null ? DisplayText.None : DisplayText.Money(current.UnitPrice);
        SinceText = current is null ? DisplayText.None : DisplayText.Date(current.EffectiveDate);
        HasNext = next is not null;
        NextText = next is null ? DisplayText.None : $"{DisplayText.Money(next.UnitPrice)} le {DisplayText.Date(next.EffectiveDate)}";
    }
}

/// <summary>
/// Logic of the price grid page: searches the items and shows their price in effect.
/// </summary>
public partial class PriceGridViewModel : ViewModelBase
{
    /// <summary>
    /// Items shown on one page. The prices are read for these items only.
    /// </summary>
    public const int PageSize = 15;

    /// <summary>
    /// First choice of the category filter.
    /// </summary>
    private const string AllCategories = "Toutes les catégories";

    /// <summary>
    /// Client used to read the price grid.
    /// </summary>
    private readonly IApiClient _apiClient;

    /// <summary>
    /// Gives the quality classes.
    /// </summary>
    private readonly IDonationData _data;

    /// <summary>
    /// Opens the price history of an item.
    /// </summary>
    private readonly Action<CatalogItemDto> _openHistory;

    /// <summary>
    /// Every item, before the filters.
    /// </summary>
    private List<PriceRow> _all = [];

    /// <summary>
    /// Creates the price grid page.
    /// </summary>
    /// <param name="apiClient">Client used to read the price grid.</param>
    /// <param name="data">Gives the quality classes.</param>
    /// <param name="openHistory">Opens the price history of an item.</param>
    public PriceGridViewModel(IApiClient apiClient, IDonationData data, Action<CatalogItemDto> openHistory)
    {
        _apiClient = apiClient;
        _data = data;
        _openHistory = openHistory;
    }

    /// <summary>
    /// Words typed in the search field.
    /// </summary>
    [ObservableProperty]
    public partial string SearchText { get; set; } = string.Empty;

    /// <summary>
    /// Choices of the category filter.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Categories { get; set; } = [AllCategories];

    /// <summary>
    /// Selected category.
    /// </summary>
    [ObservableProperty]
    public partial string? SelectedCategory { get; set; } = AllCategories;

    /// <summary>
    /// Items of the current page.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRows))]
    public partial IReadOnlyList<PriceRow> Rows { get; set; } = [];

    /// <summary>
    /// Quality classes, empty while the server cannot give them.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasQualityClasses))]
    public partial IReadOnlyList<QualityClassInfo> QualityClasses { get; set; } = [];

    /// <summary>
    /// Number of the current page, starting at 1.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int Page { get; set; } = 1;

    /// <summary>
    /// Number of pages.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPages))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int TotalPages { get; set; }

    /// <summary>
    /// Number of items in the grid.
    /// </summary>
    [ObservableProperty]
    public partial string ItemCount { get; set; } = DisplayText.None;

    /// <summary>
    /// Number of categories in the grid.
    /// </summary>
    [ObservableProperty]
    public partial string CategoryCount { get; set; } = DisplayText.None;

    /// <summary>
    /// Number of items without a quality class.
    /// </summary>
    [ObservableProperty]
    public partial string UnclassifiedCount { get; set; } = DisplayText.None;

    /// <summary>
    /// <c>true</c> while the items are being read.
    /// </summary>
    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    /// <summary>
    /// Why the grid could not be read, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary>
    /// Why the list is empty, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? EmptyMessage { get; set; }

    /// <summary>
    /// <c>true</c> when the page has items.
    /// </summary>
    public bool HasRows => Rows.Count > 0;

    /// <summary>
    /// <c>true</c> when there is more than one page.
    /// </summary>
    public bool HasPages => TotalPages > 1;

    /// <summary>
    /// <c>true</c> when the percentages of the quality classes are known.
    /// </summary>
    public bool HasQualityClasses => QualityClasses.Count > 0;

    /// <summary>
    /// Reads the items of the grid.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        IsLoading = true;
        ErrorMessage = null;
        var items = await _apiClient.GetCatalogItemsAsync(cancellationToken);
        IsLoading = false;
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (!items.IsSuccess)
        {
            ErrorMessage = items.ErrorMessage;
            return;
        }

        QualityClasses = (await _data.GetOverviewAsync(cancellationToken))?.QualityClasses ?? [];
        _all = items.Value!.Select(item => new PriceRow(item)).ToList();
        var categories = items.Value!.Select(item => item.Category).Distinct().Order(StringComparer.Create(DisplayText.Culture, true)).ToList();
        ItemCount = _all.Count.ToString(DisplayText.Culture);
        CategoryCount = categories.Count.ToString(DisplayText.Culture);
        UnclassifiedCount = _all.Count(row => row.Item.QualityClass is null).ToString(DisplayText.Culture);

        var selected = SelectedCategory;
        Categories = [AllCategories, .. categories];
        SelectedCategory = selected is not null && Categories.Contains(selected) ? selected : AllCategories;
        await ShowPageAsync(Page);
    }

    /// <summary>
    /// Shows the previous page.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private Task PreviousPageAsync() => ShowPageAsync(Page - 1);

    /// <summary>
    /// Shows the next page.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private Task NextPageAsync() => ShowPageAsync(Page + 1);

    /// <summary>
    /// Opens the price history of an item.
    /// </summary>
    /// <param name="row">Item to open.</param>
    [RelayCommand]
    private void ShowHistory(PriceRow row) => _openHistory(row.Item);

    /// <summary>
    /// Tells whether there is a page before the current one.
    /// </summary>
    private bool CanGoToPreviousPage() => Page > 1;

    /// <summary>
    /// Tells whether there is a page after the current one.
    /// </summary>
    private bool CanGoToNextPage() => Page < TotalPages;

    /// <summary>
    /// Filters again after a change of the search.
    /// </summary>
    /// <param name="value">New search.</param>
    partial void OnSearchTextChanged(string value) => _ = ShowPageAsync(1);

    /// <summary>
    /// Filters again after a change of the category.
    /// </summary>
    /// <param name="value">New category.</param>
    partial void OnSelectedCategoryChanged(string? value) => _ = ShowPageAsync(1);

    /// <summary>
    /// Shows one page of the items that match the filters, then reads the prices it does not have yet.
    /// </summary>
    /// <param name="page">Number of the page.</param>
    private async Task ShowPageAsync(int page)
    {
        var search = SearchText.Trim();
        var matches = _all
            .Where(row => SelectedCategory is null or AllCategories || row.Item.Category == SelectedCategory)
            .Where(row => DisplayText.Contains(row.Item.Name, search) || DisplayText.Contains(row.Item.BusinessCentralCode, search))
            .ToList();
        TotalPages = (matches.Count + PageSize - 1) / PageSize;
        Page = Math.Clamp(page, 1, Math.Max(1, TotalPages));
        Rows = matches.Skip((Page - 1) * PageSize).Take(PageSize).ToList();
        EmptyMessage = matches.Count > 0 || IsLoading || ErrorMessage is not null
            ? null
            : _all.Count == 0 ? "La grille de prix est vide." : "Aucun article ne correspond à cette recherche.";

        var today = DateOnly.FromDateTime(DateTime.Today);
        await Task.WhenAll(Rows.Where(row => !row.IsRequested).Select(async row =>
        {
            row.IsRequested = true;
            row.Show((await _apiClient.GetPriceHistoryAsync(row.Item.Id)).Value, today);
        }));
    }
}
