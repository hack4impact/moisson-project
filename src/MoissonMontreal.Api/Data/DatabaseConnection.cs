using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

using Npgsql;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Connection to the database. On an installed computer, the settings hold everything except the password, which an
/// administrator types once: it is encrypted by Windows in a file that only the service and the administrators can read.
/// </summary>
/// <param name="configuration">Settings of the API.</param>
public sealed class DatabaseConnection(IConfiguration configuration)
{
    /// <summary>
    /// Setting that holds the path of the password file. Without it, the connection string is used as it is.
    /// </summary>
    public const string PasswordFileSetting = "Database:PasswordFile";

    private readonly string? _passwordFile = configuration[PasswordFileSetting] is { Length: > 0 } path
        ? Environment.ExpandEnvironmentVariables(path)
        : null;

    private readonly string _settings = configuration.GetConnectionString("Moisson")
        ?? throw new InvalidOperationException(
            "La chaîne de connexion 'Moisson' est absente. Définissez ConnectionStrings__Moisson " +
            "ou utilisez 'dotnet user-secrets'.");

    /// <summary>
    /// False on a computer where nobody typed the password yet, or where its file cannot be read.
    /// </summary>
    public bool IsConfigured => _passwordFile is null || ReadPassword() is not null;

    /// <summary>
    /// Connection string with the password. The file is read each time, so a new password works without a restart.
    /// </summary>
    public string ConnectionString => _passwordFile is null ? _settings : WithPassword(ReadPassword());

    /// <summary>
    /// Connection string of the settings with the given password.
    /// </summary>
    public string WithPassword(string? password)
    {
        var builder = new NpgsqlConnectionStringBuilder(_settings) { Password = password };
        if (!string.IsNullOrEmpty(builder.RootCertificate))
        {
            builder.RootCertificate = Path.Combine(AppContext.BaseDirectory, builder.RootCertificate);
        }

        return builder.ConnectionString;
    }

    /// <summary>
    /// Encrypts the password for this computer and saves it.
    /// </summary>
    public void SavePassword(string password)
    {
        if (!OperatingSystem.IsWindows() || _passwordFile is null)
        {
            throw new InvalidOperationException($"The password is only saved by the installed application, with {PasswordFileSetting}.");
        }

        var folder = Directory.CreateDirectory(Path.GetDirectoryName(_passwordFile)!);
        var access = new DirectorySecurity();
        access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        Allow(WellKnownSidType.LocalSystemSid, FileSystemRights.FullControl);
        Allow(WellKnownSidType.BuiltinAdministratorsSid, FileSystemRights.FullControl);
        Allow(WellKnownSidType.LocalServiceSid, FileSystemRights.ReadAndExecute);
        folder.SetAccessControl(access);

        // A new file takes the access of the folder. An existing one could have kept its own.
        File.Delete(_passwordFile);
        File.WriteAllBytes(_passwordFile, ProtectedData.Protect(Encoding.UTF8.GetBytes(password), null, DataProtectionScope.LocalMachine));

        void Allow(WellKnownSidType account, FileSystemRights rights) => access.AddAccessRule(new FileSystemAccessRule(
            new SecurityIdentifier(account, null), rights,
            InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
    }

    private string? ReadPassword()
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(_passwordFile))
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(_passwordFile), null, DataProtectionScope.LocalMachine));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }
}
