using Microsoft.Extensions.Configuration;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Tests.Fixtures;

using Npgsql;

namespace MoissonMontreal.Tests.Api;

/// <summary>
/// Checks how a computer gets its connection to the database.
/// </summary>
public class DatabaseConnectionTests
{
    [Fact]
    public void Without_a_password_file_the_connection_string_is_used_as_it_is()
    {
        var connection = Create("Host=localhost;Username=moisson;Password=secret", null);

        Assert.True(connection.IsConfigured);
        Assert.Equal("Host=localhost;Username=moisson;Password=secret", connection.ConnectionString);
    }

    [Fact]
    public void A_computer_without_its_password_file_is_not_configured() =>
        Assert.False(Create("Host=localhost", "used").IsConfigured);

    [Fact]
    public void The_certificate_is_read_next_to_the_api()
    {
        var connection = Create("Host=localhost;Root Certificate=supabase-ca.crt", "unused");

        var certificate = new NpgsqlConnectionStringBuilder(connection.WithPassword("secret")).RootCertificate;

        Assert.Equal(Path.Combine(AppContext.BaseDirectory, "supabase-ca.crt"), certificate);
        Assert.True(File.Exists(certificate));
    }

    private static DatabaseConnection Create(string connectionString, string? passwordFile) => new(
        new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Moisson"] = connectionString,
            [DatabaseConnection.PasswordFileSetting] = passwordFile,
        }).Build(),
        new MemoryPasswordStore());
}
