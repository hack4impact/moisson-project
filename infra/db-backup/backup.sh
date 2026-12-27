#!/usr/bin/env bash
# Backs up the tables of the application into one encrypted file with its checksum, copies both to the backup folder,
# then deletes the backups older than the retention period. In production, this folder is a Google Cloud Storage bucket.
#
# Reads its settings from environment variables, never from this file:
#   PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE  connection to the database (standard PostgreSQL variables)
#   BACKUP_AGE_RECIPIENT                            public age key that encrypts the backup
#   BACKUP_DIRECTORY                                folder that keeps the backups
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
for setting in PGHOST PGUSER PGDATABASE BACKUP_AGE_RECIPIENT BACKUP_DIRECTORY; do
    [ -n "${!setting:-}" ] || fail "missing=${setting}"
done
[ -d "${BACKUP_DIRECTORY}" ] || fail "reason=the folder ${BACKUP_DIRECTORY} does not exist"
retention_days="${BACKUP_RETENTION_DAYS:-30}"
[[ "${retention_days}" =~ ^[1-9][0-9]*$ ]] || fail "reason=BACKUP_RETENTION_DAYS must be a whole number of days, at least 1"

work_dir="$(mktemp -d)"
trap 'rm -rf "${work_dir}"' EXIT
trap 'log "FAILED step=${step}"; exit 1' ERR

started=$(date +%s%N)
name="moisson-$(date -u +%Y%m%dT%H%M%SZ)"

# Only the application: Supabase keeps its own tables in other schemas, which belong to it.
step="dump"
pg_dump --format=custom --schema=public --extension=pg_trgm --file="${work_dir}/database.dump"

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

# The checksum is copied last: a backup without its checksum file is incomplete and restore.sh refuses it.
# The copy is then read again, to be sure that the folder holds what was sent.
step="store"
cp "${work_dir}/${name}.tar.age" "${BACKUP_DIRECTORY}/"
cp "${work_dir}/${name}.tar.age.sha256" "${BACKUP_DIRECTORY}/"
(cd "${BACKUP_DIRECTORY}" && sha256sum --check --status "${name}.tar.age.sha256")

# Runs only after a successful copy, so a failing job never deletes the last good backups.
step="purge"
oldest_kept=$(date -u --date="-${retention_days} days" +%Y%m%dT%H%M%SZ)
purged=0
for file in "${BACKUP_DIRECTORY}"/moisson-*; do
    backup="$(basename "${file}")"
    backup_date="${backup:8:16}"
    if [[ "${backup_date}" =~ ^[0-9]{8}T[0-9]{6}Z$ ]] && [[ "${backup_date}" < "${oldest_kept}" ]]; then
        rm "${file}"
        log "PURGED file=${backup}"
        purged=$((purged + 1))
    fi
done

size=$(stat --format=%s "${work_dir}/${name}.tar.age")
log "SUCCESS backup=${name}.tar.age bytes=${size} tables=$(wc -l < "${work_dir}/manifest.tsv") purged=${purged} seconds=$(elapsed)"
