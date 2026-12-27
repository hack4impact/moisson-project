#!/usr/bin/env bash
# Restores a backup made by backup.sh into a PostgreSQL database, then checks that every table has the same
# number of rows as when the backup was made.
#
# Usage: restore.sh <backup .tar.age> [--confirm]
#   <backup .tar.age>  a local file, or the name of a backup in Blob Storage if no such file exists
#   --confirm          allows replacing the tables of a database that is not empty
#
# Reads its settings from environment variables, never from this file:
#   PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE  connection to the target database (standard PostgreSQL variables)
#   BACKUP_AGE_IDENTITY                             path of the file holding the private age key
#   BACKUP_STORAGE_URL, BACKUP_STORAGE_SAS          Blob Storage container and its SAS token, to download a backup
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
backup_file="${1:-}"
confirm="${2:-}"
[ -n "${backup_file}" ] || fail "reason=no backup file given"
[ -z "${confirm}" ] || [ "${confirm}" = "--confirm" ] || fail "reason=unknown option ${confirm}"
for setting in PGHOST PGUSER PGDATABASE BACKUP_AGE_IDENTITY; do
    [ -n "${!setting:-}" ] || fail "missing=${setting}"
done

work_dir="$(mktemp -d)"
trap 'rm -rf "${work_dir}"' EXIT
trap 'log "FAILED step=${step}"; exit 1' ERR
started=$(date +%s%N)

if [ ! -f "${backup_file}" ]; then
    step="download"
    [ -n "${BACKUP_STORAGE_URL:-}" ] && [ -n "${BACKUP_STORAGE_SAS:-}" ] \
        || fail "reason=${backup_file} is not a local file and BACKUP_STORAGE_URL or BACKUP_STORAGE_SAS is not set"
    blob="$(basename "${backup_file}")"
    for file in "${blob}" "${blob}.sha256"; do
        curl --silent --show-error --fail --header "x-ms-version: 2021-08-06" --output "${work_dir}/${file}" \
            "${BACKUP_STORAGE_URL}/${file}?${BACKUP_STORAGE_SAS}" \
            || fail "reason=${file} could not be downloaded from the storage"
    done
    backup_file="${work_dir}/${blob}"
fi

step="checksum"
[ -f "${backup_file}.sha256" ] || fail "reason=checksum file ${backup_file}.sha256 not found"
(cd "$(dirname "${backup_file}")" && sha256sum --check --status "$(basename "${backup_file}").sha256") \
    || fail "reason=the backup file does not match its checksum"

step="decrypt"
age --decrypt --identity="${BACKUP_AGE_IDENTITY}" "${backup_file}" | tar --extract --directory="${work_dir}"

step="target"
tables=$(psql --no-psqlrc --tuples-only --no-align --command \
    "SELECT count(*) FROM pg_tables WHERE schemaname NOT IN ('pg_catalog', 'information_schema')")
if [ "${tables}" -gt 0 ] && [ "${confirm}" != "--confirm" ]; then
    fail "reason=the target database has ${tables} tables, add --confirm to replace them"
fi

step="restore"
pg_restore --dbname="${PGDATABASE}" --no-owner --no-acl --exit-on-error --single-transaction \
    --clean --if-exists "${work_dir}/database.dump"

step="row counts"
mismatches=0
while IFS=$'\t' read -r table expected; do
    actual=$(psql --no-psqlrc --tuples-only --no-align --command "SELECT count(*) FROM ${table}")
    if [ "${actual}" != "${expected}" ]; then
        log "MISMATCH table=${table} expected=${expected} actual=${actual}"
        mismatches=$((mismatches + 1))
    fi
done < "${work_dir}/manifest.tsv"
[ "${mismatches}" -eq 0 ] || fail "reason=${mismatches} tables do not have the expected number of rows"

log "SUCCESS restored=$(basename "${backup_file}") tables=$(wc -l < "${work_dir}/manifest.tsv") seconds=$(elapsed)"
