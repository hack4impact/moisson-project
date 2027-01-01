using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// An earlier import, as shown in the list.
/// </summary>
/// <param name="Import">Import sent by the API.</param>
public record ImportRow(DonationImportDto Import)
{
    /// <summary>Donor, or the code when no donor has it.</summary>
    public string DonorText => Import.DonorName ?? Import.DonorCode;

    /// <summary>Day of the donation.</summary>
    public string DateText => DisplayText.Date(Import.DonationDate);

    /// <summary>Lines imported out of the lines read.</summary>
    public string RowsText => $"{Import.RowsImported + Import.RowsAlreadyImported} sur {Import.RowsRead}";

    /// <summary>Value of the lines.</summary>
    public string ValueText => DisplayText.Money(Import.TotalValue);

    /// <summary>When and by whom.</summary>
    public string ImportedText => $"{DisplayText.DateTime(Import.ImportedAt)} - {Import.ImportedBy}";

    /// <summary><c>true</c> when at least one line can go on a receipt.</summary>
    public bool CanPrepare => Import.RowsImported + Import.RowsAlreadyImported > 0;
}

/// <summary>
/// Logic of the import of a Business Central export: sends the file, shows the report, then prepares the receipt.
/// </summary>
/// <param name="apiClient">Client used to call the API.</param>
/// <param name="files">Asks for the file.</param>
/// <param name="openReceipt">Opens the receipt prepared.</param>
public partial class DonationImportViewModel(IApiClient apiClient, IFileService files, Action<Guid> openReceipt) : ViewModelBase
{
    private const string RefuseLine = "Refuser la ligne";

    /// <summary>Donor of the donation.</summary>
    public DonorPicker DonorPicker { get; } = new(apiClient);

    /// <summary>Path of the file, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FileName))]
    public partial string? FilePath { get; set; }

    /// <summary>Number of the purchase order.</summary>
    [ObservableProperty]
    public partial string DocumentNumber { get; set; } = string.Empty;

    /// <summary>Day the food was received.</summary>
    [ObservableProperty]
    public partial DateTime? DonationDate { get; set; } = DateTime.Today;

    /// <summary>What can be done with the lines that have no quality in the file.</summary>
    public IReadOnlyList<string> MissingQualityChoices { get; } = [RefuseLine, "Bon", "Moyen"];

    /// <summary>What to do with the lines that have no quality in the file.</summary>
    [ObservableProperty]
    public partial string MissingQuality { get; set; } = RefuseLine;

