using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Donor profile page screen.
/// </summary>
public partial class DonorsView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public DonorsView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Loads the donor once the page is shown on screen.
    /// </summary>
    /// <param name="e">Data of the event.</param>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is DonorsViewModel viewModel)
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
        if (DataContext is DonorsViewModel viewModel)
        {
            viewModel.LoadCommand.Cancel();
            viewModel.SaveCommand.Cancel();
        }
    }
}
