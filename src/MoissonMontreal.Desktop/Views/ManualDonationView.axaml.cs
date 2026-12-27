using Avalonia.Controls;
using Avalonia.Interactivity;
using MoissonMontreal.Desktop.ViewModels;

namespace MoissonMontreal.Desktop.Views;

/// <summary>
/// Donation typed by hand.
/// </summary>
public partial class ManualDonationView : UserControl
{
    /// <summary>
    /// Creates the view and loads its XAML.
    /// </summary>
    public ManualDonationView()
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
        (DataContext as ManualDonationViewModel)?.LoadCommand.Execute(null);
    }
}
