using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Value lost to a quality class.
/// </summary>
/// <param name="Label">Class and weight.</param>
/// <param name="AmountText">Value lost.</param>
public record Reduction(string Label, string AmountText);

/// <summary>
/// An action that waits for the employee to confirm it.
/// </summary>
/// <param name="Title">Title of the dialog.</param>
/// <param name="Message">What will happen.</param>
/// <param name="ConfirmText">Text of the button.</param>
/// <param name="NeedsReason"><c>true</c> to ask for a reason.</param>
/// <param name="RunAsync">Does the action with the reason, or null without one. Gives the error message, or null.</param>
public record PendingAction(string Title, string Message, string ConfirmText, bool NeedsReason, Func<string?, Task<string?>> RunAsync);

/// <summary>
/// Logic of a donation and its receipt: shows how the value was calculated, corrects a draft, and moves the receipt from the
/// submission to the issue.
/// </summary>
public partial class CalculationViewModel : ViewModelBase
{
    private readonly IApiClient _apiClient;
    private readonly IFileService _files;
    private readonly Action _back;
    private readonly Action<CalculationViewModel> _openPreview;
    private Guid _receiptId;

    /// <summary>
    /// Creates the page.
    /// </summary>
    /// <param name="apiClient">Client used to call the API.</param>
    /// <param name="files">Saves and opens the PDF.</param>
    /// <param name="receiptId">Identifier of the receipt.</param>
    /// <param name="back">Returns to the previous page.</param>
    /// <param name="openPreview">Opens the preview of the receipt.</param>
    public CalculationViewModel(IApiClient apiClient, IFileService files, Guid receiptId, Action back, Action<CalculationViewModel> openPreview)
    {
        _apiClient = apiClient;
        _files = files;
        _receiptId = receiptId;
        _back = back;
        _openPreview = openPreview;
    }

    /// <summary>The receipt, or null until it is loaded.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasReceipt))]
    [NotifyPropertyChangedFor(nameof(Row))]
    [NotifyPropertyChangedFor(nameof(Lines))]
    [NotifyPropertyChangedFor(nameof(HasNoLine))]
    [NotifyPropertyChangedFor(nameof(Steps))]
    [NotifyPropertyChangedFor(nameof(Subtitle))]
    [NotifyPropertyChangedFor(nameof(DocumentsText))]
    [NotifyPropertyChangedFor(nameof(PriceDatesText))]
    [NotifyPropertyChangedFor(nameof(FullValueText))]
    [NotifyPropertyChangedFor(nameof(Reductions))]
    [NotifyPropertyChangedFor(nameof(WeightLabel))]
    [NotifyPropertyChangedFor(nameof(StepText))]
    [NotifyPropertyChangedFor(nameof(ReplacesText))]
    [NotifyPropertyChangedFor(nameof(HasReplacement))]
    [NotifyPropertyChangedFor(nameof(CanEditLines))]
    [NotifyPropertyChangedFor(nameof(CanSubmit))]
    [NotifyPropertyChangedFor(nameof(CanDecide))]
    [NotifyPropertyChangedFor(nameof(CanIssue))]
    [NotifyPropertyChangedFor(nameof(CanCancel))]
    [NotifyPropertyChangedFor(nameof(CanReplace))]
    [NotifyPropertyChangedFor(nameof(CanViewPdf))]
    public partial ReceiptDetailDto? Receipt { get; set; }

    /// <summary><c>true</c> once the receipt is loaded.</summary>
    public bool HasReceipt => Receipt is not null;

    /// <summary>Donor, status, value and weight.</summary>
    public ReceiptRow? Row => Receipt is null ? null : new ReceiptRow(Receipt.Summary);

    /// <summary>Food items.</summary>
    public IReadOnlyList<ReceiptLineRow> Lines => Receipt?.Lines.Select(line => new ReceiptLineRow(line)).ToList() ?? [];

    /// <summary><c>true</c> when every food item was taken off.</summary>
    public bool HasNoLine => Receipt is { Lines.Count: 0 };

    /// <summary>History, latest first.</summary>
    public IReadOnlyList<HistoryStep> Steps => Receipt is null ? [] : ReceiptText.History(Receipt);

