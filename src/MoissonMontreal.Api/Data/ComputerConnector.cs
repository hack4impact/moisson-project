using System.Net;
using System.Net.Http.Headers;

using Npgsql;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Connects this computer to the database when an employee signs in, so nobody has to type the password. The function
/// infra/supabase/functions/computer-password gives it only to an active account of the application.
/// </summary>
/// <param name="connection">Connection of this computer.</param>
/// <param name="configuration">Settings of the API.</param>
/// <param name="clients">Creates the HTTP client.</param>
/// <param name="logger">Log of the service.</param>
public sealed class ComputerConnector(
    DatabaseConnection connection, IConfiguration configuration, IHttpClientFactory clients, ILogger<ComputerConnector> logger)
{
    /// <summary>
    /// Setting that holds the address of the function.
    /// </summary>
    public const string PasswordUrlSetting = "Database:PasswordUrl";

    private readonly SemaphoreSlim _oneAtATime = new(1);

    /// <summary>
    /// Gets the current password with the Microsoft token of the employee, then saves it.
    /// </summary>
    /// <param name="refused">Connection string that no longer works, or null when the computer has none.</param>
    /// <param name="authorization">Authorization header of the request.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    /// <returns>200 once connected, 403 when the employee has no active account, or 503.</returns>
    public async Task<HttpStatusCode> ConnectAsync(string? refused, string? authorization, CancellationToken cancellationToken)
    {
        if (configuration[PasswordUrlSetting] is not { Length: > 0 } url || !AuthenticationHeaderValue.TryParse(authorization, out var token))
        {
            return HttpStatusCode.ServiceUnavailable;
        }

        await _oneAtATime.WaitAsync(cancellationToken);
        try
        {
            // The app sends several requests at once: another one may have just connected the computer.
            if (connection.IsConfigured && connection.ConnectionString != refused)
            {
                return HttpStatusCode.OK;
            }

            using var request = new HttpRequestMessage(HttpMethod.Post, url);
            request.Headers.Authorization = token;
            using var response = await clients.CreateClient().SendAsync(request, cancellationToken);
            if (response.StatusCode == HttpStatusCode.Forbidden)
            {
                return HttpStatusCode.Forbidden;
            }

            response.EnsureSuccessStatusCode();
            var answer = await response.Content.ReadFromJsonAsync<PasswordAnswer>(cancellationToken);
            await connection.SavePasswordAsync(answer!.Password, cancellationToken);
            logger.LogWarning("This computer is now connected to the database.");
            return HttpStatusCode.OK;
        }
        catch (Exception exception) when (exception is not OperationCanceledException || !cancellationToken.IsCancellationRequested)
        {
            logger.LogError(exception, "This computer could not be connected to the database.");
            return HttpStatusCode.ServiceUnavailable;
        }
        finally
        {
            _oneAtATime.Release();
        }
    }

    /// <summary>
    /// True when the database refused the account or its password.
    /// </summary>
    public static bool IsRefused(Exception exception) => exception.GetBaseException() is PostgresException
    {
        SqlState: PostgresErrorCodes.InvalidPassword or PostgresErrorCodes.InvalidAuthorizationSpecification,
    };

    private sealed record PasswordAnswer(string Password);
}
