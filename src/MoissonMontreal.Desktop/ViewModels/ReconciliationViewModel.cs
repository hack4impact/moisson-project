using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// A catalog item proposed by the API, put in words for the screen.
/// </summary>
/// <param name="Suggestion">Proposal of the API.</param>
/// <param name="Title">Name of the catalog item, how it was found and its score.</param>
/// <param name="Details">Code, unit, category and quality class of the catalog item.</param>
/// <param name="Warning">Why the person should look twice, such as another unit or another size, or null.</param>
public record SuggestionRow(BcItemSuggestionDto Suggestion, string Title, string Details, string? Warning);

/// <summary>
/// Logic of the temporary "To match" tab: lists the Business Central items that imports could not value, shows the
/// catalog items the API proposes for one of them, and saves a mapping only once the person confirms it.
/// </summary>
public partial class ReconciliationViewModel(IApiClient apiClient) : ViewModelBase
{
    [ObservableProperty]
    public partial IReadOnlyList<UnmatchedBcItemDto> Items { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasSelection))]
    [NotifyPropertyChangedFor(nameof(SelectionText))]
    public partial UnmatchedBcItemDto? SelectedItem { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<SuggestionRow> Suggestions { get; set; } = [];

    /// <summary>
    /// Suggestion the person clicked, waiting for the second click that confirms it.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PendingText))]
    [NotifyPropertyChangedFor(nameof(HasPending))]
    public partial SuggestionRow? Pending { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CounterText))]
    public partial int TotalCount { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int Page { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    [NotifyPropertyChangedFor(nameof(HasPages))]
    public partial int TotalPages { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    [ObservableProperty]
    public partial string? SuccessMessage { get; set; }

    [ObservableProperty]
    public partial string? SuggestionsMessage { get; set; }

    /// <summary>
    /// Number of items to match, in words.
    /// </summary>
    public string CounterText => TotalCount switch
    {
        0 => "Aucun article à associer.",
        1 => "1 article à associer",
        _ => $"{TotalCount} articles à associer",
    };

    /// <summary>
    /// Current page and number of pages.
    /// </summary>
    public string PageText => $"Page {Page} sur {Math.Max(TotalPages, 1)}";

    /// <summary>
    /// <c>true</c> when an item to match is selected.
    /// </summary>
    public bool HasSelection => SelectedItem is not null;

    /// <summary>
    /// Details of the selected item.
    /// </summary>
    public string SelectionText => SelectedItem is null
        ? string.Empty
        : $"{SelectedItem.BusinessCentralCode} - {SelectedItem.Description ?? "sans description"} - unité {SelectedItem.Unit ?? "inconnue"} - refusé sur {SelectedItem.Rows} ligne(s)";

    /// <summary>
    /// <c>true</c> when there is more than one page.
    /// </summary>
    public bool HasPages => TotalPages > 1;

    /// <summary><c>true</c> while a match waits for a confirmation.</summary>
    public bool HasPending => Pending is not null;

    /// <summary>
    /// Question that asks to confirm the match.
    /// </summary>
    public string PendingText => Pending is null || SelectedItem is null
        ? string.Empty
        : $"Associer l'article Business Central {SelectedItem.BusinessCentralCode} ({SelectedItem.Description}) à « {Pending.Suggestion.Name} » ? "
          + "Les prochains imports de ce code utiliseront le prix de cet article.";

    [RelayCommand]
    private Task LoadAsync() => LoadPageAsync(Page);

    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private Task PreviousPageAsync() => LoadPageAsync(Page - 1);

    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private Task NextPageAsync() => LoadPageAsync(Page + 1);

    [RelayCommand]
    private void Choose(SuggestionRow row)
    {
        SuccessMessage = null;
        Pending = row;
    }

    [RelayCommand]
    private void Cancel() => Pending = null;

    [RelayCommand]
    private async Task ConfirmAsync()
    {
        if (Pending is null || SelectedItem is null)
        {
            return;
        }

        var code = SelectedItem.BusinessCentralCode;
        var name = Pending.Suggestion.Name;
        var result = await apiClient.ConfirmMappingAsync(code, Pending.Suggestion.CatalogItemId);
        Pending = null;
        if (!result.IsSuccess)
        {
            ErrorMessage = result.StatusCode switch
            {
                System.Net.HttpStatusCode.Conflict => $"Le code {code} a déjà été associé par quelqu'un d'autre. La liste a été rechargée.",
                System.Net.HttpStatusCode.Forbidden => "Votre rôle ne permet pas d'associer des articles.",
                null => "Le serveur est injoignable. Vérifiez votre connexion, puis réessayez.",
                _ => "L'association n'a pas pu être enregistrée. Choisissez un article encore actif dans la grille, puis réessayez.",
            };
            await LoadPageAsync(Page);
            return;
        }

        SuccessMessage = $"Association enregistrée : {code} → {name}. Importez de nouveau le fichier pour évaluer ses lignes.";
        await LoadPageAsync(Page);
    }

    private bool CanGoToPreviousPage() => Page > 1;

    private bool CanGoToNextPage() => Page < TotalPages;

    partial void OnSelectedItemChanged(UnmatchedBcItemDto? value)
    {
        Pending = null;
        Suggestions = [];
        SuggestionsMessage = null;
        if (value is not null)
        {
            _ = LoadSuggestionsAsync(value);
        }
    }

    private async Task LoadPageAsync(int page)
    {
        IsLoading = true;
        ErrorMessage = null;
        var result = await apiClient.GetUnmatchedItemsAsync(Math.Max(page, 1));
        IsLoading = false;
        if (!result.IsSuccess)
        {
            ErrorMessage = result.StatusCode == System.Net.HttpStatusCode.Forbidden
                ? "Votre rôle ne permet pas d'associer des articles."
                : "La liste n'a pas pu être chargée. Vérifiez votre connexion, puis réessayez.";
            return;
        }

        var loaded = result.Value!;
        if (loaded.Items.Count == 0 && loaded.TotalPages > 0 && page > loaded.TotalPages)
        {
            await LoadPageAsync(loaded.TotalPages);
            return;
        }

        Items = loaded.Items;
        Page = loaded.Page;
        TotalPages = loaded.TotalPages;
        TotalCount = loaded.TotalCount;
        SelectedItem = null;
    }

    private async Task LoadSuggestionsAsync(UnmatchedBcItemDto item)
    {
        SuggestionsMessage = "Recherche d'articles semblables…";
        var result = await apiClient.GetSuggestionsAsync(item.BusinessCentralCode, item.Description, item.Unit);
        if (SelectedItem != item)
        {
            return;
        }

        if (!result.IsSuccess)
        {
            SuggestionsMessage = "Les suggestions n'ont pas pu être chargées. Vérifiez votre connexion, puis réessayez.";
            return;
        }

        Suggestions = [.. result.Value!.Select(s => ToRow(s, item))];
        SuggestionsMessage = Suggestions.Count == 0
            ? "Aucun article semblable dans la grille de prix. Ajoutez l'article à la grille, ou vérifiez la description dans Business Central."
            : "Ces articles sont des propositions : rien n'est enregistré tant que vous n'avez pas confirmé.";
    }

    private static SuggestionRow ToRow(BcItemSuggestionDto suggestion, UnmatchedBcItemDto item)
    {
        var warnings = new List<string>();
        if (suggestion.UnitDiffers)
        {
            warnings.Add($"Unité différente : {suggestion.Unit} dans la grille, {item.Unit} dans Business Central.");
        }

        if (suggestion.SizeDiffers)
        {
            warnings.Add("Format différent : les nombres du nom ne sont pas les mêmes (par exemple 1 L et 4 L).");
        }

        return new SuggestionRow(
            suggestion,
            $"{suggestion.Name} ({ImportText.Level(suggestion.Level)}, {suggestion.Score}/100)",
            $"Code {suggestion.BusinessCentralCode} - unité {suggestion.Unit} - catégorie {suggestion.Category} - classe {suggestion.QualityClass ?? "non choisie"}",
            warnings.Count == 0 ? null : string.Join(' ', warnings));
    }
}
