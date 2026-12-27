using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Core.Entities;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Logic of the temporary donor profile page, opened from the donor list: shows a donor and edits it, or creates a donor.
/// Each field refused by the API shows its message under the field.
/// </summary>
public partial class DonorsViewModel : ViewModelBase
{
    /// <summary>
    /// Client used to read and save donors.
    /// </summary>
    private readonly IApiClient _apiClient;

    /// <summary>
    /// Donor to load when the page opens, or null for a new donor.
    /// </summary>
    private readonly Guid? _donorId;

    /// <summary>
    /// Goes back to the donor list.
    /// </summary>
    private readonly Action _back;

    /// <summary>
    /// Creates the donor profile page.
    /// </summary>
    /// <param name="apiClient">Client used to call the API.</param>
    /// <param name="donorId">Donor to load when the page opens, or null for an empty form for a new donor.</param>
    /// <param name="back">Goes back to the donor list.</param>
    public DonorsViewModel(IApiClient apiClient, Guid? donorId, Action back)
    {
        _apiClient = apiClient;
        _donorId = donorId;
        _back = back;
    }

    /// <summary>
    /// Types the user can pick for a donor.
    /// </summary>
    public IReadOnlyList<string> Types => DonorTypes.All;

    /// <summary>
    /// Identifier of the donor shown in the form, or null when the form is for a new donor.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FormTitle))]
    public partial Guid? CurrentDonorId { get; set; }

    /// <summary>
    /// Heading of the form: new donor, or the profile of the donor being edited.
    /// </summary>
    public string FormTitle => CurrentDonorId is null ? "Ajout d'un donateur" : "Fiche du donateur";

    /// <summary>
    /// Result of the last action, shown to the user.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSuccess))]
    [NotifyPropertyChangedFor(nameof(ShowsFailure))]
    public partial string? StatusMessage { get; set; }

