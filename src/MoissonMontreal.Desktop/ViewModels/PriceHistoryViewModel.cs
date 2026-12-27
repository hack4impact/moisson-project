using System;
using System.Collections.Generic;
using System.Globalization;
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
/// One price of an item, with the period it applies to.
/// </summary>
/// <param name="Id">Identifier of the price.</param>
/// <param name="Price">Price per kilogram.</param>
/// <param name="From">First day of the price.</param>
/// <param name="To">Last day of the price, or null when no price follows.</param>
/// <param name="Previous">Price before this one, or null for the first price.</param>
/// <param name="IsCurrent"><c>true</c> for the price in effect today.</param>
/// <param name="IsFuture"><c>true</c> for a price that starts after today.</param>
/// <param name="Source">Where the price comes from, or null.</param>
/// <param name="CreatedBy">Employee who entered the price, or null.</param>
public record PricePeriod(Guid Id, decimal Price, DateOnly From, DateOnly? To, decimal? Previous, bool IsCurrent, bool IsFuture, string? Source, string? CreatedBy)
{
    /// <summary><c>true</c> for a price that no longer applies.</summary>
    public bool IsPast => !IsCurrent && !IsFuture;

    /// <summary>Status as shown on the badge.</summary>
    public string StatusText => IsCurrent ? "En vigueur" : IsFuture ? "À venir" : "Ancien";

    /// <summary>Price as shown in the table.</summary>
    public string SourceText => string.Join(" - ", new[] { Source, CreatedBy }.Where(text => !string.IsNullOrWhiteSpace(text)));

    /// <summary>
    /// Price as shown in the table.
    /// </summary>
    public string PriceText => DisplayText.UnitPrice(Price);

    /// <summary>Price as shown on the tile.</summary>
    public string PerKgText => $"{PriceText}/kg";

    /// <summary>First day as shown in the table.</summary>
    public string FromText => DisplayText.Date(From);

    /// <summary>Last day as shown in the table.</summary>
    public string ToText => To is { } day ? DisplayText.Date(day) : DisplayText.None;

    /// <summary>Change from the price before.</summary>
    public string ChangeText => Previous is { } before ? DisplayText.Change(before, Price) : DisplayText.None;

    /// <summary>Period as shown on the tile.</summary>
    public string PeriodText => (IsCurrent ? "En vigueur - " : IsFuture ? "À venir - " : string.Empty)
        + (To is null ? $"dès le {FromText}" : $"{FromText} → {ToText}");
}

/// <summary>
/// Logic of the price history page of an item, with the form that adds a price.
/// </summary>
public partial class PriceHistoryViewModel : ViewModelBase
{
    /// <summary>
    /// Client used to read the prices.
    /// </summary>
    private readonly IApiClient _apiClient;

    /// <summary>
    /// Gives the quality classes, and tells whether the data is made up.
    /// </summary>
    private readonly UserAccess _access;

    /// <summary>
    /// Goes back to the price grid.
    /// </summary>
    private readonly Action _back;

    /// <summary>
    /// Creates the price history page.
    /// </summary>
    /// <param name="apiClient">Client used to read the prices.</param>
    /// <param name="access">What the employee can do.</param>
    /// <param name="item">Item whose prices are shown.</param>
    /// <param name="back">Goes back to the price grid.</param>
    public PriceHistoryViewModel(IApiClient apiClient, UserAccess access, CatalogItemDto item, Action back)
    {
        _apiClient = apiClient;
        _access = access;
        _back = back;
        Item = item;
    }

    /// <summary>
    /// Item whose prices are shown.
    /// </summary>
    public CatalogItemDto Item { get; }

    /// <summary>
    /// Title of the page.
    /// </summary>
    public string Title => $"Historique des prix - {Item.Name}";

    /// <summary>
    /// Line under the title.
    /// </summary>
    public string Subtitle => $"{Item.Category} - Chaque don est calculé avec le prix en vigueur à sa date de réception.";

