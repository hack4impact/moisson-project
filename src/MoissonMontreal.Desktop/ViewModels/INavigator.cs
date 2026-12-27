using System;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Tabs of the main window.
/// </summary>
public enum AppTab
{
    /// <summary>No tab, for a page outside the tabs.</summary>
    None,

    /// <summary>Home page.</summary>
    Home,

    /// <summary>Donors.</summary>
    Donors,

    /// <summary>Every donation and receipt.</summary>
    History,

    /// <summary>Receipts not issued yet.</summary>
    Requests,

    /// <summary>Price grid.</summary>
    Prices,
}

/// <summary>
/// Lets a page open another one, without knowing the main window.
/// </summary>
public interface INavigator
{
    /// <summary>
    /// What the signed-in employee can do.
    /// </summary>
    UserAccess Access { get; }

    /// <summary>
    /// Opens a tab.
    /// </summary>
    /// <param name="tab">Tab to open.</param>
    void Open(AppTab tab);

    /// <summary>
    /// Opens a donation with the detail of its calculation. The back button returns to the current page.
    /// </summary>
    /// <param name="receiptId">Identifier of the receipt.</param>
    void OpenReceipt(Guid receiptId);

    /// <summary>
    /// Opens the profile of a donor. The back button returns to the current page.
    /// </summary>
    /// <param name="donorId">Identifier of the donor, or null to add one.</param>
    void OpenDonor(Guid? donorId);
}
