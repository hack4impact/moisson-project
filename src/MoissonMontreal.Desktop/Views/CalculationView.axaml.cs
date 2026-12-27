using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Detail of a donation and its receipt.
/// </summary>
public partial class CalculationView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public CalculationView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Loads the data once the page is shown, including when the user comes back to it.
    /// </summary>
    /// <param name="e">Data of the event.</param>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is CalculationViewModel viewModel)
        {
            viewModel.LoadCommand.Execute(null);
        }
    }

    /// <summary>
    /// Stops the request in progress when the user leaves the page.
    /// </summary>
    /// <param name="e">Data of the event.</param>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        if (DataContext is CalculationViewModel viewModel)
        {
            viewModel.LoadCommand.Cancel();
        }
    }
}
