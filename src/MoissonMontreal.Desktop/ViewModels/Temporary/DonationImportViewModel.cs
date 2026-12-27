using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels.Temporary;

/// <summary>
/// Logic of the temporary import screen: sends a Business Central export to the API and shows the report in French.
/// Every check and every calculation is done by the API.
/// </summary>
public partial class DonationImportViewModel(IApiClient apiClient) : ViewModelBase
{
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileName))]
    public partial string? FilePath { get; set; }

    [ObservableProperty]
    public partial string DonorCode { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string DocumentNumber { get; set; } = string.Empty;

    [ObservableProperty]
    public partial DateTimeOffset? DonationDate { get; set; } = DateTimeOffset.Now.Date;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportAnywayCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// What is happening, such as the import in progress or its result.
    /// </summary>
    [ObservableProperty]
    public partial string? Status { get; set; }

    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary>
    /// Shown when the same file was already imported, with the Import anyway button.
    /// </summary>
    [ObservableProperty]
    public partial string? DuplicateWarning { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    public partial DonationImportReport? Report { get; set; }

    /// <summary>
    /// Summary of the report, one line per fact.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> Summary { get; set; } = [];

    [ObservableProperty]
    public partial string? UnmappedItemsText { get; set; }

    [ObservableProperty]
    public partial string? UnknownDonorsText { get; set; }

    /// <summary>
    /// Rejected rows of the current page, with their row number and a message in French.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    public partial IReadOnlyList<string> Errors { get; set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorsPageText))]
    [NotifyCanExecuteChangedFor(nameof(PreviousErrorsCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextErrorsCommand))]
    public partial int ErrorsPage { get; set; } = 1;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorsPageText))]
    [NotifyCanExecuteChangedFor(nameof(NextErrorsCommand))]
    public partial int ErrorsTotalPages { get; set; }

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ErrorsPageText))]
    public partial int ErrorsTotalCount { get; set; }

    public string FileName => FilePath is null ? "Aucun fichier choisi" : Path.GetFileName(FilePath);

    public bool HasReport => Report is not null;

    public bool HasErrors => Errors.Count > 0;

    public string ErrorsPageText => $"Page {ErrorsPage} sur {Math.Max(ErrorsTotalPages, 1)} · {ErrorsTotalCount} ligne(s) refusée(s)";

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ImportAsync() => SendAsync(confirmDuplicate: false);

    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ImportAnywayAsync() => SendAsync(confirmDuplicate: true);

    [RelayCommand(CanExecute = nameof(CanGoToPreviousErrors))]
    private Task PreviousErrorsAsync() => LoadErrorsAsync(ErrorsPage - 1);

    [RelayCommand(CanExecute = nameof(CanGoToNextErrors))]
    private Task NextErrorsAsync() => LoadErrorsAsync(ErrorsPage + 1);

    private bool IsIdle() => !IsBusy;

    private bool CanGoToPreviousErrors() => ErrorsPage > 1;

    private bool CanGoToNextErrors() => ErrorsPage < ErrorsTotalPages;

    private async Task SendAsync(bool confirmDuplicate)
    {
        ErrorMessage = MissingField();
        DuplicateWarning = null;
        if (ErrorMessage is not null)
        {
            return;
        }

        IsBusy = true;
        Status = "Envoi du fichier et import en cours…";
        Report = null;
        Summary = [];
        Errors = [];
        UnmappedItemsText = null;
        UnknownDonorsText = null;

        var result = await apiClient.ImportDonationsAsync(
            FilePath!, DonorCode.Trim(), DocumentNumber.Trim(), DateOnly.FromDateTime(DonationDate!.Value.Date), confirmDuplicate);
        IsBusy = false;

        switch (result.Outcome)
        {
            case DonationImportOutcome.Imported:
                ShowReport(result.Report!);
                await LoadErrorsAsync(1);
                break;
            case DonationImportOutcome.AlreadyImported:
                Status = null;
                DuplicateWarning =
                    $"Ce fichier a déjà été importé le {FrenchText.DateTime(result.PreviousImportedAt!.Value)} par {result.PreviousImportedBy}. "
                    + "Si vous l'importez quand même, les lignes déjà importées seront ignorées : aucun don ne sera compté deux fois.";
                break;
            default:
                Status = null;
                ErrorMessage = FrenchText.FileProblem(result.Problem, result.StatusCode);
                break;
        }
    }

    private string? MissingField()
    {
        if (FilePath is null)
        {
            return "Choisissez d'abord le fichier .xlsx exporté de Business Central.";
        }

        if (string.IsNullOrWhiteSpace(DonorCode))
        {
            return "Entrez le code Business Central du donateur.";
        }

        if (string.IsNullOrWhiteSpace(DocumentNumber))
        {
            return "Entrez le numéro du bon de commande, par exemple COMA-000295.";
        }

        return DonationDate is null ? "Choisissez la date du don." : null;
    }

    private void ShowReport(DonationImportReport report)
    {
        var import = report.Import;
        Report = report;
        Status = FrenchText.Status(import.Status);
        Summary =
        [
            $"Fichier : {import.FileName}",
            $"Bon de commande : {import.DocumentNumber} · Date du don : {FrenchText.Date(import.DonationDate)}",
            $"Donateur : {import.DonorName ?? "inconnu"} (code {import.DonorCode})",
            $"Lignes lues : {import.RowsRead} · importées : {import.RowsImported} · refusées : {import.RowsRejected} · déjà importées avant : {import.RowsAlreadyImported}",
            $"Valeur totale des lignes importées : {FrenchText.Money(import.TotalValue)}",
            $"Importé par {import.ImportedBy} le {FrenchText.DateTime(import.ImportedAt)}",
        ];
        UnmappedItemsText = report.UnmappedItems.Count == 0
            ? null
            : $"Articles sans association ({report.UnmappedItems.Count}) : {string.Join(", ", report.UnmappedItems)}. Associez-les dans l'onglet « À associer », puis importez de nouveau.";
        UnknownDonorsText = report.UnknownDonors.Count == 0
            ? null
            : $"Donateur inconnu : aucun donateur n'a le code {string.Join(", ", report.UnknownDonors)}. Ajoutez ce code au profil du donateur, puis importez de nouveau.";
    }

    private async Task LoadErrorsAsync(int page)
    {
        if (Report is null || Report.Import.RowsRejected == 0)
        {
            Errors = [];
            ErrorsTotalCount = 0;
            ErrorsTotalPages = 0;
            return;
        }

        var result = await apiClient.GetDonationImportErrorsAsync(Report.Import.Id, page);
        if (!result.IsSuccess)
        {
            ErrorMessage = "Les lignes refusées n'ont pas pu être chargées. Vérifiez votre connexion, puis réessayez.";
            return;
        }

        Errors = [.. result.Value!.Items.Select(FrenchText.ImportError)];
        ErrorsPage = result.Value.Page;
        ErrorsTotalPages = result.Value.TotalPages;
        ErrorsTotalCount = result.Value.TotalCount;
    }
}
