using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Core.Authorization;
using MoissonMontreal.Core.Entities;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Prepares the database for a version of the application.
/// </summary>
public static class DatabaseSetup
{
    /// <summary>
    /// Setting that holds the work email of the first Admin.
    /// </summary>
    public const string FirstAdminEmailSetting = "FirstAdminEmail";

    /// <summary>
    /// Setting that holds the password to give to <see cref="ApplicationRole"/>. Without it, the password does not change.
    /// </summary>
    public const string ApplicationPasswordSetting = "ApplicationPassword";

    /// <summary>
    /// Setting that holds the path of the PNG image of the signature to print on the receipts. Without it, the signature does not change.
    /// </summary>
    public const string SignatureFileSetting = "SignatureFile";

    /// <summary>
    /// Database account used by every computer. It cannot change the structure, delete a receipt or rewrite the history.
    /// </summary>
    public const string ApplicationRole = "moisson_app";

    /// <summary>
    /// Gives <see cref="ApplicationRole"/> only what the API needs. A table added later can be read and written, but nothing
    /// can be deleted from it unless it is added here. Row level security, which Supabase can turn on by itself for new tables,
    /// would hide every row from this account.
    /// </summary>
    private const string GrantApplicationAccess = """
        DO $$
        DECLARE
            item record;
        BEGIN
            IF NOT EXISTS (SELECT FROM pg_roles WHERE rolname = 'moisson_app') THEN
                RETURN;
            END IF;

            GRANT USAGE ON SCHEMA public TO moisson_app;
            REVOKE ALL ON ALL TABLES IN SCHEMA public FROM moisson_app;
            GRANT SELECT ON ALL TABLES IN SCHEMA public TO moisson_app;
            GRANT SELECT ON ALL SEQUENCES IN SCHEMA public TO moisson_app;
            FOR item IN SELECT c.relname, c.relrowsecurity FROM pg_class AS c
                WHERE c.relnamespace = 'public'::regnamespace AND c.relkind = 'r' LOOP
                IF item.relrowsecurity THEN
                    EXECUTE format('ALTER TABLE public.%I DISABLE ROW LEVEL SECURITY', item.relname);
                END IF;
                IF item.relname IN ('receipt_events', 'receipt_status_changes', 'user_account_changes', 'bc_item_mapping_changes') THEN
                    EXECUTE format('GRANT INSERT ON public.%I TO moisson_app', item.relname);
                ELSIF item.relname NOT IN ('__EFMigrationsHistory', 'roles', 'receipt_signatures') THEN
                    EXECUTE format('GRANT INSERT, UPDATE ON public.%I TO moisson_app', item.relname);
                END IF;
            END LOOP;
            GRANT DELETE ON public.prices, public.receipt_items, public.bc_item_mappings TO moisson_app;
        END $$;
        """;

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
    /// Applies the missing migrations, closes the Data API of Supabase, sets the account of the computers, then creates the first Admin if the application has no account at all.
    /// Without it, nobody could sign in to add the others. Once an account exists, the email is ignored.
    /// </summary>
    /// <param name="db">Database to prepare.</param>
    /// <param name="firstAdminEmail">Work email of the first Admin, or null to create none.</param>
    /// <param name="applicationPassword">New password of <see cref="ApplicationRole"/>, or null to keep the current one.</param>
    /// <param name="signature">PNG image of the new signature of the receipts, or null to keep the current one.</param>
    /// <param name="cancellationToken">Stops the preparation.</param>
    public static async Task RunAsync(
        MoissonDbContext db, string? firstAdminEmail, string? applicationPassword = null, byte[]? signature = null,
        CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);
        await db.Database.ExecuteSqlRawAsync(CloseSupabaseDataApi, cancellationToken);
        if (!string.IsNullOrEmpty(applicationPassword))
        {
            await SetApplicationPasswordAsync(db, applicationPassword, cancellationToken);
        }

        await db.Database.ExecuteSqlRawAsync(GrantApplicationAccess, cancellationToken);
        if (signature is not null)
        {
            await SetSignatureAsync(db, signature, cancellationToken);
        }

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

    private static ReadOnlySpan<byte> PngHeader => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    /// <summary>
    /// Adds the signature, unless it is already the current one.
    /// </summary>
    private static async Task SetSignatureAsync(MoissonDbContext db, byte[] signature, CancellationToken cancellationToken)
    {
        if (signature.Length > ReceiptSignature.ImageMaxBytes || !signature.AsSpan().StartsWith(PngHeader))
        {
            throw new InvalidOperationException($"The signature must be a PNG image of {ReceiptSignature.ImageMaxBytes / 1000} KB or less.");
        }

        var current = await db.ReceiptSignatures.AsNoTracking().OrderByDescending(s => s.Id).FirstOrDefaultAsync(cancellationToken);
        if (current is null || !current.Image.AsSpan().SequenceEqual(signature))
        {
            db.ReceiptSignatures.Add(new ReceiptSignature { Image = signature });
            await db.SaveChangesAsync(cancellationToken);
        }
    }

    /// <summary>
    /// Creates the account or changes its password. Only its SCRAM verifier is sent, so the password never appears in the logs
    /// of the server. The password itself is kept in a schema that only the owner can read, for the function that gives it to the
    /// computers (infra/supabase/functions/computer-password).
    /// </summary>
    private static async Task SetApplicationPasswordAsync(MoissonDbContext db, string password, CancellationToken cancellationToken)
    {
        if (!Regex.IsMatch(password, "^[A-Za-z0-9]{16,}$"))
        {
            throw new InvalidOperationException($"{ApplicationPasswordSetting} must have 16 characters or more, letters and digits only.");
        }

        const int iterations = 4096;
        var salt = RandomNumberGenerator.GetBytes(16);
        var salted = Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, 32);
        var storedKey = SHA256.HashData(HMACSHA256.HashData(salted, Encoding.ASCII.GetBytes("Client Key")));
        var serverKey = HMACSHA256.HashData(salted, Encoding.ASCII.GetBytes("Server Key"));
        var verifier = $"SCRAM-SHA-256${iterations}:{Convert.ToBase64String(salt)}${Convert.ToBase64String(storedKey)}:{Convert.ToBase64String(serverKey)}";

        var exists = await db.Database
            .SqlQuery<bool>($"SELECT EXISTS (SELECT FROM pg_roles WHERE rolname = {ApplicationRole}) AS \"Value\"").SingleAsync(cancellationToken);
        // The verifier only has base64 characters, ':' and '$', so it is safe inside the quotes.
#pragma warning disable EF1002
        await db.Database.ExecuteSqlRawAsync(
            $"{(exists ? "ALTER" : "CREATE")} ROLE {ApplicationRole} LOGIN PASSWORD '{verifier}'", cancellationToken);
#pragma warning restore EF1002

        await db.Database.ExecuteSqlRawAsync(
            """
            CREATE SCHEMA IF NOT EXISTS moisson_private;
            CREATE TABLE IF NOT EXISTS moisson_private.computer_password (only_row boolean PRIMARY KEY DEFAULT true CHECK (only_row), password text NOT NULL);
            """,
            cancellationToken);
        await db.Database.ExecuteSqlAsync(
            $"""
            INSERT INTO moisson_private.computer_password (password) VALUES ({password})
            ON CONFLICT (only_row) DO UPDATE SET password = excluded.password
            """,
            cancellationToken);
    }
}
