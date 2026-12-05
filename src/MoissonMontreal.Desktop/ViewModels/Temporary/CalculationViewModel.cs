using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels.Temporary;

/// <summary>
/// A choice of the donor or import filter. A null id means no filter.
/// </summary>
public record FilterOption(Guid? Id, string Label);

/// <summary>
/// An imported line put in words for the table.
/// </summary>
public record LineRow(
    DonationLineDto Line,
    string Donor,
    string Item,
    string Quantity,
    string UnitPrice,
    string QualityClass,
    string Percent,
    string Value);

/// <summary>
/// A donor total put in words.
/// </summary>
public record DonorTotalRow(string Donor, string Lines, string Total);

/// <summary>
/// Logic of the temporary calculation screen: shows the imported lines, the totals per donor and the grand total,
/// and the formula of a chosen line with its real numbers. Every number comes from the API; this screen only formats them.
/// </summary>
public partial class CalculationViewModel(IApiClient apiClient) : ViewModelBase
{
    private static readonly FilterOption AllDonors = new(null, "Tous les donateurs");

    private static readonly FilterOption AllImports = new(null, "Tous les imports");

    [ObservableProperty]
    public partial IReadOnlyList<FilterOption> DonorOptions { get; set; } = [AllDonors];

    [ObservableProperty]
    public partial IReadOnlyList<FilterOption> ImportOptions { get; set; } = [AllImports];

    [ObservableProperty]
    public partial FilterOption SelectedDonor { get; set; } = AllDonors;

    [ObservableProperty]
    public partial FilterOption SelectedImport { get; set; } = AllImports;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLines))]
    public partial IReadOnlyList<LineRow> Lines { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Formula))]
    [NotifyPropertyChangedFor(nameof(FormulaDetails))]
    [NotifyPropertyChangedFor(nameof(HasSelectedLine))]
    public partial LineRow? SelectedLine { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<DonorTotalRow> DonorTotals { get; set; } = [];

    [ObservableProperty]
    public partial string GrandTotal { get; set; } = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int Page { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText))]
    [NotifyCanExecuteChangedFor(nameof(NextPageCommand))]
    public partial int TotalPages { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PageText))]
    public partial int TotalCount { get; set; }

    [ObservableProperty]
    public partial bool IsLoading { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    public bool HasLines => Lines.Count > 0;

    public bool HasSelectedLine => SelectedLine is not null;

    public string PageText => $"Page {Page} sur {Math.Max(TotalPages, 1)} · {TotalCount} ligne(s)";

    /// <summary>
    /// The calculation of the chosen line with its real numbers, such as 48 KG × 12,50 $ × 100 % = 600,00 $.
    /// </summary>
    public string Formula => SelectedLine is not { Line: var line }
        ? string.Empty
        : $"{FrenchText.Number(line.Quantity)} {line.Unit} × {FrenchText.Money(line.UnitPrice)} × {FrenchText.Percent(line.QualityPercent)} = {FrenchText.Money(line.Value)}";

    public string FormulaDetails => SelectedLine is not { Line: var line }
        ? string.Empty
        : $"Quantité × prix d'une unité × pourcentage de la classe {line.QualityClass}, arrondi au cent (0,005 $ est arrondi vers le haut). "
          + $"Prix de « {line.CatalogItemName ?? line.Name} » en vigueur depuis le {FrenchText.Date(line.PriceEffectiveDate)}, "
          + $"figé à l'import du bon {line.DocumentNumber} (don du {FrenchText.Date(line.DonationDate)}).";

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsLoading = true;
        ErrorMessage = null;
        var donors = await apiClient.GetDonationTotalsAsync(null, null);
        var imports = await apiClient.GetDonationImportsAsync(1);
        if (!donors.IsSuccess || !imports.IsSuccess)
        {
            IsLoading = false;
            ErrorMessage = donors.StatusCode == System.Net.HttpStatusCode.Forbidden || imports.StatusCode == System.Net.HttpStatusCode.Forbidden
                ? "Votre rôle ne permet pas de voir les dons importés."
                : "Les dons n'ont pas pu être chargés. Vérifiez votre connexion, puis réessayez.";
            return;
        }

        DonorOptions = [AllDonors, .. donors.Value!.Donors.Select(d => new FilterOption(d.DonorId, d.DonorName))];
        ImportOptions =
        [
            AllImports,
            .. imports.Value!.Items.Select(i => new FilterOption(i.Id, $"{i.DocumentNumber} · {i.DonorName ?? i.DonorCode} · {FrenchText.Date(i.DonationDate)}")),
        ];
        SelectedDonor = DonorOptions.FirstOrDefault(o => o.Id == SelectedDonor.Id) ?? AllDonors;
        SelectedImport = ImportOptions.FirstOrDefault(o => o.Id == SelectedImport.Id) ?? AllImports;
        await LoadPageAsync(1);
    }

    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private Task PreviousPageAsync() => LoadPageAsync(Page - 1);

    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private Task NextPageAsync() => LoadPageAsync(Page + 1);

    private bool CanGoToPreviousPage() => Page > 1;

    private bool CanGoToNextPage() => Page < TotalPages;

    partial void OnSelectedDonorChanged(FilterOption value) => _ = LoadPageAsync(1);

    partial void OnSelectedImportChanged(FilterOption value) => _ = LoadPageAsync(1);

    private async Task LoadPageAsync(int page)
    {
        IsLoading = true;
        ErrorMessage = null;
        var donorId = SelectedDonor?.Id;
        var importId = SelectedImport?.Id;
        var lines = await apiClient.GetDonationLinesAsync(donorId, importId, Math.Max(page, 1));
        var totals = await apiClient.GetDonationTotalsAsync(donorId, importId);
        if (donorId != SelectedDonor?.Id || importId != SelectedImport?.Id)
        {
            return;
        }

        IsLoading = false;
        if (!lines.IsSuccess || !totals.IsSuccess)
        {
            ErrorMessage = "Les dons n'ont pas pu être chargés. Vérifiez votre connexion, puis réessayez.";
            return;
        }

        Lines = [.. lines.Value!.Items.Select(ToRow)];
        Page = lines.Value.Page;
        TotalPages = lines.Value.TotalPages;
        TotalCount = lines.Value.TotalCount;
        SelectedLine = null;
        DonorTotals = [.. totals.Value!.Donors.Select(d => new DonorTotalRow(d.DonorName, $"{d.LineCount} ligne(s)", FrenchText.Money(d.Total)))];
        GrandTotal = $"Grand total : {FrenchText.Money(totals.Value.GrandTotal)} ({totals.Value.LineCount} ligne(s))";
    }

    private static LineRow ToRow(DonationLineDto line) => new(
        line,
        line.DonorName,
        line.BusinessCentralCode is null ? line.Name : $"{line.BusinessCentralCode} · {line.Name}",
        $"{FrenchText.Number(line.Quantity)} {line.Unit}",
        FrenchText.Money(line.UnitPrice),
        line.QualityClass,
        FrenchText.Percent(line.QualityPercent),
        FrenchText.Money(line.Value));
}
