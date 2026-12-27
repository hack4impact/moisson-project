using System.Linq;
using MoissonMontreal.Core.Authorization;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// What a role can do, to show only the useful buttons. The API checks every request again.
/// </summary>
/// <param name="Role">Code of the role, or null when it is not known.</param>
public record UserAccess(string? Role)
{
    /// <summary>Import and type donations.</summary>
    public bool CanManageDonations => Can(Permissions.ManageDonations);

    /// <summary>Add and change donors.</summary>
    public bool CanManageDonors => Can(Permissions.ManageDonors);

    /// <summary>Export the receipts to Excel.</summary>
    public bool CanExport => Can(Permissions.ExportData);

    /// <summary>Change the price grid.</summary>
    public bool CanManagePrices => Can(Permissions.ManagePriceGrid);

    /// <summary>Change the percentages of the quality classes.</summary>
    public bool CanManageQuality => Can(Permissions.ManageQualityPercentages);

    /// <summary>Manage the accounts.</summary>
    public bool CanManageAccounts => Can(Permissions.ManageAccounts);

    /// <summary>
    /// Tells whether the role has a permission.
    /// </summary>
    private bool Can(string permission) => Role is not null && Permissions.AllowedRoles[permission].Contains(Role);
}
