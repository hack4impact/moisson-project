using System;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Page that adds a donation: from a Business Central export, or by hand.
/// </summary>
public partial class NewDonationViewModel : ViewModelBase
{
    /// <summary>
    /// Creates the page, on the import.
    /// </summary>
    /// <param name="apiClient">Client used to call the API.</param>
    /// <param name="files">Asks for the file.</param>
    /// <param name="openReceipt">Opens the receipt prepared.</param>
    public NewDonationViewModel(IApiClient apiClient, IFileService files, Action<Guid> openReceipt)
    {
        Import = new DonationImportViewModel(apiClient, files, openReceipt);
        Manual = new ManualDonationViewModel(apiClient, openReceipt);
        Reconciliation = new ReconciliationViewModel(apiClient);
        Section = Import;
    }

    /// <summary>Import of a Business Central export.</summary>
    public DonationImportViewModel Import { get; }

    /// <summary>Donation typed by hand.</summary>
    public ManualDonationViewModel Manual { get; }

    /// <summary>Items to match to the price grid.</summary>
    public ReconciliationViewModel Reconciliation { get; }

    /// <summary>Section shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsImport))]
    [NotifyPropertyChangedFor(nameof(IsManual))]
    [NotifyPropertyChangedFor(nameof(IsReconciliation))]
    public partial ViewModelBase Section { get; set; }

    /// <summary><c>true</c> when the import is shown.</summary>
    public bool IsImport => Section == Import;

    /// <summary><c>true</c> when the donation typed by hand is shown.</summary>
    public bool IsManual => Section == Manual;

    /// <summary><c>true</c> when the items to match are shown.</summary>
    public bool IsReconciliation => Section == Reconciliation;

    /// <summary>Shows a section.</summary>
    /// <param name="section">Section to show.</param>
    [RelayCommand]
    private void Show(ViewModelBase section) => Section = section;
}
