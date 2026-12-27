using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Price history screen of an item.
/// </summary>
public partial class PriceHistoryView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public PriceHistoryView()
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
        if (DataContext is PriceHistoryViewModel viewModel)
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
        if (DataContext is PriceHistoryViewModel viewModel)
        {
            viewModel.LoadCommand.Cancel();
        }
    }
}
