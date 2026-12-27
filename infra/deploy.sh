#!/usr/bin/env bash
# Deploys one version of the application to Google Cloud: database, then API, then backup job.
# Used by hand and by the deploy workflow, once infra/setup.sh created everything. The settings and secrets do not change.
#
# Settings, from environment variables:
#   PROJECT_ID         Google Cloud project
#   IMAGE_TAG          tag of the images to run: the full id of a commit of main
#   REGION             default: northamerica-northeast1 (Montréal)
#   GITHUB_REPOSITORY  default: hack4impact/moisson-project
set -Eeuo pipefail

for setting in PROJECT_ID IMAGE_TAG; do
    [ -n "${!setting:-}" ] || { echo "Missing setting: ${setting}" >&2; exit 1; }
done
region="${REGION:-northamerica-northeast1}"
images="${region}-docker.pkg.dev/${PROJECT_ID}/ghcr/${GITHUB_REPOSITORY:-hack4impact/moisson-project}"
export CLOUDSDK_CORE_PROJECT="${PROJECT_ID}" CLOUDSDK_CORE_DISABLE_PROMPTS=1

echo "1/3 Database"
gcloud run jobs update moisson-migrate --region "${region}" --image "${images}/api:${IMAGE_TAG}"
gcloud run jobs execute moisson-migrate --region "${region}" --wait \
    || { echo "The database was not updated. The version of the API in use was not changed." >&2; exit 1; }

# Cloud Run sends the requests to the new version only once its /health answers.
echo "2/3 API"
gcloud run services update moisson-api --region "${region}" --image "${images}/api:${IMAGE_TAG}"

echo "3/3 Backup job"
gcloud run jobs update moisson-backup --region "${region}" --image "${images}/db-backup:${IMAGE_TAG}"

url="$(gcloud run services describe moisson-api --region "${region}" --format 'value(status.url)')"
[ "$(curl --silent --max-time 60 "${url}/health" || true)" = "Healthy" ] \
    || { echo "${url}/health does not answer Healthy." >&2; exit 1; }
echo "Deployed: ${url}"
