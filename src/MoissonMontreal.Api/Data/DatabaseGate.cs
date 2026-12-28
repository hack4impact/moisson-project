using System.Net.Sockets;

using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using Npgsql;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Every computer runs its own API on the shared database. This refuses the requests, with a message for the employee, when the
/// computer is not connected yet, when its version does not match the database, or when the database cannot be reached.
/// Without the version check, a computer that was not updated could save data with old rules.
/// </summary>
public sealed class DatabaseGate(DatabaseConnection connection, TimeProvider clock)
{
    /// <summary>
    /// The password was never typed on this computer.
    /// </summary>
    public const string NotConfigured = "This computer is not connected to the database yet.";

    /// <summary>
    /// The database was updated and this computer was not.
    /// </summary>
    public const string ApplicationTooOld = "This version of the application is too old for the database.";

    /// <summary>
    /// This computer was updated and the database was not.
    /// </summary>
    public const string DatabaseTooOld = "The database is not updated for this version of the application.";

    /// <summary>
    /// No Internet, or the database is stopped.
    /// </summary>
    public const string Unreachable = "The database cannot be reached.";

    private static readonly TimeSpan CheckEvery = TimeSpan.FromMinutes(1);

    private DateTimeOffset _validUntil = DateTimeOffset.MinValue;

    /// <summary>
    /// Middleware, placed after the authentication so only employees reach the database.
    /// </summary>
    public async Task InvokeAsync(HttpContext context, RequestDelegate next)
    {
        if (context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        try
        {
            if (await FindProblemAsync(context) is { } problem)
            {
                await RefuseAsync(context, problem);
                return;
            }

            await next(context);
        }
        catch (Exception exception) when (!context.Response.HasStarted && IsConnectionFailure(exception))
        {
            context.RequestServices.GetRequiredService<ILogger<DatabaseGate>>().LogError(exception, "The database cannot be reached.");
            await RefuseAsync(context, Unreachable);
        }
    }

    private async Task<string?> FindProblemAsync(HttpContext context)
    {
        if (!connection.IsConfigured)
        {
            return NotConfigured;
        }

        if (clock.GetUtcNow() < _validUntil)
        {
            return null;
        }

        var database = context.RequestServices.GetRequiredService<MoissonDbContext>().Database;
        var known = database.GetMigrations().ToHashSet();
        var applied = (await database.GetAppliedMigrationsAsync(context.RequestAborted)).ToHashSet();
        if (!applied.IsSubsetOf(known))
        {
            return ApplicationTooOld;
        }

        if (!known.IsSubsetOf(applied))
        {
            return DatabaseTooOld;
        }

        _validUntil = clock.GetUtcNow() + CheckEvery;
        return null;
    }

    private static Task RefuseAsync(HttpContext context, string detail)
    {
        context.Response.Clear();
        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        return context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = StatusCodes.Status503ServiceUnavailable, Detail = detail }, options: null, "application/problem+json");
    }

    /// <summary>
    /// True for a failure of the connection itself, not for an error answered by PostgreSQL.
    /// </summary>
    private static bool IsConnectionFailure(Exception? exception) => exception switch
    {
        null or PostgresException { SqlState: not (PostgresErrorCodes.AdminShutdown or PostgresErrorCodes.CannotConnectNow or PostgresErrorCodes.TooManyConnections) } => false,
        NpgsqlException or SocketException => true,
        _ => IsConnectionFailure(exception.InnerException),
    };
}
