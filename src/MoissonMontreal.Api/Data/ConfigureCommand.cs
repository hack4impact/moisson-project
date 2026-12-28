using System.ComponentModel;
using System.Diagnostics;
using System.Text;

using Npgsql;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// "MoissonMontreal.Api configure": asks the password of the database, checks it, then saves it for the service of this computer.
/// The password is typed on the screen, or sent on the standard input when IT configures many computers.
/// </summary>
public static class ConfigureCommand
{
    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="connection">Connection of the installed application.</param>
    /// <returns>Exit code: 0 when the computer is connected.</returns>
    public static async Task<int> RunAsync(DatabaseConnection connection)
    {
        var interactive = !Console.IsInputRedirected;
        if (interactive && !Environment.IsPrivilegedProcess)
        {
            return RunAsAdministrator();
        }

        if (interactive)
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.Title = "Moisson Montréal - Connexion à la base de données";
            Console.WriteLine("Entrez le mot de passe de la base de données (compte moisson_app), puis appuyez sur Entrée.");
        }

        while (true)
        {
            var password = interactive ? ReadHidden() : Console.In.ReadLine()?.Trim() ?? "";
            var error = await TryAsync(connection, password);
            Console.WriteLine(error ?? "Ce poste est connecté. L'application est prête.");
            if (error is null || !interactive)
            {
                if (interactive)
                {
                    Console.WriteLine("Appuyez sur Entrée pour fermer.");
                    Console.ReadLine();
                }

                return error is null ? 0 : 1;
            }
        }
    }

    private static async Task<string?> TryAsync(DatabaseConnection connection, string password)
    {
        if (password.Length == 0)
        {
            return "Le mot de passe est vide. Réessayez, ou fermez cette fenêtre.";
        }

        try
        {
            await using var database = new NpgsqlConnection(connection.WithPassword(password));
            await database.OpenAsync();
            connection.SavePassword(password);
            return null;
        }
        catch (NpgsqlException exception)
        {
            return $"La connexion a échoué : {exception.Message}\nVérifiez le mot de passe et la connexion Internet, puis réessayez.";
        }
        catch (Exception exception) when (exception is UnauthorizedAccessException or IOException)
        {
            return $"Le mot de passe n'a pas pu être enregistré : {exception.Message}";
        }
    }

    private static int RunAsAdministrator()
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(Environment.ProcessPath!, "configure") { UseShellExecute = true, Verb = "runas" })!;
            process.WaitForExit();
            return process.ExitCode;
        }
        catch (Win32Exception)
        {
            Console.WriteLine("Un compte administrateur de Windows est nécessaire.");
            return 1;
        }
    }

    private static string ReadHidden()
    {
        var password = new StringBuilder();
        while (Console.ReadKey(intercept: true) is var key && key.Key != ConsoleKey.Enter)
        {
            if (key.Key == ConsoleKey.Backspace)
            {
                password.Length = Math.Max(0, password.Length - 1);
            }
            else if (!char.IsControl(key.KeyChar))
            {
                password.Append(key.KeyChar);
            }
        }

        return password.ToString().Trim();
    }
}
