using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// One reduction of the total, for a quality class.
/// </summary>
/// <param name="Label">Class and weight, such as "Réduction - classe B (120 kg)".</param>
/// <param name="AmountText">Amount taken off.</param>
public record Reduction(string Label, string AmountText);

/// <summary>
/// Logic of the calculation page: how the value of a donation is reached, line by line.
/// </summary>
public partial class CalculationViewModel : ViewModelBase
{
    /// <summary>
    /// Goes back to the page the calculation was opened from.
    /// </summary>
    private readonly Action _back;

    /// <summary>
    /// Opens the preview of the receipt.
    /// </summary>
    private readonly Action _openReceipt;

    /// <summary>
    /// Creates the calculation page.
    /// </summary>
    /// <param name="donation">Donation to show.</param>
    /// <param name="back">Goes back to the page the calculation was opened from.</param>
    /// <param name="openReceipt">Opens the preview of the receipt.</param>
    public CalculationViewModel(DonationRecord donation, Action back, Action openReceipt)
    {
        Donation = donation;
        _back = back;
        _openReceipt = openReceipt;
        Reductions = donation.Items
            .Where(item => item.Amount < item.FullAmount)
            .GroupBy(item => item.QualityClass)
            .OrderBy(group => group.Key)
            .Select(group => new Reduction(
                $"Réduction - classe {group.Key} ({DisplayText.Weight(group.Sum(item => item.WeightKg))})",
                $"− {DisplayText.Money(group.Sum(item => item.FullAmount - item.Amount))}"))
            .ToList();
    }

    /// <summary>
    /// Donation shown.
    /// </summary>
    public DonationRecord Donation { get; }

    /// <summary>
    /// Line under the title.
    /// </summary>
    public string Subtitle => $"Donateur : {Donation.Donor} - Reçu le {Donation.ReceivedText} - Saisi par : {Donation.EnteredBy}";

    /// <summary>
    /// Value before the quality classes.
    /// </summary>
    public string FullValueText => DisplayText.Money(Donation.Items.Sum(item => item.FullAmount));

    /// <summary>
    /// Amounts taken off by the quality classes.
    /// </summary>
    public IReadOnlyList<Reduction> Reductions { get; }

    /// <summary>
    /// Label of the weight, which says how much is left out.
    /// </summary>
    public string WeightLabel
    {
        get
        {
            var excluded = Donation.Items.Where(item => item.IsExcluded).Sum(item => item.WeightKg);
            return excluded == 0 ? "Poids compté" : $"Poids compté ({DisplayText.Weight(excluded)} exclus)";
        }
    }

    /// <summary>
    /// Step the donation is at.
    /// </summary>
    public string StepText => Donation.Status switch
    {
        ReceiptStatus.PendingSupplyApproval => "Première approbation : direction de l'approvisionnement",
        ReceiptStatus.PendingFinanceApproval => "Deuxième approbation : finances",
        _ => string.Empty,
    };

    /// <summary>
    /// Result of the last action, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? Notice { get; set; }

    /// <summary>
    /// Goes back to the page the calculation was opened from.
    /// </summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>
    /// Opens the preview of the receipt.
    /// </summary>
    [RelayCommand]
    private void ShowReceipt() => _openReceipt();

    /// <summary>
    /// Says that approving is not connected: the page never pretends a decision was saved.
    /// </summary>
    [RelayCommand]
    private void Decide() => Notice = "Cette action n'est pas encore reliée au serveur. Rien n'a été enregistré.";
}
