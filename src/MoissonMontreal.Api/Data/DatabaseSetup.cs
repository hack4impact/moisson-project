using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Prepares the database during a deployment.
/// </summary>
public static class DatabaseSetup
{
    /// <summary>
    /// Setting that holds the work email of the first Admin.
    /// </summary>
    public const string FirstAdminEmailSetting = "FirstAdminEmail";

    /// <summary>
    /// Supabase gives the roles of its public Data API access to every new table. The application does not use this API,
    /// and the data must only be read through the permissions of ours. Changes nothing on a database without these roles.
    /// </summary>
    private const string CloseSupabaseDataApi = """
        DO $$
        DECLARE
            api_role text;
        BEGIN
            FOR api_role IN SELECT rolname FROM pg_roles WHERE rolname IN ('anon', 'authenticated', 'service_role') LOOP
                EXECUTE format('REVOKE ALL ON ALL TABLES IN SCHEMA public FROM %I', api_role);
                EXECUTE format('REVOKE ALL ON ALL SEQUENCES IN SCHEMA public FROM %I', api_role);
                EXECUTE format('REVOKE ALL ON ALL FUNCTIONS IN SCHEMA public FROM %I', api_role);
                EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON TABLES FROM %I', api_role);
                EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON SEQUENCES FROM %I', api_role);
                EXECUTE format('ALTER DEFAULT PRIVILEGES IN SCHEMA public REVOKE ALL ON FUNCTIONS FROM %I', api_role);
            END LOOP;
        END $$;
        """;

    /// <summary>
    /// Applies the missing migrations, closes the Data API of Supabase, then creates the first Admin if the application has no account at all.
    /// Without it, nobody could sign in to add the others. Once an account exists, the email is ignored.
    /// </summary>
    /// <param name="db">Database to prepare.</param>
    /// <param name="firstAdminEmail">Work email of the first Admin, or null to create none.</param>
    /// <param name="cancellationToken">Stops the preparation.</param>
    public static async Task RunAsync(MoissonDbContext db, string? firstAdminEmail, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(CloseSupabaseDataApi, cancellationToken);

        var email = firstAdminEmail?.Trim();
        if (string.IsNullOrEmpty(email) || await db.Users.AnyAsync(cancellationToken))
        {
            return;
        }

        if (!email.Contains('@') || email.Length > User.EmailMaxLength)
        {
            throw new InvalidOperationException($"{FirstAdminEmailSetting} must be a work email.");
        }

        var roleId = await db.Roles.Where(r => r.Code == RoleCodes.Admin).Select(r => r.Id).SingleAsync(cancellationToken);
        db.Users.Add(new User { Email = email, DisplayName = email.Split('@')[0], RoleId = roleId });
        await db.SaveChangesAsync(cancellationToken);
    }
}
