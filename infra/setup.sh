#!/usr/bin/env bash
# Creates everything the application needs in Google Cloud, then starts one version of it. The database is in Supabase.
# Run it once by hand, as the owner of the project, and again after a change of a setting. It changes nothing twice.
# The next versions are deployed by infra/deploy.sh. See docs/hosting/deployment.md.
#
# Settings, from environment variables:
#   PROJECT_ID             Google Cloud project, with a billing account
#   IMAGE_TAG              tag of the images to run: the full id of a commit of main
#   DATABASE_HOST          host of the Supabase session pooler: aws-<n>-ca-central-1.pooler.supabase.com
#   DATABASE_USER          user of the session pooler: postgres.<project reference>
#   DATABASE_PASSWORD      password of the database, letters and digits. Asked on the screen when it is not set
#   BACKUP_AGE_RECIPIENT   public age key that encrypts the backups
#   ALERT_EMAIL            email that receives the alert when a backup fails
#   FIRST_ADMIN_EMAIL      work email of the first Admin, only used while the application has no account
#   RECEIPT_ISSUER         JSON object with the official details printed on the receipts (default: {})
#   BACKUP_RETENTION_DAYS  default: 30, temporary value until Moisson Montréal confirms the retention
#   REGION                 default: northamerica-northeast1 (Montréal)
#   GITHUB_REPOSITORY      default: hack4impact/moisson-project
set -Eeuo pipefail

for setting in PROJECT_ID IMAGE_TAG DATABASE_HOST DATABASE_USER BACKUP_AGE_RECIPIENT ALERT_EMAIL FIRST_ADMIN_EMAIL; do
    [ -n "${!setting:-}" ] || { echo "Missing setting: ${setting}" >&2; exit 1; }
done
if [ -z "${DATABASE_PASSWORD:-}" ]; then
    read -rsp "Password of the Supabase database: " DATABASE_PASSWORD
    echo
fi
# The password is put in a connection string, where a character such as ; would end it.
[[ "${DATABASE_PASSWORD}" =~ ^[A-Za-z0-9]{16,}$ ]] \
    || { echo "The password of the database must have 16 characters or more, letters and digits only." >&2; exit 1; }
[[ "${BACKUP_AGE_RECIPIENT}" == age1* ]] || { echo "BACKUP_AGE_RECIPIENT must be the public key, which starts with age1." >&2; exit 1; }

region="${REGION:-northamerica-northeast1}"
repository="${GITHUB_REPOSITORY:-hack4impact/moisson-project}"
bucket="${PROJECT_ID}-db-backups"
images="${region}-docker.pkg.dev/${PROJECT_ID}/ghcr/${repository}"
certificate="/etc/moisson/supabase-ca.crt"
export CLOUDSDK_CORE_PROJECT="${PROJECT_ID}" CLOUDSDK_CORE_DISABLE_PROMPTS=1
work_dir="$(mktemp -d)"
trap 'rm -rf "${work_dir}"' EXIT

exists() { "$@" > /dev/null 2>&1; }

# Retries for a minute: a new service account or permission is not known everywhere at once.
retry() {
    for _ in 1 2 3 4 5; do
        if "$@" > /dev/null 2> "${work_dir}/error"; then return 0; fi
        sleep 12
    done
    cat "${work_dir}/error" >&2
    return 1
}

create_account() {
    local email="$1@${PROJECT_ID}.iam.gserviceaccount.com"
    exists gcloud iam service-accounts describe "${email}" || gcloud iam service-accounts create "$1" --display-name "$2"
}

# Adds a version of a secret only when its value changed. The value goes through standard input, never on a command line.
store_secret() {
    exists gcloud secrets describe "$1" \
        || gcloud secrets create "$1" --replication-policy user-managed --locations "${region}"
    if [ "$(gcloud secrets versions access latest --secret "$1" 2> /dev/null || true)" != "$2" ]; then
        printf '%s' "$2" | gcloud secrets versions add "$1" --data-file -
    fi
}

allow_secret() {
    retry gcloud secrets add-iam-policy-binding "$1" --role roles/secretmanager.secretAccessor \
        --member "serviceAccount:$2@${PROJECT_ID}.iam.gserviceaccount.com"
}

echo "1/6 Services and accounts"
gcloud services enable run.googleapis.com artifactregistry.googleapis.com secretmanager.googleapis.com \
    cloudscheduler.googleapis.com storage.googleapis.com monitoring.googleapis.com logging.googleapis.com \
    iam.googleapis.com iamcredentials.googleapis.com sts.googleapis.com
create_account moisson-api "API and database updates"
create_account moisson-backup "Daily backup"
create_account moisson-scheduler "Starts the daily backup"
create_account moisson-deploy "Deployments from GitHub"

