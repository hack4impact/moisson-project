using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels.Temporary;

namespace MoissonMontreal.Desktop.Views.Temporary;

/// <summary>
/// Temporary "To match" tab. Its logic is in <see cref="ReconciliationViewModel"/>.
/// </summary>
public partial class ReconciliationView : UserControl
{
    public ReconciliationView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Reloads the list each time the tab is shown, so items matched or imported meanwhile are up to date.
    /// </summary>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is ReconciliationViewModel viewModel)
        {
            viewModel.LoadCommand.Execute(null);
        }
    }
}
