#!/usr/bin/env bash
# Backs up the PostgreSQL database into one encrypted file with its checksum, sends both to Azure Blob Storage,
# then deletes the backups older than the retention period.
#
# Reads its settings from environment variables, never from this file:
#   PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE  connection to the database (standard PostgreSQL variables)
#   BACKUP_AGE_RECIPIENT                            public age key that encrypts the backup
#   BACKUP_STORAGE_URL                              URL of the Blob Storage container that keeps the backups
#   BACKUP_STORAGE_SAS                              SAS token that gives access to that container. Not needed in Azure,
#                                                   where the managed identity of the job is used instead
#   BACKUP_RETENTION_DAYS                           number of days a backup is kept (default: 30, temporary value)
set -Eeuo pipefail

log() {
    echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) $*"
}

# Prints the seconds since the start, with 3 decimals.
elapsed() {
    local milliseconds=$(( ($(date +%s%N) - started) / 1000000 ))
    printf '%d.%03d' $((milliseconds / 1000)) $((milliseconds % 1000))
}

fail() {
    log "FAILED step=${step} $*"
    exit 1
}

step="settings"
required=(PGHOST PGUSER PGDATABASE BACKUP_AGE_RECIPIENT BACKUP_STORAGE_URL)
# Azure gives IDENTITY_ENDPOINT and IDENTITY_HEADER to a job that has a managed identity.
[ -n "${IDENTITY_ENDPOINT:-}" ] || required+=(BACKUP_STORAGE_SAS)
for setting in "${required[@]}"; do
    [ -n "${!setting:-}" ] || fail "missing=${setting}"
done
retention_days="${BACKUP_RETENTION_DAYS:-30}"
[[ "${retention_days}" =~ ^[1-9][0-9]*$ ]] || fail "reason=BACKUP_RETENTION_DAYS must be a whole number of days, at least 1"

# Gets a token of the managed identity for Blob Storage and keeps it in a file only this user can read, so it never
# shows in the list of processes. Does nothing when a SAS token is given.
authorize() {
    [ -z "${BACKUP_STORAGE_SAS:-}" ] || return 0
    local token
    token=$(curl --silent --show-error --fail --header "X-IDENTITY-HEADER: ${IDENTITY_HEADER}" \
        "${IDENTITY_ENDPOINT}?resource=https://storage.azure.com/&api-version=2019-08-01" \
        | grep --only-matching '"access_token": *"[^"]*"' | cut --delimiter='"' --fields=4)
    [ -n "${token}" ] || fail "reason=the managed identity gave no token"
    (umask 077 && echo "Authorization: Bearer ${token}" > "${work_dir}/authorization")
}

# Sends one request to the Blob Storage container. Extra curl options can be added after the blob name.
storage() {
    local method="$1" blob="$2"
    shift 2
    curl --silent --show-error --fail --request "${method}" --header "x-ms-version: 2021-08-06" \
        --header "@${work_dir}/authorization" "$@" "${BACKUP_STORAGE_URL}/${blob}?${BACKUP_STORAGE_SAS:-}"
}

# Prints the name of every backup file in the container, one per line.
list_backups() {
    curl --silent --show-error --fail --header "x-ms-version: 2021-08-06" --header "@${work_dir}/authorization" \
        "${BACKUP_STORAGE_URL}?restype=container&comp=list&prefix=moisson-&${BACKUP_STORAGE_SAS:-}" \
        | { grep --only-matching '<Name>[^<]*</Name>' || true; } | sed 's/<[^>]*>//g'
}

work_dir="$(mktemp -d)"
: > "${work_dir}/authorization"
trap 'rm -rf "${work_dir}"' EXIT
trap 'log "FAILED step=${step}"; exit 1' ERR

started=$(date +%s%N)
name="moisson-$(date -u +%Y%m%dT%H%M%SZ)"

step="dump"
pg_dump --format=custom --file="${work_dir}/database.dump"

step="manifest"
pg_restore --data-only --file=- "${work_dir}/database.dump" \
    | awk '/^COPY /    { table = $2; rows = 0; next }
           /^\\\.$/    { print table "\t" rows; table = ""; next }
           table != "" { rows++ }' \
    > "${work_dir}/manifest.tsv"
[ -s "${work_dir}/manifest.tsv" ] || fail "reason=no tables found in database ${PGDATABASE}"

step="encrypt"
tar --create --directory="${work_dir}" database.dump manifest.tsv \
    | age --encrypt --recipient="${BACKUP_AGE_RECIPIENT}" \
    > "${work_dir}/${name}.tar.age"

step="checksum"
(cd "${work_dir}" && sha256sum "${name}.tar.age" > "${name}.tar.age.sha256")

# The checksum is sent last: a backup without its checksum file is incomplete and restore.sh refuses it.
step="upload"
authorize
storage PUT "${name}.tar.age" --header "x-ms-blob-type: BlockBlob" --upload-file "${work_dir}/${name}.tar.age"
storage PUT "${name}.tar.age.sha256" --header "x-ms-blob-type: BlockBlob" --upload-file "${work_dir}/${name}.tar.age.sha256"

# Runs only after a successful upload, so a failing job never deletes the last good backups.
step="purge"
oldest_kept=$(date -u --date="-${retention_days} days" +%Y%m%dT%H%M%SZ)
backups=$(list_backups)
purged=0
for blob in ${backups}; do
    blob_date="${blob:8:16}"
    if [[ "${blob_date}" =~ ^[0-9]{8}T[0-9]{6}Z$ ]] && [[ "${blob_date}" < "${oldest_kept}" ]]; then
        storage DELETE "${blob}"
        log "PURGED blob=${blob}"
        purged=$((purged + 1))
    fi
done

size=$(stat --format=%s "${work_dir}/${name}.tar.age")
log "SUCCESS backup=${name}.tar.age bytes=${size} tables=$(wc -l < "${work_dir}/manifest.tsv") purged=${purged} seconds=$(elapsed)"
