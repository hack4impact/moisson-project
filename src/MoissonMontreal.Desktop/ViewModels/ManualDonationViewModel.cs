using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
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
/// An item of the price grid proposed while typing.
/// </summary>
/// <param name="Item">Item sent by the API.</param>
public record CatalogOption(CatalogItemDto Item)
{
    /// <summary>Text written in the field once the item is chosen.</summary>
    public override string ToString() => Item.Name;
}

/// <summary>
/// A food item being typed.
/// </summary>
/// <param name="page">Page the line belongs to.</param>
public partial class ManualLine(ManualDonationViewModel page) : ObservableObject
{
    /// <summary>Quality classes to choose from.</summary>
    public IReadOnlyList<QualityClassRow> Classes => page.QualityClasses;

    /// <summary>Searches the price grid for the list under the field.</summary>
    public Func<string?, CancellationToken, Task<IEnumerable<object>>> Search => page.SearchItems;

    /// <summary>Item chosen, or null.</summary>
    [ObservableProperty]
    public partial object? Item { get; set; }

    /// <summary>Text typed in the item field.</summary>
    [ObservableProperty]
    public partial string? ItemText { get; set; } = string.Empty;

    /// <summary>Weight in kilograms.</summary>
    [ObservableProperty]
    public partial string Quantity { get; set; } = string.Empty;

    /// <summary>Quality class.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditPercent))]
    public partial QualityClassRow? QualityClass { get; set; }

    /// <summary>Percentage kept.</summary>
    [ObservableProperty]
    public partial string Percent { get; set; } = string.Empty;

    /// <summary><c>true</c> when the class lets the employee choose the percentage.</summary>
    public bool CanEditPercent => QualityClass is { } row && row.Class.MinPercentage != row.Class.MaxPercentage;

    partial void OnItemChanged(object? value)
    {
        if (value is CatalogOption { Item.QualityClass: { } code } && QualityClass is null)
        {
            QualityClass = Classes.FirstOrDefault(c => c.Class.Code == code);
        }
    }

    partial void OnQualityClassChanged(QualityClassRow? value) =>
        Percent = value?.Class.Percentage.ToString("0.##", DisplayText.Culture) ?? string.Empty;
}

/// <summary>
/// Logic of a donation typed by hand, for food that is not in Business Central.
/// </summary>
/// <param name="apiClient">Client used to call the API.</param>
/// <param name="openReceipt">Opens the receipt prepared.</param>
public partial class ManualDonationViewModel(IApiClient apiClient, Action<Guid> openReceipt) : ViewModelBase
{
    /// <summary>
    /// Items proposed at most under a field.
    /// </summary>
    private const int MaxProposals = 20;

    /// <summary>
    /// Items of the price grid.
    /// </summary>
    private IReadOnlyList<CatalogItemDto> _items = [];

    /// <summary>Donor of the donation.</summary>
    public DonorPicker DonorPicker { get; } = new(apiClient);

    /// <summary>Day the food was received.</summary>
    [ObservableProperty]
    public partial DateTime? DonationDate { get; set; } = DateTime.Today;

    /// <summary>Food items typed.</summary>
    public ObservableCollection<ManualLine> Lines { get; } = [];

    /// <summary>Quality classes.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QualityClassRow> QualityClasses { get; set; } = [];

    /// <summary>What went wrong, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary><c>true</c> while a request is in progress.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// Finds the items whose name or code has the text typed.
    /// </summary>
    public Func<string?, CancellationToken, Task<IEnumerable<object>>> SearchItems => (text, _) => Task.FromResult<IEnumerable<object>>(
        [.. _items
            .Where(item => DisplayText.Contains(item.Name, (text ?? string.Empty).Trim()) || DisplayText.Contains(item.BusinessCentralCode, (text ?? string.Empty).Trim()))
            .Take(MaxProposals)
            .Select(item => new CatalogOption(item))]);

    /// <summary>Loads the price grid and the quality classes once.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        if (Lines.Count > 0)
        {
            return;
        }

        var items = await apiClient.GetCatalogItemsAsync();
        var classes = await apiClient.GetQualityClassesAsync();
        ErrorMessage = items.ErrorMessage ?? classes.ErrorMessage;
        if (items.Value is null || classes.Value is null)
        {
            return;
        }

        _items = items.Value;
        QualityClasses = [.. classes.Value.Select(c => new QualityClassRow(c))];
        AddLine();
    }

    /// <summary>Adds an empty line.</summary>
    [RelayCommand]
    private void AddLine() => Lines.Add(new ManualLine(this));

    /// <summary>Deletes a line. There is always at least one.</summary>
    [RelayCommand]
    private void RemoveLine(ManualLine line)
    {
        Lines.Remove(line);
        if (Lines.Count == 0)
        {
            AddLine();
        }
    }

    /// <summary>Saves the donation, then opens its receipt.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task SaveAsync()
    {
        ErrorMessage = null;
        if (DonorPicker.Donor is not { } donor)
        {
            ErrorMessage = "Choisissez le donateur dans la liste.";
            return;
        }

        if (DonationDate is not { } date)
        {
            ErrorMessage = "Choisissez la date de réception du don.";
            return;
        }

        List<ManualDonationLineRequest> lines = [];
        for (var i = 0; i < Lines.Count; i++)
        {
            var line = Lines[i];
            var percent = 0m;
            var problem = line.Item is not CatalogOption ? "choisissez l'article dans la liste"
                : !DisplayText.TryReadNumber(line.Quantity, out var quantity) || quantity <= 0 ? "entrez un poids plus grand que 0, comme 12,5"
                : line.QualityClass is null ? "choisissez la classe de qualité"
                : !DisplayText.TryReadNumber(line.Percent, out percent) ? "entrez le pourcentage"
                : null;
            if (problem is not null)
            {
                ErrorMessage = $"Ligne {i + 1} : {problem}.";
                return;
            }

            DisplayText.TryReadNumber(line.Quantity, out quantity);
            lines.Add(new ManualDonationLineRequest(((CatalogOption)line.Item!).Item.Id, quantity, line.QualityClass!.Class.Code, percent));
        }

        IsBusy = true;
        var saved = await apiClient.CreateManualDonationAsync(new ManualDonationRequest(donor.Id, DateOnly.FromDateTime(date), lines));
        IsBusy = false;
        ErrorMessage = saved.ErrorMessage;
        if (saved.Value is { } receipt)
        {
            openReceipt(receipt.ReceiptId);
        }
    }

    private bool IsIdle() => !IsBusy;
}