echo "2/6 Images, backups folder and secrets"
# Cloud Run cannot read the GitHub Container Registry itself. This repository downloads the images from it when needed.
exists gcloud artifacts repositories describe ghcr --location "${region}" \
    || gcloud artifacts repositories create ghcr --location "${region}" --repository-format docker \
        --mode remote-repository --remote-docker-repo https://ghcr.io --description "Images of the GitHub Container Registry"
echo '[{"name": "old-images", "action": {"type": "Delete"}, "condition": {"olderThan": "60d"}},
       {"name": "recent-images", "action": {"type": "Keep"}, "mostRecentVersions": {"keepCount": 3}}]' > "${work_dir}/cleanup.json"
gcloud artifacts repositories set-cleanup-policies ghcr --location "${region}" --policy "${work_dir}/cleanup.json" --no-dry-run > /dev/null
exists gcloud storage buckets describe "gs://${bucket}" \
    || gcloud storage buckets create "gs://${bucket}" --location "${region}" --uniform-bucket-level-access --public-access-prevention
retry gcloud storage buckets add-iam-policy-binding "gs://${bucket}" --role roles/storage.objectUser \
    --member "serviceAccount:moisson-backup@${PROJECT_ID}.iam.gserviceaccount.com"
store_secret moisson-connection-string "Host=${DATABASE_HOST};Port=5432;Database=postgres;Username=${DATABASE_USER};Password=${DATABASE_PASSWORD};SSL Mode=VerifyFull;Root Certificate=${certificate};GSS Encryption Mode=Disable;Maximum Pool Size=10"
store_secret moisson-database-password "${DATABASE_PASSWORD}"
allow_secret moisson-connection-string moisson-api
allow_secret moisson-database-password moisson-backup

echo "3/6 Database"
gcloud run jobs deploy moisson-migrate --region "${region}" --image "${images}/api:${IMAGE_TAG}" --args migrate \
    --service-account "moisson-api@${PROJECT_ID}.iam.gserviceaccount.com" --memory 512Mi --max-retries 0 --task-timeout 10m \
    --set-secrets ConnectionStrings__Moisson=moisson-connection-string:latest --set-env-vars "FirstAdminEmail=${FIRST_ADMIN_EMAIL}"
gcloud run jobs execute moisson-migrate --region "${region}" --wait

echo "4/6 API"
issuer="${RECEIPT_ISSUER:-}"
[ -n "${issuer}" ] || issuer='{}'
# JSON is also valid YAML, the format that gcloud expects.
jq 'with_entries(.key |= "ReceiptIssuer__" + .) | map_values(tostring) + {ASPNETCORE_ENVIRONMENT: "Production"}' \
    <<< "${issuer}" > "${work_dir}/environment.yaml"
# Anyone can reach the address, but the API itself refuses every request without a Microsoft account that was added to it.
# One instance is enough, and it also limits what an attack could cost.
gcloud run deploy moisson-api --region "${region}" --image "${images}/api:${IMAGE_TAG}" --allow-unauthenticated \
    --service-account "moisson-api@${PROJECT_ID}.iam.gserviceaccount.com" --cpu 1 --memory 1Gi --cpu-boost \
    --min-instances 0 --max-instances 1 --port 8080 \
    --startup-probe httpGet.path=/health,httpGet.port=8080,periodSeconds=5,timeoutSeconds=5,failureThreshold=24 \
    --set-secrets ConnectionStrings__Moisson=moisson-connection-string:latest --env-vars-file "${work_dir}/environment.yaml"

echo "5/6 Daily backup"
# 999 is the postgres user of the image, which writes the backups.
gcloud run jobs deploy moisson-backup --region "${region}" --image "${images}/db-backup:${IMAGE_TAG}" \
    --service-account "moisson-backup@${PROJECT_ID}.iam.gserviceaccount.com" --memory 512Mi --max-retries 1 --task-timeout 30m \
    --clear-volumes --clear-volume-mounts \
    --add-volume "name=backups,type=cloud-storage,bucket=${bucket},mount-options=uid=999;gid=999" \
    --add-volume-mount volume=backups,mount-path=/backups \
    --set-secrets PGPASSWORD=moisson-database-password:latest \
    --set-env-vars "PGHOST=${DATABASE_HOST},PGPORT=5432,PGUSER=${DATABASE_USER},PGDATABASE=postgres,PGSSLMODE=verify-full,PGSSLROOTCERT=${certificate},BACKUP_DIRECTORY=/backups,BACKUP_AGE_RECIPIENT=${BACKUP_AGE_RECIPIENT},BACKUP_RETENTION_DAYS=${BACKUP_RETENTION_DAYS:-30}"
