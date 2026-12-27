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
    /// Applies the missing migrations, then creates the first Admin if the application has no account at all.
    /// Without it, nobody could sign in to add the others. Once an account exists, the email is ignored.
    /// </summary>
    /// <param name="db">Database to prepare.</param>
    /// <param name="firstAdminEmail">Work email of the first Admin, or null to create none.</param>
    /// <param name="cancellationToken">Stops the preparation.</param>
    public static async Task RunAsync(MoissonDbContext db, string? firstAdminEmail, CancellationToken cancellationToken = default)
    {
        await db.Database.MigrateAsync(cancellationToken);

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
