using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels.Temporary;

/// <summary>
/// Temporary donations area, in three tabs: import a Business Central file, match its items, and check the calculation.
/// Everything under Temporary is meant to be replaced by the screens built with the component library (#75).
/// </summary>
public class TemporaryDonationsViewModel(IApiClient apiClient) : ViewModelBase
{
    public DonationImportViewModel Import { get; } = new(apiClient);

    public ReconciliationViewModel Reconciliation { get; } = new(apiClient);

    public CalculationViewModel Calculation { get; } = new(apiClient);
}
