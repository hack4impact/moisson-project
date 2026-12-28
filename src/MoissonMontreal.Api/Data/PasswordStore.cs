using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Keeps the password of the database on this computer.
/// </summary>
public interface IPasswordStore
{
    /// <summary>
    /// Returns the password, or null when there is none that can be read.
    /// </summary>
    string? Read();

    /// <summary>
    /// Replaces the password.
    /// </summary>
    void Save(string password);
}

/// <summary>
/// Encrypts the password with Windows, in a file that only the service and the administrators can read.
/// </summary>
/// <param name="path">Path of the file.</param>
public sealed class WindowsPasswordStore(string path) : IPasswordStore
{
    /// <inheritdoc/>
    public string? Read()
    {
        if (!OperatingSystem.IsWindows() || !File.Exists(path))
        {
            return null;
        }

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.LocalMachine));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or CryptographicException)
        {
            return null;
        }
    }

    /// <inheritdoc/>
    public void Save(string password)
    {
        if (!OperatingSystem.IsWindows())
        {
            throw new PlatformNotSupportedException("The application is only installed on Windows.");
        }

        var folder = Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var access = new DirectorySecurity();
        access.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var account in new[] { WellKnownSidType.LocalSystemSid, WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalServiceSid })
        {
            access.AddAccessRule(new FileSystemAccessRule(
                new SecurityIdentifier(account, null), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        }

        folder.SetAccessControl(access);

        // A new file takes the access of the folder. An existing one could have kept its own.
        File.Delete(path);
        File.WriteAllBytes(path, ProtectedData.Protect(Encoding.UTF8.GetBytes(password), null, DataProtectionScope.LocalMachine));
    }
}
