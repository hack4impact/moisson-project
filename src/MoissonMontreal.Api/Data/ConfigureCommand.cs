using Npgsql;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// "MoissonMontreal.Api configure": saves the password of the database sent on the standard input. Only needed when the
/// function that gives it does not work. Needs a Windows administrator.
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
        try
        {
            await connection.SavePasswordAsync(Console.In.ReadLine()?.Trim() ?? "");
            Console.WriteLine("Ce poste est connecté.");
            return 0;
        }
        catch (Exception exception) when (exception is NpgsqlException or IOException or UnauthorizedAccessException)
        {
            Console.WriteLine($"Ce poste n'a pas été connecté : {exception.Message}");
            return 1;
        }
    }
}
