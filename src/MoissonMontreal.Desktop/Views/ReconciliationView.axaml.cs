using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Items to match to the price grid.
/// </summary>
public partial class ReconciliationView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public ReconciliationView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Loads the data once the section is shown.
    /// </summary>
    /// <param name="e">Data of the event.</param>
    protected override void OnLoaded(RoutedEventArgs e)
    {
        base.OnLoaded(e);
        (DataContext as ReconciliationViewModel)?.LoadCommand.Execute(null);
    }
}
