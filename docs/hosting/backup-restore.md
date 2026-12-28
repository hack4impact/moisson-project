# Database backups and restore

The database holds donations, price grids, donor records and issued tax receipts. A backup is made every day by a scheduled job, encrypted, stored outside the database server, and kept for a limited time. A backup can be restored into an empty database, and the restore checks that nothing is missing.

The scripts are in [infra/db-backup](../../infra/db-backup). They run in a Docker image built from its [Dockerfile](../../infra/db-backup/Dockerfile), the same way on a developer's machine and in production.

## How it works

A backup ([backup.sh](../../infra/db-backup/backup.sh)) does these steps, in this order:

1. **dump**: `pg_dump` saves the tables of the application (schema `public`) in the compressed custom format of PostgreSQL. Supabase keeps its own tables in other schemas, which are left out.
2. **manifest**: the number of rows of every table is read from the dump and saved next to it.
3. **encrypt**: the dump and the manifest are put in one file and encrypted with [age](https://age-encryption.org), with a public key. Only the matching private key can open it.
4. **checksum**: a SHA-256 checksum of the encrypted file is computed.
5. **store**: the encrypted file, then its checksum, are copied to the backup folder, and the copy is checked. The checksum is copied last, so a backup without its checksum is known to be incomplete.
6. **purge**: the backups older than the retention period are deleted. This only happens after a successful copy, so a failing job never deletes the last good backups.

A backup is named after the time it was made, in UTC: `moisson-20261202T070000Z.tar.age`, with `moisson-20261202T070000Z.tar.age.sha256` next to it.

A restore ([restore.sh](../../infra/db-backup/restore.sh)) does these steps, in this order:

1. **checksum**: the file must match its checksum. A damaged or incomplete backup stops here.
2. **decrypt**: the private key opens the backup. A backup changed after it was made also stops here, because age detects it.
3. **target**: the target database must have no table in the schema `public`, unless `--confirm` is given.
4. **restore**: `pg_restore` runs in a single transaction. If anything fails, nothing is changed in the target database.
5. **row counts**: every table must have the number of rows written in the manifest.

The target database is only touched at step 4, after every check that can be done without it.

## Settings

The scripts read their settings from environment variables, never from a file of the repository.

| Variable | Used by | Secret | Meaning |
| --- | --- | --- | --- |
| `PGHOST`, `PGPORT`, `PGUSER`, `PGDATABASE` | both | no | Connection to the database (standard PostgreSQL variables) |
| `PGPASSWORD` | both | **yes** | Password of the database user |
| `BACKUP_AGE_RECIPIENT` | backup | no | Public age key that encrypts the backups (starts with `age1`) |
| `BACKUP_AGE_IDENTITY` | restore | **yes** (the file) | Path of the file that holds the private age key |
| `BACKUP_DIRECTORY` | backup | no | Folder that keeps the backups |
| `BACKUP_RETENTION_DAYS` | backup | no | Days a backup is kept. **30 by default, a temporary value until Moisson Montréal confirms the retention** |

## Encryption keys

The key pair is made once, with the image:

```bash
docker build -t moisson-db-backup infra/db-backup
docker run --rm --entrypoint age-keygen moisson-db-backup
```

- The **private key** (the line that starts with `AGE-SECRET-KEY-`) goes into the shared Vaultwarden of the project, with the other keys, and nowhere else. Without it, no backup can ever be restored.
- The **public key** (the line `# public key: age1...`) is the value of `BACKUP_AGE_RECIPIENT`. It is not a secret: it can encrypt but not decrypt.

The daily job only knows the public key. Someone who reads the settings or the storage of the job still cannot read a backup.

## Restore procedure

Restore into a separate database, never directly into production. To replace production after a loss, restore into a new empty database, check it as below, then connect the computers to it.

1. **Get the private key** from Vaultwarden and save it in a file that only you can read:
   ```bash
   mkdir -p ~/restore-key && chmod 700 ~/restore-key
   # paste the private key into ~/restore-key/backup.key, then:
   chmod 600 ~/restore-key/backup.key
   ```
2. **Pick a backup.** In the private backup repository, open **Actions**, **Backup**, then the last successful run, and download its artifact. Extract the backup and its `.sha256` file into the same folder as the key.
3. **Create an empty target database**: a new Supabase project in Canada (Central), or a local PostgreSQL 17 for a test.
4. **Run the restore.** For Supabase, use the host of the session pooler and the user `postgres.<project reference>`:
   ```bash
   docker run --rm --entrypoint restore.sh \
     -e PGHOST=<host> -e PGUSER=<user> -e PGPASSWORD=<password> -e PGDATABASE=postgres \
     -e PGSSLMODE=verify-full -e PGSSLROOTCERT=/etc/moisson/supabase-ca.crt \
     -e BACKUP_AGE_IDENTITY=/keys/backup.key -v ~/restore-key:/keys:ro \
     moisson-db-backup /keys/<backup name>
   ```
   The last line must be `SUCCESS restored=<backup name> tables=<n> seconds=<s>`. Any other end means the restore did not finish: read the `FAILED` line below. For a local database without TLS, leave out the two `PGSSL` settings.
5. **To put it in production**, write its host and reference in `installer/settings.json`, then run `./installer/update-database.ps1 -NewApplicationPassword`. It creates the account of the computers and closes the Data API of Supabase on the restored tables. Publish the function `computer-password` on this project ([deployment.md](deployment.md#first-installation)), then build a new [installer](../deployment/installer.md) and install it on each computer.
6. **Delete the private key and the backup** from your machine: `rm -r ~/restore-key`.

### Restoring over a database that is not empty

`restore.sh` refuses a database that already has tables, unless `--confirm` is added after the backup name. With `--confirm`, every table of the backup is replaced. A table that exists only in the target database is kept, so for an exact copy, restore into an empty database.

## Log lines

Every run ends with one line, kept in the logs of the job:

| Line | Meaning |
| --- | --- |
| `SUCCESS backup=... bytes=... tables=... purged=... seconds=...` | The backup is stored, and `purged` old backups were deleted |
| `PURGED file=...` | One old backup file was deleted |
| `SUCCESS restored=... tables=... seconds=...` | The backup is restored and every table has the expected number of rows |
| `MISMATCH table=... expected=... actual=...` | One table does not have the number of rows of the manifest |
| `FAILED step=<step> reason=...` | The run stopped at this step. The exit code is 1 |

| Failed step | What to check |
| --- | --- |
| `settings` | A variable is missing or wrong, or a file was not found, see `missing=` or `reason=` |
| `dump`, `target` | The connection to the database: server, user, password. `no matching extensions`: the database was never migrated |
| `manifest` | `no tables found`: `PGDATABASE` points to an empty database |
| `encrypt` | `BACKUP_AGE_RECIPIENT` is not a valid public key |
| `store`, `purge` | The backup folder: free space and permission to write |
| `checksum` | The backup is damaged or incomplete: use another backup |
| `decrypt` | Wrong private key, or the backup was changed after it was made |
| `restore` | `pg_restore` failed and the target database was left unchanged. The error is printed above |
| `row counts` | The restored data does not match the backup: do not use this database |

## Measured time

Measured by the tests on a MacBook (Apple silicon), with Docker Desktop:

| Database | Backup | Restore, checks included | Encrypted file |
| --- | --- | --- | --- |
| 39 MB: 10,000 receipts, 50,000 receipt lines, 2,000 donors | 0.4 s | 0.6 s | 5.6 MB |

A restore by hand also takes the time to get the key, the backup and the target database ready. The time on the real database will be measured during the first restore test and added here.

## Tests

The tests in [tests/MoissonMontreal.Tests/DbBackup](../../tests/MoissonMontreal.Tests/DbBackup) run both scripts in the image, against PostgreSQL started by Testcontainers. The source database is built from the migrations and filled with [BackupTestData.sql](../../tests/MoissonMontreal.Tests/Fixtures/BackupTestData.sql).

```bash
dotnet test --filter "FullyQualifiedName~MoissonMontreal.Tests.DbBackup"
```

They check that a restored database is identical to the source, row by row, with its indexes and constraints, that the control totals match (issued receipts total, receipts per status, last receipt number, value of the receipt lines), that every migration is present and that the API reports it healthy. They also check every refusal above: damaged, incomplete or changed backups, the wrong key, a database that is not empty, a restore that fails halfway, and wrong settings.

## In production

The backup runs every day in a **private** GitHub repository that belongs to Moisson Montréal. GitHub is not the company that hosts the database, so losing one account does not lose both. Nothing has to stay turned on at the office.

The encrypted files are stored by GitHub outside Canada. GitHub does not have the key and cannot read them, but Moisson Montréal must accept this choice (see [law-25.md](../privacy/law-25.md)).

1. Create a private repository with the shared account of Moisson Montréal. Its free plan is enough.
2. Copy [backup-workflow.yml](../../infra/db-backup/backup-workflow.yml) to `.github/workflows/backup.yml` in this repository. It refuses to run in a public one.
3. In **Settings**, **Secrets and variables**, **Actions**, add:

   | Kind | Name | Value |
   | --- | --- | --- |
   | Variable | `DATABASE_HOST` | Host of the session pooler |
   | Variable | `DATABASE_USER` | `moisson_app.<project reference>` |
   | Variable | `BACKUP_AGE_RECIPIENT` | Public age key |
   | Secret | `DATABASE_PASSWORD` | Password of `moisson_app` |

4. In **Actions**, open **Backup**, then **Run workflow**. The files are in **Artifacts** on the page of the run, kept 30 days.

GitHub emails the person who last changed the schedule when a backup fails. Use the shared account, and look at the list from time to time: a schedule that was turned off sends nothing.

After the first backup, restore it into a separate database with the procedure above, and add the measured time to this page.
