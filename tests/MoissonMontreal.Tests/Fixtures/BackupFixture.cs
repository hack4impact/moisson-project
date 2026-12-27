using System.Text;

using Azure.Storage.Blobs;
using Azure.Storage.Sas;

using DotNet.Testcontainers.Builders;
using DotNet.Testcontainers.Containers;
using DotNet.Testcontainers.Images;
using DotNet.Testcontainers.Networks;

using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Tests.Docs;

using Npgsql;

using Testcontainers.Azurite;
using Testcontainers.PostgreSql;

namespace MoissonMontreal.Tests.Fixtures;

/// <summary>
/// Starts PostgreSQL, Azurite and the image of infra/db-backup on one Docker network, fills a source database from the
/// migrations and BackupTestData.sql, and makes one reference backup of it. The scripts run inside a container of the
/// image, exactly as the daily job does.
/// </summary>
public sealed class BackupFixture : IAsyncLifetime
{
    private readonly INetwork _network = new NetworkBuilder().Build();
    private readonly PostgreSqlContainer _postgres;
    private readonly AzuriteContainer _azurite;
    private readonly IFutureDockerImage _image;
    private IContainer _scripts = null!;
    private int _lastDatabase;
    private int _lastStorage;

    public BackupFixture()
    {
        _postgres = new PostgreSqlBuilder("postgres:17").WithNetwork(_network).WithNetworkAliases("postgres").Build();
        _azurite = new AzuriteBuilder("mcr.microsoft.com/azure-storage/azurite:latest")
            .WithNetwork(_network).WithNetworkAliases("azurite").WithCommand("--skipApiVersionCheck").Build();
        _image = new ImageFromDockerfileBuilder()
            .WithDockerfileDirectory(Path.Combine(RepositoryPaths.Root, "infra", "db-backup"))
            .WithName("moisson-db-backup:test")
            .WithCleanUp(false)
            .Build();
    }

    public string PublicKey { get; private set; } = "";

    public string ReferenceName { get; private set; } = "";

    public byte[] ReferenceBackup { get; private set; } = [];

    public byte[] ReferenceChecksum { get; private set; } = [];

    public ScriptResult ReferenceResult { get; private set; } = new(0, "");

    public string SourceFingerprints { get; private set; } = "";

    public async Task InitializeAsync()
    {
        await _network.CreateAsync();
        await Task.WhenAll(_postgres.StartAsync(), _azurite.StartAsync(), _image.CreateAsync());
        _scripts = new ContainerBuilder(_image).WithNetwork(_network).WithEntrypoint("sleep").WithCommand("infinity").Build();
        await _scripts.StartAsync();

        PublicKey = await CreateKeyAsync("test");
        await CreateKeyAsync("other");

        await ExecuteAsync("postgres", "CREATE DATABASE source");
        await ExecuteAsync("postgres", "CREATE DATABASE empty");
        var options = new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(ConnectionString("source")).Options;
        await using (var context = new MoissonDbContext(options))
        {
            await context.Database.MigrateAsync();
        }

        await ExecuteAsync("source", await File.ReadAllTextAsync(Path.Combine(RepositoryPaths.Root, "tests", "MoissonMontreal.Tests", "Fixtures", "BackupTestData.sql")));
        SourceFingerprints = await FingerprintsAsync("source");

        var storage = await CreateStorageAsync();
        ReferenceResult = await BackupAsync(storage);
        if (ReferenceResult.ExitCode != 0)
        {
            throw new InvalidOperationException($"the reference backup failed:\n{ReferenceResult.Output}");
        }

        ReferenceName = ReferenceResult.Value("backup");
        ReferenceBackup = await storage.ReadAsync(ReferenceName);
        ReferenceChecksum = await storage.ReadAsync(ReferenceName + ".sha256");
    }

    public async Task DisposeAsync()
    {
        await _scripts.DisposeAsync();
        await Task.WhenAll(_postgres.DisposeAsync().AsTask(), _azurite.DisposeAsync().AsTask());
        await _network.DisposeAsync();
    }

    /// <summary>
    /// Connection string of a database of the PostgreSQL container, seen from this machine.
    /// </summary>
    public string ConnectionString(string database) =>
        new NpgsqlConnectionStringBuilder(_postgres.GetConnectionString()) { Database = database }.ConnectionString;

    /// <summary>
    /// Creates an empty database with a name that no other test uses.
    /// </summary>
    public async Task<string> CreateDatabaseAsync()
    {
        var name = $"target_{Interlocked.Increment(ref _lastDatabase)}";
        await ExecuteAsync("postgres", $"CREATE DATABASE {name}");
        return name;
    }