    /// <summary>Donor, day of the donation and employee.</summary>
    public string Subtitle => Row is null ? string.Empty : $"Donateur : {Row.Donor} - Reçu le {Row.ReceivedText} - Saisi par : {Row.PreparedByText}";

    /// <summary>Purchase orders the food comes from.</summary>
    public string DocumentsText => Receipt is { Documents.Count: > 0 } ? string.Join(", ", Receipt.Documents) : "Saisie manuelle";

    /// <summary>Day the prices used took effect.</summary>
    public string PriceDatesText
    {
        get
        {
            var dates = Receipt?.Lines.Select(line => line.PriceEffectiveDate).OfType<DateOnly>().Distinct().Order().ToList() ?? [];
            return dates.Count switch
            {
                0 => "Grille de prix",
                1 => $"Grille de prix du {DisplayText.Date(dates[0])}",
                _ => $"Grille de prix, {dates.Count} dates",
            };
        }
    }

    /// <summary>Value before the quality classes are applied.</summary>
    public string FullValueText => DisplayText.Money(Lines.Sum(line => line.FullAmount));

    /// <summary>Value lost to each quality class.</summary>
    public IReadOnlyList<Reduction> Reductions => Lines
        .Where(line => line.Line.Value < line.FullAmount)
        .GroupBy(line => line.Line.QualityClass)
        .OrderBy(group => group.Key)
        .Select(group => new Reduction(
            $"Réduction - classe {group.Key} ({DisplayText.Weight(group.Sum(line => line.Line.Quantity))})",
            $"− {DisplayText.Money(group.Sum(line => line.FullAmount - line.Line.Value))}"))
        .ToList();

    /// <summary>Label of the weight, with what was left out.</summary>
    public string WeightLabel
    {
        get
        {
            var excluded = Lines.Where(line => line.IsExcluded).Sum(line => line.Line.Quantity);
            return excluded == 0 ? "Poids compté" : $"Poids compté ({DisplayText.Weight(excluded)} sans valeur)";
        }
    }

    /// <summary>Approval the receipt waits for.</summary>
    public string StepText => Receipt?.Summary.Status switch
    {
        ReceiptStatus.PendingSupplyApproval => "Première approbation : direction de l'approvisionnement",
        ReceiptStatus.PendingFinanceApproval => "Deuxième approbation : finances",
        ReceiptStatus.PendingExecutiveApproval => "Troisième approbation : direction générale",
        _ => string.Empty,
    };

    /// <summary>Tells which receipt this one replaces, or null.</summary>
    public string? ReplacesText => Receipt?.ReplacesReceiptNumber is { } number ? $"Ce reçu annule et remplace le reçu {number}." : null;

    /// <summary><c>true</c> when another receipt replaces this one.</summary>
    public bool HasReplacement => Receipt?.ReplacedByReceiptId is not null;

    /// <summary><c>true</c> when the food items can be corrected.</summary>
    public bool CanEditLines => Receipt?.CanEditLines == true;

    /// <summary><c>true</c> when the receipt can be submitted.</summary>
    public bool CanSubmit => Can(ReceiptAction.Submit);

    /// <summary><c>true</c> when the employee can approve or refuse now.</summary>
    public bool CanDecide => Can(ReceiptAction.ApproveLevel1) || Can(ReceiptAction.ApproveLevel2) || Can(ReceiptAction.ApproveLevel3);

    /// <summary><c>true</c> when the receipt can be issued.</summary>
    public bool CanIssue => Can(ReceiptAction.Issue);

    /// <summary><c>true</c> when the receipt can be cancelled.</summary>
    public bool CanCancel => Can(ReceiptAction.Cancel);

    /// <summary><c>true</c> when the receipt can be cancelled and replaced.</summary>
    public bool CanReplace => CanCancel && Receipt?.Summary.Status == ReceiptStatus.Issued;

    /// <summary><c>true</c> when the PDF can be generated.</summary>
    public bool CanViewPdf => Receipt?.CanViewPdf == true;

    /// <summary>Quality classes, for the correction of a line.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<QualityClassRow> QualityClasses { get; set; } = [];

