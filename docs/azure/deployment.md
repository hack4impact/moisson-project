# Deployment in Azure

Everything runs in one resource group, `rg-moisson`, in Canada Central. [infra/main.bicep](../../infra/main.bicep) describes the resources and [infra/deploy.sh](../../infra/deploy.sh) deploys them, by hand or from GitHub Actions.

```mermaid
flowchart LR
    App[Desktop app] -->|HTTPS| Api[API<br/>Container App]
    App -->|sign-in| Entra[Microsoft Entra ID]
    Api --> Db[(PostgreSQL 17)]
    Migrate[Migration job] --> Db
    Backup[Daily backup job] --> Db
    Backup --> Blob[(Blob Storage<br/>copy in Canada East)]
    Api --> Insights[Application Insights]
```

| Resource | Size | Why |
| --- | --- | --- |
| Container App `moisson-api` | 0.5 CPU, 1 GB, 0 to 2 replicas | Stops when nobody uses the app. The first request after a pause takes a few seconds more |
| PostgreSQL Flexible Server | B1ms, 32 GB | The smallest size. It is most of the cost |
| Container Apps jobs `moisson-migrate` and `moisson-backup` | Run a few minutes | Database updates and daily backup |
| Storage account | GRS, cool | Encrypted backups (see [backup-restore.md](backup-restore.md)) |
| Log Analytics and Application Insights | 1 GB per day at most, kept 30 days | Logs, errors and response times |

The estimated cost is about 20 USD per month. Check it in Cost Management after the first month.

The images are public on the GitHub Container Registry, like the repository. They contain no secret.

## Before the first deployment

1. **Azure subscription** of Moisson Montréal, with the Owner role for the person who deploys: the template gives the backup job its access to the storage.
2. **Age key pair** for the backups (see [Encryption keys](backup-restore.md#encryption-keys)).
3. **PostgreSQL password**: 16 characters or more, letters and digits. Keep it in the Vaultwarden of the project. `openssl rand -hex 24` gives one.
4. **Official details** printed on the receipts, as JSON. Until they are complete, the API refuses to issue a receipt and names what is missing:
   ```json
   {"LegalName": "", "Address": "", "City": "", "Province": "", "PostalCode": "", "RegistrationNumber": "", "PlaceOfIssue": "", "SignatoryName": "", "SignatoryTitle": ""}
   ```

## From GitHub Actions

Each push to `main` runs the [CI](../../.github/workflows/ci.yml). When it passes, [deploy.yml](../../.github/workflows/deploy.yml) publishes the images, then deploys them. A failing build deploys nothing.

GitHub signs in to Azure with OpenID Connect, so no Azure password is stored:

1. In Entra ID, create an app registration for GitHub, with a federated credential for this repository and the environment `production`.
2. Give it the Owner role on the resource group `rg-moisson`, created beforehand, or on the subscription.
3. In GitHub, create the environment `production`. Add required reviewers if a person must approve each deployment.
4. Add the settings:

| Name | Kind | Value |
| --- | --- | --- |
| `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID` | Variable | Identifiers of the app registration, tenant and subscription |
| `BACKUP_AGE_RECIPIENT` | Variable | Public age key |
| `ALERT_EMAIL` | Variable | Email that receives the backup alert |
| `FIRST_ADMIN_EMAIL` | Variable | Work email of the first Admin |
| `RECEIPT_ISSUER` | Variable | JSON of the official details |
| `POSTGRES_PASSWORD` | Secret | PostgreSQL password |
| `AZURE_DEPLOY_ENABLED` | Repository variable | `true`, once everything above is ready. Without it, only the images are published |

After the first run, check in the packages of the GitHub organization that `api` and `db-backup` are public. Otherwise Azure cannot download them.

## By hand

With the Azure CLI, `jq` and `curl`, from the root of the repository. The images of the commit must already be published:

```bash
az login
export IMAGE_TAG=<full id of a commit of main> POSTGRES_PASSWORD=<password> \
  BACKUP_AGE_RECIPIENT=<age1...> ALERT_EMAIL=<email> FIRST_ADMIN_EMAIL=<work email> RECEIPT_ISSUER='<json>'
./infra/deploy.sh
```

The script creates the resources, updates the database, then starts the new version and waits for `/health` to answer `Healthy`. If the database cannot be updated, it stops and the version in use keeps running.

On a new database, the migration job creates the first Admin account with `FIRST_ADMIN_EMAIL`. This person signs in first, then adds the others in Comptes. The email is ignored once an account exists.

## Going back to an earlier version

Run the script again with the `IMAGE_TAG` of the earlier commit. The database is not brought back: migrations only go forward. If the new version changed the database in a way the earlier one cannot use, restore a backup.

## Changing a secret or a setting

- **PostgreSQL password**: change the secret in GitHub, then deploy again. The server, the API and the jobs get it together.
- **Official details**: change `RECEIPT_ISSUER`, then deploy again.

## Watching the application

- Application Insights, Failures: errors, with the request that caused them.
- `az containerapp logs show --resource-group rg-moisson --name moisson-api --follow`: live logs.
- `/health`: `Healthy` when the API and its database work.

## Not tested yet

The template compiles, the images were run locally (migration, health, backup with a managed identity) and the script was run against a simulated Azure CLI. The first real deployment waits for the Azure subscription.