    /// <summary>
    /// Creates an empty Blob Storage container with a name that no other test uses, and its SAS tokens.
    /// </summary>
    public async Task<TestStorage> CreateStorageAsync()
    {
        var name = $"backups-{Interlocked.Increment(ref _lastStorage)}";
        var client = new BlobContainerClient(_azurite.GetConnectionString(), name);
        await client.CreateAsync();
        var expiry = DateTimeOffset.UtcNow.AddDays(1);
        return new TestStorage(
            client,
            $"http://azurite:10000/devstoreaccount1/{name}",
            client.GenerateSasUri(BlobContainerSasPermissions.All, expiry).Query.TrimStart('?'),
            client.GenerateSasUri(BlobContainerSasPermissions.Read | BlobContainerSasPermissions.List, expiry).Query.TrimStart('?'));
    }

    /// <summary>
    /// Runs backup.sh on the source database. A setting given in <paramref name="settings"/> replaces the default one.
    /// </summary>
    public Task<ScriptResult> BackupAsync(TestStorage storage, params (string Name, string Value)[] settings)
    {
        var defaults = new Dictionary<string, string>
        {
            ["PGHOST"] = "postgres",
            ["PGUSER"] = PostgreSqlBuilder.DefaultUsername,
            ["PGPASSWORD"] = PostgreSqlBuilder.DefaultPassword,
            ["PGDATABASE"] = "source",
            ["BACKUP_AGE_RECIPIENT"] = PublicKey,
            ["BACKUP_STORAGE_URL"] = storage.Url,
            ["BACKUP_STORAGE_SAS"] = storage.Sas,
        };
        return RunAsync("backup.sh", defaults, settings, []);
    }

    /// <summary>
    /// Runs restore.sh into a database. A setting given in <paramref name="settings"/> replaces the default one.
    /// </summary>
    public Task<ScriptResult> RestoreAsync(
        string database, TestStorage storage, string[] arguments, params (string Name, string Value)[] settings)
    {
        var defaults = new Dictionary<string, string>
        {
            ["PGHOST"] = "postgres",
            ["PGUSER"] = PostgreSqlBuilder.DefaultUsername,
            ["PGPASSWORD"] = PostgreSqlBuilder.DefaultPassword,
            ["PGDATABASE"] = database,
            ["BACKUP_AGE_IDENTITY"] = "/tmp/keys/test.key",
            ["BACKUP_STORAGE_URL"] = storage.Url,
            ["BACKUP_STORAGE_SAS"] = storage.Sas,
        };
        return RunAsync("restore.sh", defaults, settings, arguments);
    }

    /// <summary>
    /// Writes a file inside the container that runs the scripts, so restore.sh can read it as a local backup. The
    /// folder is created first by the user of the image, so the scripts can also write next to the file.
    /// The folder is cut at the last '/' instead of using Path.GetDirectoryName, which gives a Windows path with
    /// backslashes when the tests run on Windows.
    /// </summary>
    public async Task WriteFileAsync(string path, byte[] content)
    {
        await ShellAsync($"mkdir -p {path[..path.LastIndexOf('/')]}");
        await _scripts.CopyAsync(content, path);
    }

    /// <summary>
    /// Runs a shell command inside the container that runs the scripts, and fails if it does not succeed.
    /// Line endings are turned into \n first: on a Windows checkout, a multi-line command written in a test file has
    /// \r\n line endings, and bash refuses the \r.
    /// </summary>
    public async Task ShellAsync(string command)
    {
        var result = await _scripts.ExecAsync(["bash", "-c", command.ReplaceLineEndings("\n")]);
        if (result.ExitCode != 0)
        {
            throw new InvalidOperationException($"{command}\n{result.Stdout}{result.Stderr}");
        }
    }

