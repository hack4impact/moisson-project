using System.Net;
using System.Text;

using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

using MoissonMontreal.Api.Data;
using MoissonMontreal.Tests.Fixtures;

using Xunit.Abstractions;

namespace MoissonMontreal.Tests.DbBackup;

/// <summary>
/// Tests infra/db-backup/backup.sh and restore.sh end to end. Every test uses its own storage container and its own
/// target database, so the tests do not depend on each other.
/// </summary>
[Trait("Category", "Integration")]
public class BackupRestoreTests(BackupFixture fixture, ITestOutputHelper output) : IClassFixture<BackupFixture>
{
    [Fact]
    public async Task Backup_SendsTheBackupAndItsChecksumToTheStorage()
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage);

        Assert.Equal(0, result.ExitCode);
        var name = result.Value("backup");
        Assert.Matches(@"^moisson-\d{8}T\d{6}Z\.tar\.age$", name);
        Assert.Equal([name, name + ".sha256"], (await storage.NamesAsync()).Order());
    }

    [Fact]
    public async Task Backup_PurgesOnlyTheDatedBackupsOlderThanTheRetention()
    {
        var storage = await fixture.CreateStorageAsync();
        var old = BackupName(DateTime.UtcNow.AddDays(-62));
        var recent = BackupName(DateTime.UtcNow.AddDays(-17));
        string[] others = [old, old + ".sha256", recent, recent + ".sha256", "notes.txt", "moisson-latest.txt"];
        foreach (var name in others)
        {
            await storage.WriteAsync(name, [1]);
        }

        var result = await fixture.BackupAsync(storage);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("2", result.Value("purged"));
        var names = await storage.NamesAsync();
        Assert.DoesNotContain(old, names);
        Assert.DoesNotContain(old + ".sha256", names);
        Assert.Contains(recent, names);
        Assert.Contains("notes.txt", names);
        Assert.Contains("moisson-latest.txt", names);
        Assert.Contains(result.Value("backup"), names);
    }

    [Fact]
    public async Task Backup_KeepsOnlyTodaysBackups_WhenTheRetentionIsOneDay()
    {
        var storage = await fixture.CreateStorageAsync();
        var recent = BackupName(DateTime.UtcNow.AddDays(-17));
        await storage.WriteAsync(recent, [1]);

        var result = await fixture.BackupAsync(storage, ("BACKUP_RETENTION_DAYS", "1"));

        Assert.Equal(0, result.ExitCode);
        var names = await storage.NamesAsync();
        Assert.DoesNotContain(recent, names);
        Assert.Contains(result.Value("backup"), names);
    }

    [Fact]
    public async Task Backup_FailsWithoutPurging_WhenTheUploadIsRefused()
    {
        var storage = await fixture.CreateStorageAsync();
        var old = BackupName(DateTime.UtcNow.AddDays(-62));
        await storage.WriteAsync(old, [1]);

        var result = await fixture.BackupAsync(storage, ("BACKUP_STORAGE_SAS", "sv=2021-08-06&sig=wrong"));

        AssertFailedAt("upload", result);
        Assert.Equal([old], await storage.NamesAsync());
    }

    [Fact]
    public async Task Backup_FailsAtUpload_WhenTheSasTokenIsReadOnly()
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage, ("BACKUP_STORAGE_SAS", storage.ReadOnlySas));

        AssertFailedAt("upload", result);
        Assert.Empty(await storage.NamesAsync());
    }

    [Theory]
    [InlineData("PGHOST")]
    [InlineData("PGUSER")]
    [InlineData("PGDATABASE")]
    [InlineData("BACKUP_AGE_RECIPIENT")]
    [InlineData("BACKUP_STORAGE_URL")]
    [InlineData("BACKUP_STORAGE_SAS")]
    public async Task Backup_FailsAtSettings_WhenASettingIsMissing(string setting)
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage, (setting, ""));

        AssertFailedAt("settings", result, $"missing={setting}");
        Assert.Empty(await storage.NamesAsync());
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("1.5")]
    [InlineData("abc")]
    public async Task Backup_FailsAtSettings_WhenTheRetentionIsNotAWholeNumberOfDays(string days)
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage, ("BACKUP_RETENTION_DAYS", days));

        AssertFailedAt("settings", result, "BACKUP_RETENTION_DAYS must be a whole number of days");
    }

    [Fact]
    public async Task Backup_FailsAtEncrypt_WhenThePublicKeyIsInvalid()
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage, ("BACKUP_AGE_RECIPIENT", "age1notavalidkey"));

        AssertFailedAt("encrypt", result);
        Assert.Empty(await storage.NamesAsync());
    }

    [Fact]
    public async Task Backup_FailsAtManifest_WhenTheDatabaseHasNoTables()
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage, ("PGDATABASE", "empty"));

        AssertFailedAt("manifest", result, "no tables found in database empty");
        Assert.Empty(await storage.NamesAsync());
    }

    [Fact]
    public async Task Backup_FailsAtDump_WhenThePasswordIsWrong()
    {
        var storage = await fixture.CreateStorageAsync();

        var result = await fixture.BackupAsync(storage, ("PGPASSWORD", "wrong"));

        AssertFailedAt("dump", result);
        Assert.Empty(await storage.NamesAsync());
    }

    [Fact]
    public async Task Restore_RecreatesEveryRowIndexAndConstraintOfTheSource()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(fixture.SourceFingerprints, await fixture.FingerprintsAsync(database));
        output.WriteLine($"source database: {await fixture.QueryAsync("source", "SELECT pg_size_pretty(pg_database_size('source'))")}, "
            + $"{await fixture.QueryAsync("source", "SELECT count(*) FROM receipts")} receipts, "
            + $"{await fixture.QueryAsync("source", "SELECT count(*) FROM receipt_items")} receipt lines");
        output.WriteLine($"backup: {fixture.ReferenceResult.Value("seconds")} s, "
            + $"encrypted file of {long.Parse(fixture.ReferenceResult.Value("bytes")) / 1024} KB");
        output.WriteLine($"restore: {result.Value("seconds")} s, row count checks included");
    }

    [Fact]
    public async Task Restore_GivesTheSameControlTotalsAsTheSource()
    {
        var (database, storage) = await PrepareAsync();

        await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);

        var totals = await fixture.ControlTotalsAsync(database);
        Assert.Equal(await fixture.ControlTotalsAsync("source"), totals);
        output.WriteLine(totals);
    }

    [Fact]
    public async Task Restore_HasEveryMigrationOfTheApi()
    {
        var (database, storage) = await PrepareAsync();

        await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);

        var options = new DbContextOptionsBuilder<MoissonDbContext>().UseNpgsql(fixture.ConnectionString(database)).Options;
        await using var context = new MoissonDbContext(options);
        Assert.Empty(await context.Database.GetPendingMigrationsAsync());
        Assert.Equal(context.Database.GetMigrations(), await context.Database.GetAppliedMigrationsAsync());
    }

    [Fact]
    public async Task Api_ReportsHealthy_WhenItRunsOnTheRestoredDatabase()
    {
        var (database, storage) = await PrepareAsync();
        await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);
        await using var factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder => builder
            .UseEnvironment("Testing")
            .UseSetting("ConnectionStrings:Moisson", fixture.ConnectionString(database)));
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Restore_LeavesADatabaseThatIsNotEmptyUnchanged_WithoutConfirm()
    {
        var (database, storage) = await PrepareRestoredAsync();
        await fixture.ExecuteAsync(database, "UPDATE donors SET notes = 'changed after the restore' WHERE name = 'Donor 1'");
        var changed = await fixture.FingerprintsAsync(database);

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);

        AssertFailedAt("target", result, $"the target database has {await fixture.TableCountAsync("source")} tables, add --confirm to replace them");
        Assert.Equal(changed, await fixture.FingerprintsAsync(database));
    }

    [Fact]
    public async Task Restore_ChangesNothing_WhenItFailsHalfway()
    {
        var (database, storage) = await PrepareRestoredAsync();
        await fixture.ExecuteAsync(database, "UPDATE donors SET notes = 'changed after the restore' WHERE name = 'Donor 1'");
        // pg_restore drops the tables in reverse alphabetical order, so this view stops it after the other tables are dropped.
        await fixture.ExecuteAsync(database, """CREATE VIEW blocks_the_restore AS SELECT * FROM "__EFMigrationsHistory" """);
        var changed = await fixture.FingerprintsAsync(database);

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName, "--confirm"]);

        AssertFailedAt("restore", result);
        Assert.Equal(changed, await fixture.FingerprintsAsync(database));
    }

    [Fact]
    public async Task Restore_ReplacesADatabaseThatIsNotEmpty_WithConfirm()
    {
        var (database, storage) = await PrepareRestoredAsync();
        await fixture.ExecuteAsync(database, "UPDATE donors SET notes = 'changed after the restore' WHERE name = 'Donor 1'");

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName, "--confirm"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(fixture.SourceFingerprints, await fixture.FingerprintsAsync(database));
    }

    [Fact]
    public async Task Restore_KeepsATableThatIsNotInTheBackup_WithConfirm()
    {
        var (database, storage) = await PrepareRestoredAsync();
        await fixture.ExecuteAsync(database, "CREATE TABLE not_in_the_backup (id int)");

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName, "--confirm"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal("1", await fixture.QueryAsync(database, "SELECT count(*) FROM pg_tables WHERE tablename = 'not_in_the_backup'"));
    }

    [Fact]
    public async Task Restore_FailsAtDownload_WhenTheBackupIsNotInTheStorage()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(database, storage, ["moisson-20000101T000000Z.tar.age"]);

        AssertFailedAt("download", result);
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtDownload_WhenTheChecksumFileIsMissing()
    {
        var database = await fixture.CreateDatabaseAsync();
        var storage = await fixture.CreateStorageAsync();
        await storage.WriteAsync(fixture.ReferenceName, fixture.ReferenceBackup);

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);

        AssertFailedAt("download", result, $"reason={fixture.ReferenceName}.sha256 could not be downloaded");
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtChecksum_WhenTheBackupIsDamaged()
    {
        var database = await fixture.CreateDatabaseAsync();
        var storage = await fixture.CreateStorageAsync();
        await storage.WriteAsync(fixture.ReferenceName, Damaged(fixture.ReferenceBackup));
        await storage.WriteAsync(fixture.ReferenceName + ".sha256", fixture.ReferenceChecksum);

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);

        AssertFailedAt("checksum", result, "the backup file does not match its checksum");
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtDecrypt_WhenTheBackupIsDamagedAndItsChecksumRecalculated()
    {
        var database = await fixture.CreateDatabaseAsync();
        var storage = await fixture.CreateStorageAsync();
        await fixture.WriteFileAsync("/tmp/damaged/damaged.tar.age", Damaged(fixture.ReferenceBackup));
        await fixture.ShellAsync("cd /tmp/damaged && sha256sum damaged.tar.age > damaged.tar.age.sha256");

        var result = await fixture.RestoreAsync(database, storage, ["/tmp/damaged/damaged.tar.age"]);

        AssertFailedAt("decrypt", result);
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtDecrypt_WithTheWrongPrivateKey()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(
            database, storage, [fixture.ReferenceName], ("BACKUP_AGE_IDENTITY", "/tmp/keys/other.key"));

        AssertFailedAt("decrypt", result);
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_ReportsTheTable_WhenItsRowCountDiffersFromTheManifest()
    {
        var (database, storage) = await PrepareAsync();
        await fixture.WriteFileAsync("/tmp/counts/reference.tar.age", fixture.ReferenceBackup);
        await fixture.ShellAsync($"""
            cd /tmp/counts && age --decrypt --identity /tmp/keys/test.key reference.tar.age | tar --extract \
            && sed -i 's/^public.users\t.*/public.users\t999/' manifest.tsv \
            && tar --create database.dump manifest.tsv | age --encrypt --recipient {fixture.PublicKey} > wrong-counts.tar.age \
            && sha256sum wrong-counts.tar.age > wrong-counts.tar.age.sha256
            """);

        var result = await fixture.RestoreAsync(database, storage, ["/tmp/counts/wrong-counts.tar.age"]);

        AssertFailedAt("row counts", result, "1 tables do not have the expected number of rows");
        Assert.Contains("MISMATCH table=public.users expected=999 actual=20", result.Output);
    }

    [Fact]
    public async Task Restore_RestoresALocalFile()
    {
        var (database, storage) = await PrepareAsync();
        await fixture.WriteFileAsync("/tmp/local/backup.tar.age", fixture.ReferenceBackup);
        await fixture.WriteFileAsync("/tmp/local/backup.tar.age.sha256",
            Encoding.UTF8.GetBytes(Encoding.UTF8.GetString(fixture.ReferenceChecksum).Replace(fixture.ReferenceName, "backup.tar.age")));

        var result = await fixture.RestoreAsync(database, storage, ["/tmp/local/backup.tar.age"]);

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(fixture.SourceFingerprints, await fixture.FingerprintsAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtChecksum_WhenALocalFileHasNoChecksumFile()
    {
        var (database, storage) = await PrepareAsync();
        await fixture.WriteFileAsync("/tmp/no-checksum/backup.tar.age", fixture.ReferenceBackup);

        var result = await fixture.RestoreAsync(database, storage, ["/tmp/no-checksum/backup.tar.age"]);

        AssertFailedAt("checksum", result, "checksum file /tmp/no-checksum/backup.tar.age.sha256 not found");
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtSettings_WhenNoBackupIsGiven()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(database, storage, []);

        AssertFailedAt("settings", result, "no backup file given");
    }

    [Fact]
    public async Task Restore_FailsAtSettings_WhenTheOptionIsUnknown()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName, "--force"]);

        AssertFailedAt("settings", result, "unknown option --force");
        Assert.Equal(0, await fixture.TableCountAsync(database));
    }

    [Fact]
    public async Task Restore_FailsAtSettings_WhenThePrivateKeyIsMissing()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName], ("BACKUP_AGE_IDENTITY", ""));

        AssertFailedAt("settings", result, "missing=BACKUP_AGE_IDENTITY");
    }

    [Fact]
    public async Task Restore_FailsAtDownload_WhenTheBackupIsNeitherLocalNorReachable()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName], ("BACKUP_STORAGE_SAS", ""));

        AssertFailedAt("download", result, "is not a local file and BACKUP_STORAGE_URL or BACKUP_STORAGE_SAS is not set");
    }

    [Fact]
    public async Task Restore_Succeeds_WithAReadOnlySasToken()
    {
        var (database, storage) = await PrepareAsync();

        var result = await fixture.RestoreAsync(
            database, storage, [fixture.ReferenceName], ("BACKUP_STORAGE_SAS", storage.ReadOnlySas));

        Assert.Equal(0, result.ExitCode);
        Assert.Equal(fixture.SourceFingerprints, await fixture.FingerprintsAsync(database));
    }

    private static string BackupName(DateTime date) => $"moisson-{date:yyyyMMdd'T'HHmmss'Z'}.tar.age";

    private static byte[] Damaged(byte[] backup)
    {
        var damaged = backup.ToArray();
        for (var i = 30_000; i < 30_004; i++)
        {
            damaged[i] = 0xFF;
        }

        return damaged;
    }

    private static void AssertFailedAt(string step, ScriptResult result, string reason = "")
    {
        Assert.True(result.ExitCode == 1, $"expected exit code 1, got {result.ExitCode}:\n{result.Output}");
        Assert.Contains($"FAILED step={step}", result.Output);
        Assert.Contains(reason, result.Output);
    }

    /// <summary>
    /// Creates an empty target database and a storage container holding the reference backup and its checksum.
    /// </summary>
    private async Task<(string Database, TestStorage Storage)> PrepareAsync()
    {
        var database = await fixture.CreateDatabaseAsync();
        var storage = await fixture.CreateStorageAsync();
        await storage.WriteAsync(fixture.ReferenceName, fixture.ReferenceBackup);
        await storage.WriteAsync(fixture.ReferenceName + ".sha256", fixture.ReferenceChecksum);
        return (database, storage);
    }

    /// <summary>
    /// Same as <see cref="PrepareAsync"/>, with the reference backup already restored into the target database.
    /// </summary>
    private async Task<(string Database, TestStorage Storage)> PrepareRestoredAsync()
    {
        var (database, storage) = await PrepareAsync();
        var result = await fixture.RestoreAsync(database, storage, [fixture.ReferenceName]);
        Assert.True(result.ExitCode == 0, $"the reference backup could not be restored:\n{result.Output}");
        return (database, storage);
    }
}