    /// <summary>What was just done, or null.</summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }

    /// <summary>What went wrong, or null.</summary>
    [ObservableProperty]
    public partial string? ErrorMessage { get; set; }

    /// <summary><c>true</c> while a request is in progress.</summary>
    [ObservableProperty]
    public partial bool IsBusy { get; set; }

    /// <summary>Action waiting for a confirmation, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsConfirming))]
    public partial PendingAction? Pending { get; set; }

    /// <summary><c>true</c> while the confirmation is open.</summary>
    public bool IsConfirming => Pending is not null;

    /// <summary>Reason typed in the confirmation.</summary>
    [ObservableProperty]
    public partial string Reason { get; set; } = string.Empty;

    /// <summary>What is wrong in the confirmation, or null.</summary>
    [ObservableProperty]
    public partial string? PendingError { get; set; }

    /// <summary>Line being corrected, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsEditing))]
    public partial ReceiptLineRow? Editing { get; set; }

    /// <summary><c>true</c> while the correction of a line is open.</summary>
    public bool IsEditing => Editing is not null;

    /// <summary>Corrected weight.</summary>
    [ObservableProperty]
    public partial string EditQuantity { get; set; } = string.Empty;

    /// <summary>Corrected quality class.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanEditPercent))]
    [NotifyPropertyChangedFor(nameof(PercentHelp))]
    public partial QualityClassRow? EditClass { get; set; }

    /// <summary>Corrected percentage.</summary>
    [ObservableProperty]
    public partial string EditPercent { get; set; } = string.Empty;

    /// <summary>What is wrong in the correction, or null.</summary>
    [ObservableProperty]
    public partial string? EditError { get; set; }

    /// <summary><c>true</c> when the class lets the employee choose the percentage.</summary>
    public bool CanEditPercent => EditClass is { } row && row.Class.MinPercentage != row.Class.MaxPercentage;

    /// <summary>Range of the percentage.</summary>
    public string PercentHelp => CanEditPercent
        ? $"De {DisplayText.Percent(EditClass!.Class.MinPercentage)} à {DisplayText.Percent(EditClass.Class.MaxPercentage)}"
        : "Fixe pour cette classe";

    /// <summary>Loads the receipt.</summary>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        IsBusy = true;
        var receipt = await _apiClient.GetReceiptAsync(_receiptId, cancellationToken);
        IsBusy = false;
        if (cancellationToken.IsCancellationRequested)
        {
            return;
        }

