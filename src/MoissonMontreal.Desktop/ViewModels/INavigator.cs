using MoissonMontreal.Desktop.Models;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Tabs of the main window, and the pages opened from the profile menu.
/// </summary>
public enum AppTab
{
    /// <summary>
    /// A page that belongs to no tab, such as the accounts or a new donation.
    /// </summary>
    None,

    /// <summary>
    /// Figures of the month and requests to approve.
    /// </summary>
    Home,

    /// <summary>
    /// Donor list and donor form.
    /// </summary>
    Donors,

    /// <summary>
    /// Every donation, with its receipt.
    /// </summary>
    History,

    /// <summary>
    /// Donations whose receipt is not issued yet.
    /// </summary>
    Requests,

    /// <summary>
    /// Price grid.
    /// </summary>
    Prices,
}

/// <summary>
/// Opens pages of the main window from another page.
/// </summary>
public interface INavigator
{
    /// <summary>
    /// Opens the first page of a tab.
    /// </summary>
    /// <param name="tab">Tab to open.</param>
    void Open(AppTab tab);

    /// <summary>
    /// Opens the calculation of a donation.
    /// </summary>
    /// <param name="donation">Donation to show.</param>
    /// <param name="from">Tab the Back link returns to.</param>
    void OpenCalculation(DonationRecord donation, AppTab from);

    /// <summary>
    /// Opens the preview of a receipt.
    /// </summary>
    /// <param name="donation">Donation the receipt is for.</param>
    /// <param name="from">Tab the Back link returns to.</param>
    void OpenReceipt(DonationRecord donation, AppTab from);
}
