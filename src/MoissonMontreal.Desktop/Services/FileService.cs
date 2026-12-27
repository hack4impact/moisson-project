using System;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;

namespace MoissonMontreal.Desktop.Services;

/// <summary>
/// Opens and saves files for the view models, which do not know the window.
/// </summary>
public interface IFileService
{
    /// <summary>
    /// Asks the employee for an Excel file.
    /// </summary>
    /// <returns>Path of the file, or null when none was chosen.</returns>
    Task<string?> PickExcelFileAsync();

    /// <summary>
    /// Asks where to save a file, then saves it.
    /// </summary>
    /// <param name="file">File to save.</param>
    /// <returns><c>false</c> when the employee cancelled.</returns>
    Task<bool> SaveAsync(DownloadedFile file);

    /// <summary>
    /// Opens a file in the default program of Windows, to read or print it.
    /// </summary>
    /// <param name="file">File to open.</param>
    Task OpenAsync(DownloadedFile file);
}

/// <summary>
/// Uses the dialogs of Windows. The files opened for reading hold personal information, so they are kept in a folder that is emptied
/// each time the app starts and closes.
/// </summary>
/// <param name="getWindow">Gives the main window, which owns the dialogs.</param>
public class FileService(Func<Window?> getWindow) : IFileService
{
    /// <summary>
    /// Folder of the files opened for reading.
    /// </summary>
    private static readonly string OpenedFiles = Path.Combine(Path.GetTempPath(), "MoissonMontreal");

    /// <inheritdoc/>
    public async Task<string?> PickExcelFileAsync()
    {
        if (getWindow() is not { } window)
        {
            return null;
        }

        var files = await window.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Choisir l'export de Business Central",
            AllowMultiple = false,
            FileTypeFilter = [new FilePickerFileType("Fichier Excel") { Patterns = ["*.xlsx"] }],
        });
        return files.Count > 0 ? files[0].TryGetLocalPath() : null;
    }

    /// <inheritdoc/>
    public async Task<bool> SaveAsync(DownloadedFile file)
    {
        if (getWindow() is not { } window)
        {
            return false;
        }

        var extension = Path.GetExtension(file.Name).TrimStart('.');
        var target = await window.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Enregistrer le fichier",
            SuggestedFileName = file.Name,
            DefaultExtension = extension,
            FileTypeChoices = [new FilePickerFileType($"Fichier {extension.ToUpperInvariant()}") { Patterns = [$"*.{extension}"] }],
        });
        if (target is null)
        {
            return false;
        }

        await using var stream = await target.OpenWriteAsync();
        await stream.WriteAsync(file.Content);
        return true;
    }

    /// <inheritdoc/>
    public async Task OpenAsync(DownloadedFile file)
    {
        // A new folder each time: the same receipt can still be open in the PDF reader.
        var folder = Path.Combine(OpenedFiles, Path.GetRandomFileName());
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, Path.GetFileName(file.Name));
        await File.WriteAllBytesAsync(path, file.Content);
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
    }

    /// <summary>
    /// Deletes the files opened for reading. A file still open is deleted the next time.
    /// </summary>
    public static void DeleteOpenedFiles()
    {
        if (!Directory.Exists(OpenedFiles))
        {
            return;
        }

        foreach (var folder in Directory.GetDirectories(OpenedFiles))
        {
            try
            {
                Directory.Delete(folder, recursive: true);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                // Still open in the PDF reader.
            }
        }
    }
}
