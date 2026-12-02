#!/usr/bin/env bash
# Backs up the PostgreSQL database into one encrypted file, with its checksum.
#
# Reads its settings from environment variables, never from this file:
#   PGHOST, PGPORT, PGUSER, PGPASSWORD, PGDATABASE  connection to the database (standard PostgreSQL variables)
#   BACKUP_AGE_RECIPIENT                            public age key that encrypts the backup
#   BACKUP_DIR                                      folder where the backup is written (default: /backups)
set -Eeuo pipefail

log() {
    echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) $*"
}

for setting in PGHOST PGUSER PGDATABASE BACKUP_AGE_RECIPIENT; do
    if [ -z "${!setting:-}" ]; then
        log "FAILED step=settings missing=${setting}"
        exit 1
    fi
done
backup_dir="${BACKUP_DIR:-/backups}"

step="start"
work_dir="$(mktemp -d)"

on_error() {
    log "FAILED step=${step}"
    rm -f "${backup_dir}/${name:-none}.tar.age.partial"
}
trap on_error ERR
trap 'rm -rf "${work_dir}"' EXIT

started=$(date +%s)
name="moisson-$(date -u +%Y%m%dT%H%M%SZ)"

step="dump"
pg_dump --format=custom --file="${work_dir}/database.dump"

step="manifest"
pg_restore --data-only --file=- "${work_dir}/database.dump" \
    | awk '/^COPY /    { table = $2; rows = 0; next }
           /^\\\.$/    { print table "\t" rows; table = ""; next }
           table != "" { rows++ }' \
    > "${work_dir}/manifest.tsv"
if [ ! -s "${work_dir}/manifest.tsv" ]; then
    log "FAILED step=manifest reason=no tables found in database ${PGDATABASE}"
    exit 1
fi

step="encrypt"
tar --create --directory="${work_dir}" database.dump manifest.tsv \
    | age --encrypt --recipient="${BACKUP_AGE_RECIPIENT}" \
    > "${backup_dir}/${name}.tar.age.partial"
mv "${backup_dir}/${name}.tar.age.partial" "${backup_dir}/${name}.tar.age"

step="checksum"
(cd "${backup_dir}" && sha256sum "${name}.tar.age" > "${name}.tar.age.sha256")

size=$(stat --format=%s "${backup_dir}/${name}.tar.age")
log "SUCCESS backup=${name}.tar.age bytes=${size} tables=$(wc -l < "${work_dir}/manifest.tsv") seconds=$(( $(date +%s) - started ))"