    /// <summary>
    /// <c>true</c> when the form can be opened. The API has no route to add a price yet, so only the demonstration offers it.
    /// </summary>
    public bool CanAddPrice => _access.CanManagePrices;

    /// <summary>
    /// Prices, latest first.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPeriods))]
    [NotifyPropertyChangedFor(nameof(Timeline))]
    public partial IReadOnlyList<PricePeriod> Periods { get; set; } = [];

    /// <summary>
    /// Last four prices, oldest first, shown as tiles.
    /// </summary>
    public IReadOnlyList<PricePeriod> Timeline => Periods.Take(4).Reverse().ToList();

    /// <summary>
    /// <c>true</c> when the item has at least one price.
    /// </summary>
    public bool HasPeriods => Periods.Count > 0;

    /// <summary>
    /// Price in effect for each quality class, or null when the percentages are not known.
    /// </summary>
    [ObservableProperty]
    public partial string? ClassPrices { get; set; }

    /// <summary>
    /// Why the prices could not be read, or that there is none. Null otherwise.
    /// </summary>
    [ObservableProperty]
    public partial string? Message { get; set; }

    /// <summary>
    /// Result of the form, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }

    /// <summary>
    /// <c>true</c> while the form is open.
    /// </summary>
    [ObservableProperty]
    public partial bool IsAdding { get; set; }

    /// <summary>
    /// Price typed in the form.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewPriceSummary))]
    public partial string NewPrice { get; set; } = string.Empty;

    /// <summary>
    /// First day of the new price.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(NewPriceSummary))]
    public partial DateTime? NewDate { get; set; }

    /// <summary>
    /// Where the new price comes from.
    /// </summary>
    [ObservableProperty]
    public partial string NewSource { get; set; } = string.Empty;

    /// <summary>
    /// Message under the price field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? NewPriceError { get; set; }

    /// <summary>
    /// Compares the new price with the one in effect.
    /// </summary>
    public string NewPriceSummary
    {
        get
        {
            var current = Periods.FirstOrDefault(p => p.IsCurrent);
            if (current is null || !TryReadPrice(out var price))
            {
                return "Entrez un prix pour voir la différence avec le prix actuel.";
            }

            var summary = $"Prix actuel {current.PerKgText} → {DisplayText.UnitPrice(price)}/kg ({DisplayText.Change(current.Price, price)})";
            return NewDate is { } date
                ? $"{summary}\nLes dons reçus avant le {DisplayText.Date(DateOnly.FromDateTime(date))} gardent leur prix."
                : summary;
        }
    }

    /// <summary>
    /// Reads the prices.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        Message = null;
        var history = await _apiClient.GetPriceHistoryAsync(Item.Id, cancellationToken);
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        if (!history.IsSuccess)
        {
            Message = history.ErrorMessage;
            return;
        }