    /// <summary><c>true</c> while a request is in progress.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ImportCommand))]
    [NotifyCanExecuteChangedFor(nameof(ImportAnywayCommand))]
    [NotifyCanExecuteChangedFor(nameof(PrepareCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>What went wrong, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary>Warning when the file was already imported, or null.</summary>
    [ObservableProperty]
    public partial string? DuplicateWarning { get; set; }

    /// <summary>Report of the import, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReport))]
    [NotifyPropertyChangedFor(nameof(ReportTitle))]
    [NotifyPropertyChangedFor(nameof(RowsText))]
    [NotifyPropertyChangedFor(nameof(ValueText))]
    [NotifyPropertyChangedFor(nameof(RejectedText))]
    [NotifyPropertyChangedFor(nameof(UnmappedText))]
    [NotifyPropertyChangedFor(nameof(UnknownDonorText))]
    [NotifyPropertyChangedFor(nameof(CanPrepare))]
    [NotifyPropertyChangedFor(nameof(IsComplete))]
    public partial DonationImportReport? Report { get; set; }

    /// <summary>Lines refused.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrors))]
    public partial IReadOnlyList<string> Errors { get; set; } = [];

    /// <summary>Page of the lines refused.</summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousErrorsCommand))]
    [NotifyCanExecuteChangedFor(nameof(NextErrorsCommand))]
    public partial int ErrorsPage { get; set; } = 1;

    /// <summary>Number of pages of lines refused.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasErrorPages))]
    [NotifyCanExecuteChangedFor(nameof(NextErrorsCommand))]
    public partial int ErrorsTotalPages { get; set; }

    /// <summary>Latest imports.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRecent))]
    public partial IReadOnlyList<ImportRow> Recent { get; set; } = [];

    /// <summary>Name of the file.</summary>
    public string FileName => FilePath is null ? "Aucun fichier choisi" : Path.GetFileName(FilePath);

    /// <summary><c>true</c> once a file was imported.</summary>
    public bool HasReport => Report is not null;

    /// <summary>Result of the import.</summary>
    public string ReportTitle => Report is null ? string.Empty : ImportText.Status(Report.Import.Status);

    /// <summary>Lines imported.</summary>
    public string RowsText => Report is null ? string.Empty : new ImportRow(Report.Import).RowsText;

    /// <summary>Value of the lines imported.</summary>
    public string ValueText => Report is null ? string.Empty : DisplayText.Money(Report.Import.TotalValue);

    /// <summary>Lines refused.</summary>
    public string RejectedText => Report?.Import.RowsRejected.ToString(DisplayText.Culture) ?? string.Empty;

    /// <summary><c>true</c> when no line was refused.</summary>
    public bool IsComplete => Report?.Import.RowsRejected == 0;

    /// <summary>Items not matched to the price grid, or null.</summary>
    public string? UnmappedText => Report is not { UnmappedItems: { Count: > 0 } items }
        ? null
        : $"{items.Count} article(s) sans association : {string.Join(", ", items)}. Associez-les dans l'onglet « Articles à associer », puis importez de nouveau le fichier.";

    /// <summary>Tells that no donor has the code, or null.</summary>
    public string? UnknownDonorText => Report is not { UnknownDonors: { Count: > 0 } codes }
        ? null
        : $"Aucun donateur n'a le code {string.Join(", ", codes)}. Ajoutez-le à la fiche du donateur, puis importez de nouveau le fichier.";

    /// <summary><c>true</c> when the receipt can be prepared.</summary>
    public bool CanPrepare => Report is not null && new ImportRow(Report.Import).CanPrepare;

    /// <summary><c>true</c> when lines were refused.</summary>
    public bool HasErrors => Errors.Count > 0;

    /// <summary><c>true</c> when the lines refused take more than one page.</summary>
    public bool HasErrorPages => ErrorsTotalPages > 1;

    /// <summary><c>true</c> when files were already imported.</summary>
    public bool HasRecent => Recent.Count > 0;

    /// <summary>Loads the latest imports.</summary>
    [RelayCommand]
    private async Task LoadAsync()
    {
        var imports = await apiClient.GetDonationImportsAsync(1);
        ErrorMessage = imports.ErrorMessage ?? ErrorMessage;
        Recent = imports.Value?.Items.Take(8).Select(i => new ImportRow(i)).ToList() ?? Recent;
    }

    /// <summary>Asks for the file.</summary>
    [RelayCommand]
    private async Task ChooseFileAsync() => FilePath = await files.PickExcelFileAsync() ?? FilePath;

    /// <summary>Imports the file.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ImportAsync() => SendAsync(confirmDuplicate: false);

    /// <summary>Imports a file that was already imported.</summary>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private Task ImportAnywayAsync() => SendAsync(confirmDuplicate: true);

    /// <summary>Prepares the receipt of an import, then opens it.</summary>
    /// <param name="row">Import of the list, or null for the one just made.</param>
    [RelayCommand(CanExecute = nameof(IsIdle))]
    private async Task PrepareAsync(ImportRow? row)
    {
        if ((row?.Import ?? Report?.Import) is not { } import)
        {
            return;
        }

        IsBusy = true;
        var prepared = await apiClient.PrepareReceiptAsync(import.Id);
        IsBusy = false;
        ErrorMessage = prepared.ErrorMessage;
        if (prepared.Value is { } receipt)
        {
            openReceipt(receipt.ReceiptId);
        }
    }

    /// <summary>Opens the previous page of lines refused.</summary>
    [RelayCommand(CanExecute = nameof(CanGoToPreviousErrors))]
    private Task PreviousErrorsAsync() => LoadErrorsAsync(ErrorsPage - 1);

    /// <summary>Opens the next page of lines refused.</summary>
    [RelayCommand(CanExecute = nameof(CanGoToNextErrors))]
    private Task NextErrorsAsync() => LoadErrorsAsync(ErrorsPage + 1);

    private bool IsIdle() => !IsBusy;

    private bool CanGoToPreviousErrors() => ErrorsPage > 1;

    private bool CanGoToNextErrors() => ErrorsPage < ErrorsTotalPages;

    /// <summary>
    /// Checks the fields, sends the file and shows the report.
    /// </summary>
    private async Task SendAsync(bool confirmDuplicate)
    {
        DuplicateWarning = null;
        ErrorMessage = MissingField();
        if (ErrorMessage is not null)
        {
            return;
        }

        Report = null;
        Errors = [];
        IsBusy = true;
        var result = await apiClient.ImportDonationsAsync(
            FilePath!, DonorPicker.Donor!.BusinessCentralCode!, DocumentNumber.Trim(), DateOnly.FromDateTime(DonationDate!.Value), confirmDuplicate,
            MissingQuality == RefuseLine ? null : MissingQuality);
        IsBusy = false;
        switch (result.Outcome)
        {
            case DonationImportOutcome.Imported:
                Report = result.Report;
                await LoadErrorsAsync(1);
                await LoadAsync();
                break;
            case DonationImportOutcome.AlreadyImported:
                DuplicateWarning =
                    $"Ce fichier a déjà été importé le {DisplayText.DateTime(result.PreviousImportedAt!.Value)} par {result.PreviousImportedBy}. "
                    + "Si vous l'importez de nouveau, les lignes déjà importées sont ignorées : aucun don n'est compté deux fois.";
                break;
            default:
                ErrorMessage = result.Problem ?? ApiMessages.Unknown;
                break;
        }
    }

    /// <summary>
    /// Finds the first field to fill.
    /// </summary>
    private string? MissingField()
    {
        if (FilePath is null)
        {
            return "Choisissez le fichier .xlsx exporté de Business Central.";
        }

        if (DonorPicker.Donor is not { } donor)
        {
            return "Choisissez le donateur dans la liste.";
        }

        if (string.IsNullOrWhiteSpace(donor.BusinessCentralCode))
        {
            return $"{donor.Name} n'a pas de code Business Central. Ajoutez-le à sa fiche, puis réessayez.";
        }

        if (string.IsNullOrWhiteSpace(DocumentNumber))
        {
            return "Entrez le numéro du bon de commande.";
        }

        return DonationDate is null ? "Choisissez la date de réception du don." : null;
    }

    /// <summary>
    /// Loads a page of the lines refused.
    /// </summary>
    private async Task LoadErrorsAsync(int page)
    {
        if (Report is null || Report.Import.RowsRejected == 0)
        {
            return;
        }

        var result = await apiClient.GetDonationImportErrorsAsync(Report.Import.Id, page);
        ErrorMessage = result.ErrorMessage;
        if (result.Value is { } loaded)
        {
            Errors = [.. loaded.Items.Select(ImportText.ImportError)];
            ErrorsPage = loaded.Page;
            ErrorsTotalPages = loaded.TotalPages;
        }
    }
}