        ErrorMessage = receipt.ErrorMessage;
        Receipt = receipt.Value ?? Receipt;
    }

    /// <summary>Returns to the previous page.</summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>Opens the preview of the receipt.</summary>
    [RelayCommand]
    private void ShowReceipt() => _openPreview(this);

    /// <summary>Opens the receipt that replaces this one.</summary>
    [RelayCommand]
    private Task ShowReplacementAsync(CancellationToken cancellationToken) =>
        Receipt?.ReplacedByReceiptId is { } id ? OpenAsync(id, null, cancellationToken) : Task.CompletedTask;

    /// <summary>Submits the draft for review.</summary>
    [RelayCommand]
    private Task SubmitAsync() => RunAsync(() => ApplyAsync(ReceiptAction.Submit, null, "Le don a été soumis pour révision."));

    /// <summary>Approves the receipt.</summary>
    [RelayCommand]
    private Task ApproveAsync() => RunAsync(() => ApplyAsync(
        FirstAllowed(ReceiptAction.ApproveLevel1, ReceiptAction.ApproveLevel2, ReceiptAction.ApproveLevel3), null, "Le don a été approuvé."));

    /// <summary>Asks for the changes to make.</summary>
    [RelayCommand]
    private void Refuse()
    {
        var action = FirstAllowed(ReceiptAction.RefuseLevel1, ReceiptAction.RefuseLevel2, ReceiptAction.RefuseLevel3);
        Ask(new PendingAction(
            "Demander des modifications",
            "Le don retourne à l'équipe de la philanthropie, avec votre message. Il repassera ensuite par les trois approbations.",
            "Envoyer la demande",
            true,
            reason => ApplyAsync(action, reason, "La demande de modifications a été envoyée.")));
    }

    /// <summary>Asks to confirm the issue.</summary>
    [RelayCommand]
    private void Issue() => Ask(new PendingAction(
        "Émettre le reçu",
        "Un numéro officiel sera attribué. Une fois émis, le reçu ne peut plus être modifié : il faut l'annuler et le remplacer.",
        "Émettre le reçu",
        false,
        _ => ApplyAsync(ReceiptAction.Issue, null, "Le reçu a été émis.")));

    /// <summary>Asks why the receipt is cancelled.</summary>
    [RelayCommand]
    private void Cancel() => Ask(new PendingAction(
        "Annuler le reçu",
        Receipt?.Summary.ReceiptNumber is { } number
            ? $"Le reçu {number} ne sera plus valide. Il reste dans l'historique avec la raison de l'annulation. Pour corriger une erreur, utilisez plutôt « Annuler et remplacer »."
            : "Ce don ne recevra pas de reçu. Il reste dans l'historique avec la raison de l'annulation.",
        "Annuler le reçu",
        true,
        reason => ApplyAsync(ReceiptAction.Cancel, reason, "Le reçu a été annulé.")));

    /// <summary>Asks why the receipt is replaced.</summary>
    [RelayCommand]
    private void Replace() => Ask(new PendingAction(
        "Annuler et remplacer le reçu",
        $"Le reçu {Receipt?.Summary.ReceiptNumber} sera annulé, et un nouveau brouillon avec les mêmes articles sera préparé. Vous pourrez le corriger avant de le soumettre.",
        "Annuler et remplacer",
        true,
        async reason =>
        {
            var replaced = await _apiClient.ReplaceReceiptAsync(_receiptId, reason!);
            if (replaced.Value is { } result)
            {
                await OpenAsync(result.ReplacementReceiptId, "Le reçu a été annulé. Voici le brouillon qui le remplace : corrigez-le, puis soumettez-le.", default);
            }

            return replaced.ErrorMessage;
        }));

    /// <summary>Closes the confirmation.</summary>
    [RelayCommand]
    private void CloseConfirmation() => Pending = null;

    /// <summary>Does the action that was confirmed.</summary>
    [RelayCommand]
    private async Task ConfirmAsync()
    {
        if (Pending is not { } pending)
        {
            return;
        }

        if (pending.NeedsReason && string.IsNullOrWhiteSpace(Reason))
        {
            PendingError = "Entrez une raison.";
            return;
        }

        IsBusy = true;
        PendingError = await pending.RunAsync(pending.NeedsReason ? Reason.Trim() : null);
        IsBusy = false;
        if (PendingError is null)
        {
            Pending = null;
        }
    }

    /// <summary>Opens the correction of a line.</summary>
    [RelayCommand]
    private async Task EditLineAsync(ReceiptLineRow line)
    {
        if (QualityClasses.Count == 0)
        {
            var classes = await _apiClient.GetQualityClassesAsync();
            ErrorMessage = classes.ErrorMessage;
            if (classes.Value is null)
            {
                return;
            }

            QualityClasses = [.. classes.Value.Select(c => new QualityClassRow(c))];
        }

        EditError = null;
        EditQuantity = line.Line.Quantity.ToString("0.##", DisplayText.Culture);
        EditClass = QualityClasses.FirstOrDefault(c => c.Class.Code == line.Line.QualityClass);
        EditPercent = line.Line.QualityPercent.ToString("0.##", DisplayText.Culture);
        Editing = line;
    }

    /// <summary>Closes the correction without saving.</summary>
    [RelayCommand]
    private void CloseEdit() => Editing = null;

    /// <summary>Saves the correction of the line.</summary>
    [RelayCommand]
    private async Task SaveLineAsync()
    {
        if (Editing is not { } line)
        {
            return;
        }

        if (!DisplayText.TryReadNumber(EditQuantity, out var quantity))
        {
            EditError = "Entrez un poids, comme 12,5.";
            return;
        }

        if (EditClass is null || !DisplayText.TryReadNumber(EditPercent, out var percent))
        {
            EditError = "Choisissez une classe et un pourcentage.";
            return;
        }

        IsBusy = true;
        var saved = await _apiClient.UpdateReceiptLineAsync(
            _receiptId, line.Line.FoodItemId, new ReceiptLineRequest(quantity, EditClass.Class.Code, percent));
        IsBusy = false;
        EditError = saved.ErrorMessage;
        if (saved.Value is not null)
        {
            Receipt = saved.Value;
            Notice = "La ligne a été corrigée et le total recalculé.";
            Editing = null;
        }
    }

    /// <summary>Asks to confirm that a line is taken off.</summary>
    [RelayCommand]
    private void RemoveLine(ReceiptLineRow line) => Ask(new PendingAction(
        "Retirer l'article",
        $"« {line.Line.Description} » ({line.WeightText}) ne sera plus sur ce reçu.",
        "Retirer l'article",
        false,
        async _ =>
        {
            var saved = await _apiClient.RemoveReceiptLineAsync(_receiptId, line.Line.FoodItemId);
            Receipt = saved.Value ?? Receipt;
            Notice = saved.Value is null ? Notice : "L'article a été retiré et le total recalculé.";
            return saved.ErrorMessage;
        }));

    /// <summary>Saves the PDF where the employee chooses.</summary>
    [RelayCommand]
    private Task SavePdfAsync() => RunAsync(async () =>
    {
        var pdf = await _apiClient.GetReceiptPdfAsync(_receiptId);
        return pdf.Value is null ? pdf.ErrorMessage : await FileActions.SaveAsync(_files, pdf.Value);
    });

    /// <summary>Opens the PDF in the PDF reader, to read or print it.</summary>
    [RelayCommand]
    private Task OpenPdfAsync() => RunAsync(async () =>
    {
        var pdf = await _apiClient.GetReceiptPdfAsync(_receiptId);
        return pdf.Value is null ? pdf.ErrorMessage : await FileActions.OpenAsync(_files, pdf.Value);
    });

    partial void OnEditClassChanged(QualityClassRow? value)
    {
        if (value is not null)
        {
            EditPercent = value.Class.Percentage.ToString("0.##", DisplayText.Culture);
        }
    }

    /// <summary>
    /// Tells whether the employee can do an action now.
    /// </summary>
    private bool Can(ReceiptAction action) => Receipt?.AllowedActions.Contains(action) == true;

    /// <summary>
    /// Gives the first of these actions that the employee can do now, or the last one.
    /// </summary>
    private ReceiptAction FirstAllowed(params ReceiptAction[] actions) => actions.Where(Can).DefaultIfEmpty(actions[^1]).First();

    /// <summary>
    /// Opens the confirmation of an action.
    /// </summary>
    private void Ask(PendingAction action)
    {
        Reason = string.Empty;
        PendingError = null;
        Notice = null;
        Pending = action;
    }

    /// <summary>
    /// Runs an action that needs no confirmation, and shows its error.
    /// </summary>
    private async Task RunAsync(Func<Task<string?>> run)
    {
        Notice = null;
        IsBusy = true;
        ErrorMessage = null;
        ErrorMessage = await run() ?? ErrorMessage;
        IsBusy = false;
    }

    /// <summary>
    /// Changes the status of the receipt, then loads it again.
    /// </summary>
    /// <returns>The error message, or null.</returns>
    private async Task<string?> ApplyAsync(ReceiptAction action, string? reason, string success)
    {
        var applied = await _apiClient.ApplyReceiptActionAsync(_receiptId, action, reason);
        if (applied.IsSuccess)
        {
            await OpenAsync(_receiptId, success, default);
        }
        else if (applied.StatusCode == HttpStatusCode.Conflict)
        {
            // Someone else changed the receipt: show it as it is now.
            Receipt = (await _apiClient.GetReceiptAsync(_receiptId)).Value ?? Receipt;
        }

        return applied.ErrorMessage;
    }

    /// <summary>
    /// Shows a receipt on this page.
    /// </summary>
    private async Task OpenAsync(Guid receiptId, string? notice, CancellationToken cancellationToken)
    {
        _receiptId = receiptId;
        Notice = notice;
        await LoadAsync(cancellationToken);
    }
}