retry gcloud run jobs add-iam-policy-binding moisson-backup --region "${region}" --role roles/run.invoker \
    --member "serviceAccount:moisson-scheduler@${PROJECT_ID}.iam.gserviceaccount.com"
action=create
if exists gcloud scheduler jobs describe moisson-backup --location "${region}"; then action=update; fi
gcloud scheduler jobs "${action}" http moisson-backup --location "${region}" --schedule "0 2 * * *" --time-zone America/Toronto \
    --uri "https://run.googleapis.com/v2/projects/${PROJECT_ID}/locations/${region}/jobs/moisson-backup:run" --http-method POST \
    --oauth-service-account-email "moisson-scheduler@${PROJECT_ID}.iam.gserviceaccount.com"

channel="$(gcloud beta monitoring channels list --filter 'displayName="Moisson alerts"' --format 'value(name)' | head -1)"
if [ -z "${channel}" ]; then
    channel="$(gcloud beta monitoring channels create --display-name "Moisson alerts" --type email \
        --channel-labels "email_address=${ALERT_EMAIL}" --format 'value(name)')"
fi
if [ -z "$(gcloud monitoring policies list --filter 'displayName="Database backup failed"' --format 'value(name)')" ]; then
    # Reports a backup that failed, and a backup that could not be started.
    jq --null-input --arg channel "${channel}" '{
        displayName: "Database backup failed", combiner: "OR", notificationChannels: [$channel],
        alertStrategy: {notificationRateLimit: {period: "3600s"}, autoClose: "86400s"},
        documentation: {mimeType: "text/markdown", content: "Read the logs of the job moisson-backup in Cloud Run, then docs/hosting/backup-restore.md."},
        conditions: [{displayName: "Error of the backup or of its schedule", conditionMatchedLog: {filter:
            "(resource.type=\"cloud_run_job\" AND resource.labels.job_name=\"moisson-backup\" AND (severity>=ERROR OR textPayload:\"FAILED step=\")) OR (resource.type=\"cloud_scheduler_job\" AND resource.labels.job_id=\"moisson-backup\" AND severity>=ERROR)"}}]}' \
        > "${work_dir}/alert.json"
    gcloud monitoring policies create --policy-from-file "${work_dir}/alert.json"
fi

echo "6/6 Deployments from GitHub"
# GitHub proves which repository and branch is running, so no Google key is stored in it.
number="$(gcloud projects describe "${PROJECT_ID}" --format 'value(projectNumber)')"
pool="projects/${number}/locations/global/workloadIdentityPools/github"
exists gcloud iam workload-identity-pools describe github --location global \
    || gcloud iam workload-identity-pools create github --location global --display-name GitHub
exists gcloud iam workload-identity-pools providers describe actions --location global --workload-identity-pool github \
    || gcloud iam workload-identity-pools providers create-oidc actions --location global --workload-identity-pool github \
        --issuer-uri https://token.actions.githubusercontent.com \
        --attribute-mapping "google.subject=assertion.sub,attribute.repository=assertion.repository" \
        --attribute-condition "assertion.repository == '${repository}' && assertion.ref == 'refs/heads/main'"
deployer="moisson-deploy@${PROJECT_ID}.iam.gserviceaccount.com"
retry gcloud iam service-accounts add-iam-policy-binding "${deployer}" --role roles/iam.workloadIdentityUser \
    --member "principalSet://iam.googleapis.com/${pool}/attribute.repository/${repository}"
# The deployments can change the version that runs, and cannot read the secrets or the backups themselves.
for resource in "services moisson-api" "jobs moisson-migrate" "jobs moisson-backup"; do
    read -r kind name <<< "${resource}"
    retry gcloud run "${kind}" add-iam-policy-binding "${name}" --region "${region}" --role roles/run.developer \
        --member "serviceAccount:${deployer}"
done
for account in moisson-api moisson-backup; do
    retry gcloud iam service-accounts add-iam-policy-binding "${account}@${PROJECT_ID}.iam.gserviceaccount.com" \
        --role roles/iam.serviceAccountUser --member "serviceAccount:${deployer}"
done
retry gcloud artifacts repositories add-iam-policy-binding ghcr --location "${region}" --role roles/artifactregistry.reader \
    --member "serviceAccount:${deployer}"
retry gcloud projects add-iam-policy-binding "${PROJECT_ID}" --role roles/run.viewer --member "serviceAccount:${deployer}" --condition None

echo
echo "API: $(gcloud run services describe moisson-api --region "${region}" --format 'value(status.url)')"
echo "GitHub variables of the repository:"
echo "  GCP_PROJECT_ID         ${PROJECT_ID}"
echo "  GCP_IDENTITY_PROVIDER  ${pool}/providers/actions"
