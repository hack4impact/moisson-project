using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// One step of the receipt, from the entry of the donation to the issued PDF.
/// </summary>
/// <param name="Number">Position of the step, starting at 1.</param>
/// <param name="Title">Name of the step.</param>
/// <param name="IsDone"><c>true</c> when the step is finished.</param>
/// <param name="IsNext"><c>true</c> for the first step that is not finished.</param>
public record ReceiptStep(int Number, string Title, bool IsDone, bool IsNext);

/// <summary>
/// Logic of the receipt page: a preview of the receipt, its steps and its actions.
/// </summary>
public partial class ReceiptViewModel : ViewModelBase
{
    /// <summary>
    /// Goes back to the page the receipt was opened from.
    /// </summary>
    private readonly Action _back;

    /// <summary>
    /// Creates the receipt page.
    /// </summary>
    /// <param name="donation">Donation the receipt is for.</param>
    /// <param name="back">Goes back to the page the receipt was opened from.</param>
    public ReceiptViewModel(DonationRecord donation, Action back)
    {
        Donation = donation;
        _back = back;
        Items = donation.Items.Where(item => !item.IsExcluded).ToList();
        Excluded = donation.Items
            .Where(item => item.IsExcluded)
            .Select(item => $"{item.Description}, {item.WeightText} (classe {item.QualityClass}, valeur 0 $)")
            .ToList();

        var done = donation.Status switch
        {
            ReceiptStatus.PendingFinanceApproval => 2,
            ReceiptStatus.Approved => 3,
            ReceiptStatus.Issued => 4,
            _ => 1,
        };
        string[] titles = ["Don saisi", "Approuvé par l'approvisionnement", "Approuvé par les finances", "Reçu émis en PDF"];
        Steps = titles.Select((title, index) => new ReceiptStep(index + 1, title, index < done, index == done)).ToList();
    }

    /// <summary>
    /// Donation the receipt is for.
    /// </summary>
    public DonationRecord Donation { get; }

    /// <summary>
    /// Lines that count on the receipt.
    /// </summary>
    public IReadOnlyList<DonationItem> Items { get; }

    /// <summary>
    /// Lines left out of the receipt.
    /// </summary>
    public IReadOnlyList<string> Excluded { get; }

    /// <summary>
    /// <c>true</c> when at least one line is left out.
    /// </summary>
    public bool HasExcluded => Excluded.Count > 0;

    /// <summary>
    /// Steps of the receipt.
    /// </summary>
    public IReadOnlyList<ReceiptStep> Steps { get; }

    /// <summary>
    /// Line under the title.
    /// </summary>
    public string Subtitle => Donation.ReceiptNumber is { } number ? $"{Donation.Donor} - Reçu {number}" : Donation.Donor;

    /// <summary>
    /// Receipt number, or when it will be given.
    /// </summary>
    public string NumberText => Donation.ReceiptNumber ?? "Attribué à l'émission";

    /// <summary>
    /// <c>true</c> until the receipt is issued: the preview is marked as such.
    /// </summary>
    public bool IsPreview => !Donation.IsIssued;

    /// <summary>
    /// Result of the last action, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }

    /// <summary>
    /// Goes back to the page the receipt was opened from.
    /// </summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>
    /// Says that the PDF is not connected: the page never pretends a receipt was issued.
    /// </summary>
    [RelayCommand]
    private void Act() => Notice = "Cette action n'est pas encore reliée au serveur.";
}
