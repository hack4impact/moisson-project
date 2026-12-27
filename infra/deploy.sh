#!/usr/bin/env bash
# Deploys one version of the application to Azure: resources, then database, then API.
# Used by hand and by the deploy workflow. Running it again with the same settings changes nothing.
#
# Settings, from environment variables:
#   IMAGE_TAG              tag of the images to run: the full id of a commit of main
#   POSTGRES_PASSWORD      password of the PostgreSQL administrator (secret, 16 characters or more, letters and digits)
#   BACKUP_AGE_RECIPIENT   public age key that encrypts the backups
#   ALERT_EMAIL            email that receives the alert when a backup fails
#   FIRST_ADMIN_EMAIL      work email of the first Admin, only used while the application has no account
#   RECEIPT_ISSUER         JSON object with the official details printed on the receipts (default: {})
#   RESOURCE_GROUP         default: rg-moisson
#   LOCATION               default: canadacentral
set -Eeuo pipefail

for setting in IMAGE_TAG POSTGRES_PASSWORD BACKUP_AGE_RECIPIENT ALERT_EMAIL FIRST_ADMIN_EMAIL; do
    [ -n "${!setting:-}" ] || { echo "Missing setting: ${setting}" >&2; exit 1; }
done
# The password is put in a connection string, where a character such as ; would end it.
[[ "${POSTGRES_PASSWORD}" =~ ^[A-Za-z0-9]{16,}$ ]] \
    || { echo "POSTGRES_PASSWORD must have 16 characters or more, letters and digits only." >&2; exit 1; }

here="$(cd "$(dirname "$0")" && pwd)"
group="${RESOURCE_GROUP:-rg-moisson}"
location="${LOCATION:-canadacentral}"

# The settings go through a file only this user can read, so no secret shows in the list of processes.
parameters="$(mktemp)"
trap 'rm -f "${parameters}"' EXIT
chmod 600 "${parameters}"
issuer="${RECEIPT_ISSUER:-}"
[ -n "${issuer}" ] || issuer='{}'
jq --null-input \
    --arg tag "${IMAGE_TAG}" --arg location "${location}" --arg password "${POSTGRES_PASSWORD}" \
    --arg recipient "${BACKUP_AGE_RECIPIENT}" --arg email "${ALERT_EMAIL}" --arg admin "${FIRST_ADMIN_EMAIL}" --argjson issuer "${issuer}" \
    '{"$schema": "https://schema.management.azure.com/schemas/2019-04-01/deploymentParameters.json#", contentVersion: "1.0.0.0",
      parameters: {imageTag: {value: $tag}, location: {value: $location}, postgresPassword: {value: $password},
        backupAgeRecipient: {value: $recipient}, alertEmail: {value: $email}, firstAdminEmail: {value: $admin}, receiptIssuer: {value: $issuer}}}' \
    > "${parameters}"

deploy() {
    az deployment group create --resource-group "${group}" --name "moisson-$1" --template-file "${here}/main.bicep" \
        --parameters "@${parameters}" --parameters deployApi="$2" --query "properties.outputs.$3.value" --output tsv
}

echo "Subscription: $(az account show --query name --output tsv)"
az group create --name "${group}" --location "${location}" --output none

echo "1/3 Resources (several minutes the first time)"
job="$(deploy resources false migrateJobName)"

echo "2/3 Database"
execution="$(az containerapp job start --resource-group "${group}" --name "${job}" --query name --output tsv)"
status="Running"
for _ in $(seq 60); do
    status="$(az containerapp job execution show --resource-group "${group}" --name "${job}" \
        --job-execution-name "${execution}" --query properties.status --output tsv)"
    case "${status}" in Succeeded | Failed | Stopped | Degraded) break ;; esac
    sleep 10
done
if [ "${status}" != "Succeeded" ]; then
    echo "The database was not updated (status: ${status}). The version of the API in use was not changed." >&2
    echo "Logs: az containerapp job logs show --resource-group ${group} --name ${job} --container migrate --execution ${execution}" >&2
    exit 1
fi

echo "3/3 API"
url="$(deploy api true apiUrl)"
for _ in $(seq 24); do
    if [ "$(curl --silent --max-time 30 "${url}/health" || true)" = "Healthy" ]; then
        echo "Deployed: ${url}"
        exit 0
    fi
    sleep 5
done
echo "${url}/health does not answer Healthy. Logs: az containerapp logs show --resource-group ${group} --name moisson-api" >&2
exit 1
