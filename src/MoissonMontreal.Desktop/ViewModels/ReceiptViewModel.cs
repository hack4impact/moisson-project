using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Receipts;
using MoissonMontreal.Desktop.Models;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// One step of the progress of a receipt.
/// </summary>
/// <param name="Number">Number of the step.</param>
/// <param name="Title">Text of the step.</param>
/// <param name="IsDone"><c>true</c> once done.</param>
/// <param name="IsNext"><c>true</c> for the step to do now.</param>
public record ReceiptStep(int Number, string Title, bool IsDone, bool IsNext);

/// <summary>
/// Logic of the receipt preview. The actions are those of the page of the donation, which keeps the receipt up to date.
/// </summary>
public partial class ReceiptViewModel : ViewModelBase
{
    private readonly Action _back;

    /// <summary>
    /// Creates the page.
    /// </summary>
    /// <param name="donation">Page of the donation.</param>
    /// <param name="back">Returns to it.</param>
    public ReceiptViewModel(CalculationViewModel donation, Action back)
    {
        Donation = donation;
        _back = back;
        donation.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(CalculationViewModel.Receipt))
            {
                // Every text of the page comes from the receipt.
                OnPropertyChanged(string.Empty);
            }
        };
    }

    /// <summary>Page of the donation, with the receipt and the actions.</summary>
    public CalculationViewModel Donation { get; }

    /// <summary>Donor, status, value and weight.</summary>
    public ReceiptRow? Row => Donation.Row;

    /// <summary>Food items.</summary>
    public IReadOnlyList<ReceiptLineRow> Items => Donation.Lines;

    /// <summary>Donor and receipt number.</summary>
    public string Subtitle => Row is { HasNumber: true } row ? $"{row.Donor} - Reçu {row.NumberText}" : Row?.Donor ?? string.Empty;

    /// <summary>Receipt number, or when it will be given.</summary>
    public string NumberText => Row is { HasNumber: true } row ? row.NumberText : "Attribué à l'émission";

    /// <summary><c>true</c> until the receipt is issued.</summary>
    public bool IsPreview => Row?.IsOpen == true;

    /// <summary><c>true</c> once the receipt has a number.</summary>
    public bool HasNumber => Row?.HasNumber == true;

    /// <summary>Word across the receipt when it is not valid, or null.</summary>
    public string? Watermark => Row?.Receipt.Status switch
    {
        ReceiptStatus.Issued => null,
        ReceiptStatus.Cancelled => "ANNULÉ",
        _ => "APERÇU",
    };

    /// <summary>Legal name of the organization.</summary>
    public string IssuerName => OrMissing(Donation.Receipt?.Issuer.LegalName, "[Nom légal de l'organisme]");

    /// <summary>Address of the organization.</summary>
    public string IssuerAddress => OrMissing(Donation.Receipt?.Issuer.Address, "[Adresse inscrite à l'ARC]");

    /// <summary>Charity registration number.</summary>
    public string IssuerNumber => OrMissing(Donation.Receipt?.Issuer.RegistrationNumber, "[N° d'enregistrement]");

    /// <summary>Address of the donor.</summary>
    public string DonorAddress
    {
        get
        {
            var donor = Donation.Receipt?.Donor;
            string?[] parts = [donor?.Address, donor?.City, donor?.Province, donor?.PostalCode];
            return OrMissing(string.Join(", ", parts.Where(part => !string.IsNullOrWhiteSpace(part))), "[Adresse complète du donateur]");
        }
    }

    /// <summary>Day and place of issue.</summary>
    public string IssueText => Row is { HasNumber: true } row
        ? $"Émis le {row.DateText}, {Donation.Receipt?.Issuer.PlaceOfIssue}".TrimEnd(',', ' ')
        : "Date et lieu d'émission : attribués à l'émission";

    /// <summary>Progress of the receipt.</summary>
    public IReadOnlyList<ReceiptStep> Steps
    {
        get
        {
            var done = Row?.Receipt.Status switch
            {
                ReceiptStatus.PendingFinanceApproval => 2,
                ReceiptStatus.PendingExecutiveApproval => 3,
                ReceiptStatus.Approved => 4,
                ReceiptStatus.Issued => 5,
                _ => 1,
            };
            string[] titles = ["Don saisi", "Approuvé par l'approvisionnement", "Approuvé par les finances", "Approuvé par la direction générale", "Reçu émis en PDF"];
            return [.. titles.Select((title, index) => new ReceiptStep(index + 1, title, index < done, index == done))];
        }
    }

    /// <summary><c>true</c> when the progress makes sense: a cancelled receipt goes nowhere.</summary>
    public bool ShowsSteps => Row?.Receipt.Status != ReceiptStatus.Cancelled;

    /// <summary>Returns to the detail of the calculation.</summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>
    /// Gives a value, or what is missing between brackets.
    /// </summary>
    private static string OrMissing(string? value, string missing) => string.IsNullOrWhiteSpace(value) ? missing : value;
}
