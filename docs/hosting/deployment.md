# Hosting and deployment

The API and the backups run on Google Cloud, in Montréal. The database is a Supabase project, in Canada (Central). Both have a free plan that covers the use of Moisson Montréal. [infra/setup.sh](../../infra/setup.sh) creates everything once, and [infra/deploy.sh](../../infra/deploy.sh) deploys each new version.

```mermaid
flowchart LR
    App[Desktop app] -->|HTTPS| Api[API<br/>Cloud Run]
    App -->|sign-in| Entra[Microsoft Entra ID]
    Api --> Db[(PostgreSQL<br/>Supabase)]
    Migrate[Migration job] --> Db
    Schedule[Cloud Scheduler] --> Backup[Daily backup job]
    Backup --> Db
    Backup --> Bucket[(Cloud Storage<br/>encrypted backups)]
```

| Resource | Setting | Why |
| --- | --- | --- |
| Cloud Run service `moisson-api` | 1 CPU, 1 GB, 0 or 1 instance | Stops when nobody uses the app. The first request after a pause takes a few seconds more |
| Cloud Run jobs `moisson-migrate` and `moisson-backup` | Run a few minutes | Database updates and daily backup |
| Supabase project | Free plan, 500 MB | PostgreSQL. The other products of Supabase are not used |
| Storage bucket `<project>-db-backups` | Private, Montréal | Encrypted backups (see [backup-restore.md](backup-restore.md)) |
| Secret Manager | 2 secrets | Connection to the database. The secrets are not stored in GitHub |
| Artifact Registry `ghcr` | Keeps the 3 latest versions | Downloads the images from the GitHub Container Registry, which Cloud Run cannot read itself |

The images are public, like the repository. They contain no secret.

## Cost and limits

The expected cost is 0 to a few cents per month, for the storage of the images and backups. Google requires a credit or debit card, and refuses prepaid cards. The free plans can change, so check the bill after the first month and create a budget alert of 1 $ in Billing. This alert sends an email but does not stop the charges.

| Limit of the Supabase free plan | What it means |
| --- | --- |
| Paused after 7 days with little activity | The daily backup reads the database, which should prevent it. Supabase sends an email before a pause, and the project is restored from its dashboard |
| 500 MB | About 40 MB for 10,000 receipts. The size is in the dashboard |
| No backups | The daily backup job is the only one. Its alert must never be ignored |

If one of these limits becomes a problem, the Pro plan of Supabase removes the pause, without any change to the application. The application only needs a container and PostgreSQL, so it can also move to another host: restore a backup into the new database, then start the same image with the new connection string.

## Before the first deployment

Create the accounts with a shared email of Moisson Montréal, such as `h4i@moissonmontreal.org`, never with the account of one person. Turn on two-step verification and keep the passwords in the Vaultwarden of the project.

1. **Supabase**: create a project in **Canada (Central)**. Choose a password with 16 characters or more, letters and digits only. Turn off **Data API**: the app does not use it, and it would open the tables to the Internet. The migration job also removes the access of this API to the tables.
2. **Google Cloud**: create a project with a billing account.
3. **Age key pair** for the backups (see [Encryption keys](backup-restore.md#encryption-keys)).
4. **Official details** printed on the receipts, as JSON. Until they are complete, the API refuses to issue a receipt and names what is missing:
   ```json
   {"LegalName": "", "Address": "", "City": "", "Province": "", "PostalCode": "", "RegistrationNumber": "", "PlaceOfIssue": "", "SignatoryName": "", "SignatoryTitle": ""}
   ```

## First deployment

Open Cloud Shell in the Google Cloud console, as the owner of the project. It has every tool that the script needs. The images of the commit must already be published.

```bash
git clone https://github.com/hack4impact/moisson-project && cd moisson-project
export PROJECT_ID=<project> IMAGE_TAG=<full id of a commit of main> \
  DATABASE_HOST=<host> DATABASE_USER=postgres.<reference> \
  BACKUP_AGE_RECIPIENT=<age1...> ALERT_EMAIL=<email> FIRST_ADMIN_EMAIL=<work email> RECEIPT_ISSUER='<json>'
./infra/setup.sh
```

The host and the user are in Supabase, under **Connect**, **Session pooler**. The script asks for the password of the database, so it does not stay in the history of the terminal.

On a new database, the migration job creates the first Admin account with `FIRST_ADMIN_EMAIL`. This person signs in first, then adds the others in Comptes. The email is ignored once an account exists.

The script ends with the address of the API, used to build the [installer](../deployment/installer.md), and two values for GitHub.

## Next versions, from GitHub Actions

Each push to `main` runs the [CI](../../.github/workflows/ci.yml). When it passes, [deploy.yml](../../.github/workflows/deploy.yml) publishes the images, then deploys them. A failing build deploys nothing.

Add the two values printed by `setup.sh` as variables of the repository:

| Variable | Value |
| --- | --- |
| `GCP_PROJECT_ID` | Google Cloud project. Without it, only the images are published |
| `GCP_IDENTITY_PROVIDER` | Provider that accepts the sign-in of this repository, on `main` only |

GitHub signs in with OpenID Connect, so no Google key is stored. Its account can change the version that runs, and cannot read the secrets or the backups directly. A person who can push to `main` can still change what the application does, so keep `main` protected. Add required reviewers to the GitHub environment `production` if a person must approve each deployment.

The database is updated first. If this fails, the version of the API in use keeps running.

## Going back to an earlier version

Run `deploy.sh` in Cloud Shell with the `IMAGE_TAG` of the earlier commit:

```bash
PROJECT_ID=<project> IMAGE_TAG=<earlier commit> ./infra/deploy.sh
```

The database is not brought back: migrations only go forward. If the new version changed the database in a way the earlier one cannot use, restore a backup.

## Changing a secret or a setting

Run `setup.sh` again with every setting, including the new value. For the password of the database, change it first in Supabase, under **Database**, **Settings**. The alert email is changed in Monitoring, under **Alerting**, **Edit notification channels**.

## Watching the application

- `/health`: `Healthy` when the API and its database work.
- Logs Explorer of Google Cloud: `resource.labels.service_name="moisson-api"`. Add `jsonPayload.LogLevel="Error"` for the errors. The logs are kept 30 days.
- An email is sent when the daily backup fails or cannot be started.

## Not tested yet

The images connect to the Supabase servers with a verified certificate, the scripts of the database and of the backups are covered by the tests, and the commands of `setup.sh` and `deploy.sh` were checked by the Google Cloud CLI without an account. The first real deployment waits for the accounts.