        Periods = ToPeriods(history.Value!.Prices, DateOnly.FromDateTime(DateTime.Today));
        Message = HasPeriods ? null : "Cet article n'a pas encore de prix.";
        var classes = (await _apiClient.GetQualityClassesAsync(cancellationToken)).Value?.Select(c => new QualityClassRow(c)).ToList();
        ClassPrices = classes is { Count: > 0 } && Periods.FirstOrDefault(p => p.IsCurrent) is { } current
            ? "Prix actuel selon la classe de qualité : " + string.Join(
                " - ", classes.Select(c => $"{c.Class.Code} {DisplayText.Money(Math.Round(current.Price * c.Class.Percentage / 100, 2, MidpointRounding.AwayFromZero))} ({c.PercentText})"))
            : null;
    }

    /// <summary>
    /// Goes back to the price grid.
    /// </summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>
    /// Opens the form with empty fields.
    /// </summary>
    [RelayCommand]
    private void Add()
    {
        Notice = null;
        NewPrice = string.Empty;
        NewPriceError = null;
        NewSource = string.Empty;
        NewDate = DateTime.Today.AddDays(1);
        IsAdding = true;
    }

    /// <summary>
    /// Closes the form.
    /// </summary>
    [RelayCommand]
    private void CancelAdd() => IsAdding = false;

    /// <summary>
    /// Checks the form, then says that nothing was saved, as the API has no route to add a price yet.
    /// </summary>
    [RelayCommand]
    private async Task SavePriceAsync()
    {
        if (!TryReadPrice(out var price))
        {
            NewPriceError = "Entrez un prix plus grand que 0, comme 1,95.";
            return;
        }

        if (NewDate is not { } date)
        {
            NewPriceError = "Choisissez la date d'entrée en vigueur.";
            return;
        }

        var saved = await _apiClient.AddPriceAsync(Item.Id, new PriceRequest(price, DateOnly.FromDateTime(date), NewSource));
        NewPriceError = saved.ErrorMessage;
        if (saved.IsSuccess)
        {
            IsAdding = false;
            await LoadAsync(default);
            Notice = "Le prix a été ajouté. Les dons déjà calculés gardent leur prix.";
        }
    }

    /// <summary>
    /// Price the employee wants to delete, or null.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsDeleting))]
    [NotifyPropertyChangedFor(nameof(DeleteText))]
    public partial PricePeriod? Deleting { get; set; }

    /// <summary>
    /// <c>true</c> while the employee confirms that a price is deleted.
    /// </summary>
    public bool IsDeleting => Deleting is not null;

    /// <summary>
    /// What the deletion does.
    /// </summary>
    public string DeleteText => Deleting is null
        ? string.Empty
        : $"Le prix de {Deleting.PerKgText} du {Deleting.FromText} sera supprimé. Les dons déjà calculés gardent leur prix.";

    /// <summary>
    /// What went wrong with the deletion, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? DeleteError { get; set; }

    /// <summary>
    /// Asks to confirm that a price is deleted.
    /// </summary>
    [RelayCommand]
    private void AskDelete(PricePeriod period)
    {
        Notice = null;
        DeleteError = null;
        Deleting = period;
    }

    /// <summary>
    /// Closes the confirmation.
    /// </summary>
    [RelayCommand]
    private void CancelDelete() => Deleting = null;

    /// <summary>
    /// Deletes the price.
    /// </summary>
    [RelayCommand]
    private async Task DeletePriceAsync()
    {
        if (Deleting is not { } period)
        {
            return;
        }

        var deleted = await _apiClient.DeletePriceAsync(Item.Id, period.Id);
        DeleteError = deleted.ErrorMessage;
        if (deleted.IsSuccess)
        {
            Deleting = null;
            await LoadAsync(default);
            Notice = "Le prix a été supprimé.";
        }
    }

    /// <summary>
    /// Reads the price typed, with a comma or a point.
    /// </summary>
    /// <param name="price">Price read.</param>
    /// <returns><c>true</c> when the price is a number above zero.</returns>
    private bool TryReadPrice(out decimal price) =>
        decimal.TryParse(NewPrice.Trim().Replace(',', '.'), NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out price)
        && price > 0;

    /// <summary>
    /// Gives each price its last day, its status and the price before it.
    /// </summary>
    /// <param name="prices">Prices of the item.</param>
    /// <param name="today">Day the price in effect is chosen for.</param>
    /// <returns>The periods, latest first.</returns>
    private static List<PricePeriod> ToPeriods(IEnumerable<PriceDto> prices, DateOnly today)
    {
        var ordered = prices.OrderBy(p => p.EffectiveDate).ToList();
        var current = ordered.FindLastIndex(p => p.EffectiveDate <= today);
        return ordered
            .Select((p, i) => new PricePeriod(
                p.Id,
                p.UnitPrice,
                p.EffectiveDate,
                i + 1 < ordered.Count ? ordered[i + 1].EffectiveDate.AddDays(-1) : null,
                i > 0 ? ordered[i - 1].UnitPrice : null,
                i == current,
                i > current,
                p.Source,
                p.CreatedBy))
            .Reverse()
            .ToList();
    }
}
