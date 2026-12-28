using Npgsql;

namespace MoissonMontreal.Api.Data;

/// <summary>
/// Connection to the database. On an installed computer, the settings hold everything except the password, which
/// <see cref="ComputerConnector"/> gets at the first sign-in.
/// </summary>
/// <param name="configuration">Settings of the API.</param>
/// <param name="store">Keeps the password on this computer.</param>
public sealed class DatabaseConnection(IConfiguration configuration, IPasswordStore store)
{
    /// <summary>
    /// Setting that holds the path of the password file. Without it, the connection string is used as it is.
    /// </summary>
    public const string PasswordFileSetting = "Database:PasswordFile";

    private readonly bool _usesStore = !string.IsNullOrEmpty(configuration[PasswordFileSetting]);

    private readonly string _settings = configuration.GetConnectionString("Moisson")
        ?? throw new InvalidOperationException(
            "La chaîne de connexion 'Moisson' est absente. Définissez ConnectionStrings__Moisson " +
            "ou utilisez 'dotnet user-secrets'.");

    /// <summary>
    /// False on a computer that did not receive the password yet, or that cannot read it.
    /// </summary>
    public bool IsConfigured => !_usesStore || store.Read() is not null;

    /// <summary>
    /// Connection string with the password. It is read each time, so a new password works without a restart.
    /// </summary>
    public string ConnectionString => _usesStore ? WithPassword(store.Read()) : _settings;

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
    /// Saves a password after the database accepted it.
    /// </summary>
    /// <exception cref="NpgsqlException">The database refused the password or did not answer.</exception>
    public async Task SavePasswordAsync(string password, CancellationToken cancellationToken = default)
    {
        if (!_usesStore)
        {
            throw new InvalidOperationException($"The password is only saved by the installed application, with {PasswordFileSetting}.");
        }

        await using var database = new NpgsqlConnection(WithPassword(password));
        await database.OpenAsync(cancellationToken);
        store.Save(password);
    }
}
