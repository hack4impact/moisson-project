using System;
using System.ComponentModel;
using System.IO;
using System.Threading.Tasks;
using MoissonMontreal.Desktop.Services;

namespace MoissonMontreal.Desktop.ViewModels;

/// <summary>
/// Saves and opens files, and explains in French what went wrong.
/// </summary>
public static class FileActions
{
    /// <summary>
    /// Asks where to save a file, then saves it.
    /// </summary>
    /// <param name="files">Dialogs of the system.</param>
    /// <param name="file">File to save.</param>
    /// <returns>Message to show, or null when nothing went wrong.</returns>
    public static async Task<string?> SaveAsync(IFileService files, DownloadedFile file)
    {
        try
        {
            await files.SaveAsync(file);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return "Le fichier n'a pas pu être enregistré. S'il est ouvert dans un autre programme, fermez-le, puis réessayez.";
        }
    }

    /// <summary>
    /// Opens a file in the default program.
    /// </summary>
    /// <param name="files">Dialogs of the system.</param>
    /// <param name="file">File to open.</param>
    /// <returns>Message to show, or null when nothing went wrong.</returns>
    public static async Task<string?> OpenAsync(IFileService files, DownloadedFile file)
    {
        try
        {
            await files.OpenAsync(file);
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Win32Exception)
        {
            return "Le fichier n'a pas pu être ouvert. Vérifiez qu'un lecteur de PDF est installé, ou téléchargez le fichier.";
        }
    }
}
