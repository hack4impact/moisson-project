using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels.Temporary;

namespace MoissonMontreal.Desktop.Views.Temporary;

/// <summary>
/// Temporary calculation screen. Its logic is in <see cref="CalculationViewModel"/>.
/// </summary>
public partial class CalculationView : UserControl
{
    public CalculationView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Reloads the filters, lines and totals each time the tab is shown, so a new import appears.
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is CalculationViewModel viewModel)
        {
            viewModel.LoadCommand.Execute(null);
        }
    }
}
