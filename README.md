# moisson-project
Windows desktop application for accurate donation valuation and tax receipt generation for Moisson Montréal (Montréal, QC).
## Running tests

```bash
dotnet test                                   # all tests (Docker must be running)
dotnet test --filter "Category!=Integration"  # unit tests only, no Docker needed
```

Integration tests use Testcontainers to start a disposable PostgreSQL 17 container, so Docker Desktop (or Docker Engine) must be running.

## Database backups

[infra/db-backup/backup.sh](infra/db-backup/backup.sh) backs up the database: the backup is encrypted, stored in Azure Blob Storage and kept 30 days (temporary value). In Azure, a scheduled job runs it every day. [infra/db-backup/restore.sh](infra/db-backup/restore.sh) restores it into an empty database and checks every table. Restoring a 39 MB database takes under one second.

See [docs/azure/backup-restore.md](docs/azure/backup-restore.md) for the backup and restore procedures, the settings and the measured times.


