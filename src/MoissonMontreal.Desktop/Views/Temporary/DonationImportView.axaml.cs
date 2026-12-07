using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using MoissonMontreal.Desktop.ViewModels.Temporary;

namespace MoissonMontreal.Desktop.Views.Temporary;

/// <summary>
/// Temporary import screen. Its logic is in <see cref="DonationImportViewModel"/>.
/// </summary>
public partial class DonationImportView : UserControl
{
    public DonationImportView()
    {
        InitializeComponent();
    }

    /// <summary>
    /// Opens the system file picker, which only a view can do, and gives the chosen file to the view model.
    /// </summary>
    private async void OnChooseFile(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not DonationImportViewModel viewModel || TopLevel.GetTopLevel(this) is not { } topLevel)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Export Business Central (.xlsx)",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Fichier Excel") { Patterns = ["*.xlsx"] }],
        });

        if (files.Count > 0 && files[0].TryGetLocalPath() is { } path)
        {
            viewModel.FilePath = path;
        }
    }
}
