using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Donor list page screen.
/// </summary>
public partial class DonorListView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public DonorListView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Loads the current page once the page is shown on screen, including when the user comes back from a donor profile.
    /// </summary>
    /// <param name="e">Data of the event.</param>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        if (DataContext is DonorListViewModel viewModel)
        {
            viewModel.LoadCommand.Execute(null);
        }
    }

    /// <summary>
    /// Stops the search and the page being loaded when the user leaves the page.
    /// </summary>
    /// <param name="e">Data of the event.</param>
    protected override void OnUnloaded(RoutedEventArgs e)
    {
        base.OnUnloaded(e);
        if (DataContext is DonorListViewModel viewModel)
        {
            viewModel.Stop();
        }
    }
}