    public async Task ExecuteAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString(database));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        await command.ExecuteNonQueryAsync();
    }

    public async Task<string> QueryAsync(string database, string sql)
    {
        await using var connection = new NpgsqlConnection(ConnectionString(database));
        await connection.OpenAsync();
        await using var command = new NpgsqlCommand(sql, connection);
        return Convert.ToString(await command.ExecuteScalarAsync(), System.Globalization.CultureInfo.InvariantCulture) ?? "";
    }

    public async Task<int> TableCountAsync(string database) => int.Parse(await QueryAsync(database,
        "SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema')"));

    /// <summary>
    /// Returns one line per table with a fingerprint of all its rows, and one line for the indexes and constraints, so
    /// two databases can be compared value by value. Constraints are compared by name and type only, because
    /// PostgreSQL rewrites the text of a CHECK constraint when it restores it.
    /// </summary>
    public async Task<string> FingerprintsAsync(string database)
    {
        var lines = new StringBuilder();
        lines.AppendLine("indexes and constraints " + await QueryAsync(database, """
            SELECT md5(string_agg(definition, E'\n' ORDER BY definition)) FROM (
                SELECT indexdef AS definition FROM pg_indexes WHERE schemaname = 'public'
                UNION ALL
                SELECT conname || ' ' || contype::text FROM pg_constraint WHERE connamespace = 'public'::regnamespace) AS d
            """));
        var tables = (await QueryAsync(database,
            "SELECT string_agg(tablename, ',' ORDER BY tablename) FROM pg_tables WHERE schemaname = 'public'")).Split(',');
        foreach (var table in tables)
        {
            lines.AppendLine($"{table} " + await QueryAsync(database, $"""
                SELECT count(*) || ' rows ' || md5(coalesce(string_agg(t::text, E'\n' ORDER BY t::text), ''))
                FROM public."{table}" AS t
                """));
        }

        return lines.ToString();
    }

    /// <summary>
    /// Returns totals that the business relies on, to compare the source and a restored database.
    /// </summary>
    public async Task<string> ControlTotalsAsync(string database) => string.Join("\n",
        await QueryAsync(database, "SELECT 'issued receipts total: ' || sum(total_amount) FROM receipts WHERE status = 'Issued'"),
        await QueryAsync(database, "SELECT 'receipts per status: ' || string_agg(status || '=' || n, ' ' ORDER BY status) FROM (SELECT status, count(*) AS n FROM receipts GROUP BY status) AS s"),
        await QueryAsync(database, "SELECT 'last receipt number: ' || max(receipt_number) || ', counter: ' || (SELECT last_number FROM receipt_number_counters WHERE series = 'DEN') FROM receipts"),
        await QueryAsync(database, "SELECT 'receipt lines value: ' || sum(quantity * unit_price * quality_percent / 100) FROM receipt_items"));

    private async Task<string> CreateKeyAsync(string name)
    {
        await ShellAsync($"mkdir -p /tmp/keys && age-keygen -o /tmp/keys/{name}.key");
        var key = Encoding.UTF8.GetString(await _scripts.ReadFileAsync($"/tmp/keys/{name}.key"));
        return key.Split('\n').Single(line => line.StartsWith("# public key: ")).Replace("# public key: ", "");
    }

    private async Task<ScriptResult> RunAsync(
        string script, Dictionary<string, string> defaults, (string Name, string Value)[] settings, string[] arguments)
    {
        foreach (var (name, value) in settings)
        {
            defaults[name] = value;
        }

        var command = new List<string> { "env" };
        command.AddRange(defaults.Select(setting => $"{setting.Key}={setting.Value}"));
        command.Add(script);
        command.AddRange(arguments);
        var result = await _scripts.ExecAsync(command);
        return new ScriptResult(result.ExitCode ?? -1, result.Stdout + result.Stderr);
    }
}

/// <summary>
/// Exit code and output (standard output then errors) of backup.sh or restore.sh.
/// </summary>
public sealed record ScriptResult(long ExitCode, string Output)
{
    /// <summary>
    /// Reads a value written as name=value on the SUCCESS line, such as the name of the backup or the seconds it took.
    /// </summary>
    public string Value(string name) => Output.Split('\n').Single(line => line.Contains(" SUCCESS "))
        .Split(' ').Single(part => part.StartsWith(name + "="))[(name.Length + 1)..];
}

/// <summary>
/// A Blob Storage container of Azurite, with its URL seen from the scripts and its SAS tokens.
/// </summary>
public sealed record TestStorage(BlobContainerClient Client, string Url, string Sas, string ReadOnlySas)
{
    public async Task<List<string>> NamesAsync()
    {
        var names = new List<string>();
        await foreach (var blob in Client.GetBlobsAsync())
        {
            names.Add(blob.Name);
        }

        return names;
    }

    public async Task<byte[]> ReadAsync(string name) => (await Client.GetBlobClient(name).DownloadContentAsync()).Value.Content.ToArray();

    public Task WriteAsync(string name, byte[] content) => Client.GetBlobClient(name).UploadAsync(new BinaryData(content), overwrite: true);
}