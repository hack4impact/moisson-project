using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using MoissonMontreal.Core.Dtos;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// A donor proposed while typing.
/// </summary>
/// <param name="Donor">Donor sent by the API.</param>
public record DonorOption(DonorSummaryDto Donor)
{
    /// <summary>Text written in the field once the donor is chosen.</summary>
    public override string ToString() => Donor.Name;
}

/// <summary>
/// Field that finds a donor by typing a part of the name.
/// </summary>
/// <param name="apiClient">Client used to search the donors.</param>
public partial class DonorPicker(IApiClient apiClient) : ObservableObject
{
    /// <summary>
    /// Donor chosen, or null while the text does not match one that was picked in the list.
    /// </summary>
    [ObservableProperty]
    public partial object? Selected { get; set; }

    /// <summary>
    /// Text typed.
    /// </summary>
    [ObservableProperty]
    public partial string? Text { get; set; } = string.Empty;

    /// <summary>
    /// Donor chosen, or null.
    /// </summary>
    public DonorSummaryDto? Donor => (Selected as DonorOption)?.Donor;

    /// <summary>
    /// Searches the donors for the list under the field.
    /// </summary>
    public Func<string?, CancellationToken, Task<IEnumerable<object>>> Search => async (text, cancellationToken) =>
        (await apiClient.GetDonorsAsync(text ?? string.Empty, 1, cancellationToken)).Page?.Items.Select(donor => new DonorOption(donor)) ?? [];

    /// <summary>
    /// Empties the field.
    /// </summary>
    public void Clear()
    {
        Selected = null;
        Text = string.Empty;
    }
}
