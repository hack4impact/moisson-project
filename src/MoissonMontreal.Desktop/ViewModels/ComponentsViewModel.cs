using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MoissonMontreal.Core.Dtos;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Logic of the component showcase: sample data and the few actions needed to try the components
/// (open the dialog, change the page, open a row). Nothing is sent to the API.
/// </summary>
public partial class ComponentsViewModel : ViewModelBase
{
    /// <summary>
    /// Title of the page.
    /// </summary>
    public string Title => "Components";

    /// <summary>
    /// Sample rows for the table examples.
    /// </summary>
    public IReadOnlyList<DonorSummaryDto> SampleDonors { get; } =
    [
        new(Guid.Parse("00000000-0000-0000-0000-000000000001"), "Boulangerie Saint-Laurent", "organization", "Montréal", "C-100", true),
        new(Guid.Parse("00000000-0000-0000-0000-000000000002"), "Hélène Roy", "individual", "Laval", null, true),
        new(Guid.Parse("00000000-0000-0000-0000-000000000003"), "Marché Jean-Talon", "organization", "Montréal", "C-200", true),
    ];

    /// <summary>
    /// Sample choices for the select examples.
    /// </summary>
    public IReadOnlyList<string> SampleRoles { get; } = ["Philanthropy", "Supply Director", "Finance", "Admin", "Executive Director"];

    /// <summary>
    /// Choice of the select example.
    /// </summary>
    [ObservableProperty]
    public partial string? SelectedRole { get; set; } = "Philanthropy";

    /// <summary>
    /// Row selected in the selectable table example.
    /// </summary>
    [ObservableProperty]
    public partial DonorSummaryDto? SelectedDonor { get; set; }

    /// <summary>
    /// Text typed in the field examples.
    /// </summary>
    [ObservableProperty]
    public partial string SampleText { get; set; } = string.Empty;

    /// <summary>
    /// Last thing done on the page, such as the row that was opened, so keyboard actions can be checked.
    /// </summary>
    [ObservableProperty]
    public partial string LastAction { get; set; } = "Nothing yet.";

    /// <summary>
    /// True while the dialog example is open.
    /// </summary>
    [ObservableProperty]
    public partial bool IsModalOpen { get; set; }

    /// <summary>
    /// Page of the pagination example.
    /// </summary>
    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(PreviousPageCommand), nameof(NextPageCommand))]
    public partial int Page { get; set; } = 2;

    /// <summary>
    /// Number of pages of the pagination example.
    /// </summary>
    public int TotalPages => 5;

    /// <summary>
    /// Opens the dialog example.
    /// </summary>
    [RelayCommand]
    private void OpenModal() => IsModalOpen = true;

    /// <summary>
    /// Closes the dialog example without doing anything.
    /// </summary>
    [RelayCommand]
    private void CloseModal()
    {
        IsModalOpen = false;
        LastAction = "Dialog cancelled.";
    }

    /// <summary>
    /// Closes the dialog example as if its action was confirmed.
    /// </summary>
    [RelayCommand]
    private void ConfirmModal()
    {
        IsModalOpen = false;
        LastAction = "Dialog confirmed.";
    }

    /// <summary>
    /// Shows which row of the table example was opened.
    /// </summary>
    /// <param name="donor">Row that was opened.</param>
    [RelayCommand]
    private void OpenRow(DonorSummaryDto donor) => LastAction = $"Opened {donor.Name}.";

    /// <summary>
    /// Shows that a button example was pressed.
    /// </summary>
    /// <param name="name">Name of the button.</param>
    [RelayCommand]
    private void Press(string name) => LastAction = $"Pressed {name}.";

    /// <summary>
    /// Goes to the previous page of the pagination example.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanGoToPreviousPage))]
    private void PreviousPage() => Page--;

    /// <summary>
    /// Goes to the next page of the pagination example.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanGoToNextPage))]
    private void NextPage() => Page++;

    /// <summary>
    /// Tells whether the pagination example has a page before the current one.
    /// </summary>
    /// <returns>True when the current page is not the first.</returns>
    private bool CanGoToPreviousPage() => Page > 1;

    /// <summary>
    /// Tells whether the pagination example has a page after the current one.
    /// </summary>
    /// <returns>True when the current page is not the last.</returns>
    private bool CanGoToNextPage() => Page < TotalPages;
}
