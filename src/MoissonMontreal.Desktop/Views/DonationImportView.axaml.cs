using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Import of a Business Central export.
/// </summary>
public partial class DonationImportView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public DonationImportView()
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
        (DataContext as DonationImportViewModel)?.LoadCommand.Execute(null);
    }
}