    /// <summary>
    /// <c>true</c> when the last action failed, so its message is shown as an error.
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(ShowsSuccess))]
    [NotifyPropertyChangedFor(nameof(ShowsFailure))]
    public partial bool HasFailed { get; set; }

    /// <summary>
    /// <c>true</c> when the last action succeeded and has a message.
    /// </summary>
    public bool ShowsSuccess => StatusMessage is not null && !HasFailed;

    /// <summary>
    /// <c>true</c> when the last action failed and has a message.
    /// </summary>
    public bool ShowsFailure => StatusMessage is not null && HasFailed;

    /// <summary>
    /// Name of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string Name { get; set; } = string.Empty;

    /// <summary>
    /// Message under the name field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? NameError { get; set; }

    /// <summary>
    /// Type of the donor, one of <see cref="Types"/>.
    /// </summary>
    [ObservableProperty]
    public partial string? Type { get; set; }

    /// <summary>
    /// Message under the type field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? TypeError { get; set; }

    /// <summary>
    /// Street address of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string Address { get; set; } = string.Empty;

    /// <summary>
    /// Message under the address field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? AddressError { get; set; }

    /// <summary>
    /// City of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string City { get; set; } = string.Empty;

    /// <summary>
    /// Message under the city field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? CityError { get; set; }

    /// <summary>
    /// Province of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string Province { get; set; } = string.Empty;

    /// <summary>
    /// Message under the province field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? ProvinceError { get; set; }

    /// <summary>
    /// Postal code of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string PostalCode { get; set; } = string.Empty;

    /// <summary>
    /// Message under the postal code field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? PostalCodeError { get; set; }

    /// <summary>
    /// Person to contact at the donor.
    /// </summary>
    [ObservableProperty]
    public partial string ContactPerson { get; set; } = string.Empty;

    /// <summary>
    /// Message under the contact person field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? ContactPersonError { get; set; }

    /// <summary>
    /// Email of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string Email { get; set; } = string.Empty;

    /// <summary>
    /// Message under the email field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? EmailError { get; set; }

    /// <summary>
    /// Phone number of the donor.
    /// </summary>
    [ObservableProperty]
    public partial string Phone { get; set; } = string.Empty;

    /// <summary>
    /// Message under the phone field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? PhoneError { get; set; }

    /// <summary>
    /// Free notes about the donor.
    /// </summary>
    [ObservableProperty]
    public partial string Notes { get; set; } = string.Empty;

    /// <summary>
    /// Message under the notes field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? NotesError { get; set; }

    /// <summary>
    /// Code of the donor in Business Central.
    /// </summary>
    [ObservableProperty]
    public partial string BusinessCentralCode { get; set; } = string.Empty;

    /// <summary>
    /// Message under the Business Central code field, or null.
    /// </summary>
    [ObservableProperty]
    public partial string? BusinessCentralCodeError { get; set; }

    /// <summary>
    /// <c>true</c> while a donor is being loaded or saved. New and Save wait for it, so two answers cannot mix in the form.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(NewCommand))]
    [NotifyCanExecuteChangedFor(nameof(SaveCommand))]
    public partial bool IsBusy { get; set; }

    /// <summary>
    /// Tells whether New and Save can run.
    /// </summary>
    /// <returns><c>true</c> when no donor is being loaded or saved.</returns>
    private bool CanEdit() => !IsBusy;

    /// <summary>
    /// Loads the donor given to the page, if any. If it cannot be loaded, the form stays empty,
    /// so a save creates a new donor instead of changing another one.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand]
    private async Task LoadAsync(CancellationToken cancellationToken)
    {
        if (_donorId is not { } id)
        {
            return;
        }

        ClearErrors();
        StatusMessage = null;
        IsBusy = true;
        try
        {
            var result = await _apiClient.GetDonorAsync(id, cancellationToken);
            if (result.Status != DonorResultStatus.Success)
            {
                Fill(null);
            }

            Show(result, null);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Goes back to the donor list.
    /// </summary>
    [RelayCommand]
    private void Back() => _back();

    /// <summary>
    /// Empties the form to create a new donor.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private void New()
    {
        ClearErrors();
        Fill(null);
        StatusMessage = null;
    }

    /// <summary>
    /// Creates the donor, or saves the changes when a donor is open.
    /// </summary>
    /// <param name="cancellationToken">Cancelled when the user leaves the page.</param>
    [RelayCommand(CanExecute = nameof(CanEdit))]
    private async Task SaveAsync(CancellationToken cancellationToken)
    {
        ClearErrors();
        StatusMessage = null;
        var request = new DonorRequest(
            Name,
            Type,
            Address,
            City,
            Province,
            PostalCode,
            ContactPerson,
            Email,
            Phone,
            Notes,
            BusinessCentralCode);

        IsBusy = true;
        try
        {
            var result = CurrentDonorId is { } id
                ? await _apiClient.UpdateDonorAsync(id, request, cancellationToken)
                : await _apiClient.CreateDonorAsync(request, cancellationToken);
            Show(result, CurrentDonorId is null ? "Le donateur a été ajouté." : "Les changements ont été enregistrés.");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Shows the answer of the API: fills the form on success, or shows why the request failed.
    /// </summary>
    /// <param name="result">Answer of the API.</param>
    /// <param name="successMessage">Message shown when the request succeeded, or null for none.</param>
    private void Show(DonorResult result, string? successMessage)
    {
        HasFailed = result.Status != DonorResultStatus.Success;
        switch (result.Status)
        {
            case DonorResultStatus.Success:
                Fill(result.Donor);
                StatusMessage = successMessage;
                break;
            case DonorResultStatus.Invalid:
                var otherMessages = new List<string>();
                foreach (var (field, messages) in result.Errors)
                {
                    var message = string.Join(" ", messages);
                    if (!SetError(field, message))
                    {
                        otherMessages.Add(message);
                    }
                }

                otherMessages.Insert(0, "Certains champs sont à corriger.");
                StatusMessage = string.Join(" ", otherMessages);
                break;
            case DonorResultStatus.NotFound:
                StatusMessage = "Ce donateur n'existe plus. Revenez à la liste pour le chercher de nouveau.";
                break;
            case DonorResultStatus.Conflict:
                BusinessCentralCodeError = "Un autre donateur utilise déjà ce code Business Central.";
                StatusMessage = "Certains champs sont à corriger.";
                break;
            case DonorResultStatus.Unauthorized:
                StatusMessage = "Connectez-vous pour gérer les donateurs.";
                break;
            case DonorResultStatus.Forbidden:
                StatusMessage = "Votre rôle ne permet pas d'ajouter ou de modifier un donateur.";
                break;
            default:
                StatusMessage = "Le serveur ne répond pas. Vérifiez votre connexion Internet, puis réessayez.";
                break;
        }
    }

    /// <summary>
    /// Puts a donor in the form, or empties the form when <paramref name="donor"/> is null.
    /// </summary>
    /// <param name="donor">Donor to show, or null for a new donor.</param>
    private void Fill(DonorDto? donor)
    {
        CurrentDonorId = donor?.Id;
        Name = donor?.Name ?? string.Empty;
        Type = donor?.Type;
        Address = donor?.Address ?? string.Empty;
        City = donor?.City ?? string.Empty;
        Province = donor?.Province ?? string.Empty;
        PostalCode = donor?.PostalCode ?? string.Empty;
        ContactPerson = donor?.ContactPerson ?? string.Empty;
        Email = donor?.Email ?? string.Empty;
        Phone = donor?.Phone ?? string.Empty;
        Notes = donor?.Notes ?? string.Empty;
        BusinessCentralCode = donor?.BusinessCentralCode ?? string.Empty;
    }

    /// <summary>
    /// Shows a message under the field the API named.
    /// </summary>
    /// <param name="field">Name of the field, as in <see cref="DonorRequest"/>.</param>
    /// <param name="message">Message to show.</param>
    /// <returns><c>false</c> when no field of the form has this name, such as <c>$.name</c> from the API's JSON reader.</returns>
    private bool SetError(string field, string message)
    {
        switch (field)
        {
            case nameof(DonorRequest.Name): NameError = message; break;
            case nameof(DonorRequest.Type): TypeError = message; break;
            case nameof(DonorRequest.Address): AddressError = message; break;
            case nameof(DonorRequest.City): CityError = message; break;
            case nameof(DonorRequest.Province): ProvinceError = message; break;
            case nameof(DonorRequest.PostalCode): PostalCodeError = message; break;
            case nameof(DonorRequest.ContactPerson): ContactPersonError = message; break;
            case nameof(DonorRequest.Email): EmailError = message; break;
            case nameof(DonorRequest.Phone): PhoneError = message; break;
            case nameof(DonorRequest.Notes): NotesError = message; break;
            case nameof(DonorRequest.BusinessCentralCode): BusinessCentralCodeError = message; break;
            default: return false;
        }

        return true;
    }

    /// <summary>
    /// Removes every field message.
    /// </summary>
    private void ClearErrors()
    {
        NameError = null;
        TypeError = null;
        AddressError = null;
        CityError = null;
        ProvinceError = null;
        PostalCodeError = null;
        ContactPersonError = null;
        EmailError = null;
        PhoneError = null;
        NotesError = null;
        BusinessCentralCodeError = null;
    }
}
