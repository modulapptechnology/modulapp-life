#!/bin/bash
set -uo pipefail

source /usr/local/lib/life-backup/backup-lib.sh

history_file=/var/lib/life-backup/history.log
backup_time="${BACKUP_TIME:-03:00}"
daily="${BACKUP_RETENTION_DAILY:-7}"
weekly="${BACKUP_RETENTION_WEEKLY:-4}"
check_seconds="${BACKUP_ARCHIVE_CHECK_SECONDS:-300}"
repeat_seconds="${BACKUP_ALERT_REPEAT_SECONDS:-3600}"

record() {
    echo "$(date -u +%Y-%m-%dT%H:%M:%SZ) $1" | tee -a "$history_file"
}

fail() {
    record "FAILED $1"
    notify_failure "$1"
}

declare -A alerted_at=()
fail_throttled() {
    local key="$1" message="$2"
    if [ $((SECONDS - ${alerted_at[$key]:--$repeat_seconds})) -ge "$repeat_seconds" ]; then
        alerted_at[$key]=$SECONDS
        fail "$message"
    fi
}

backup_info() {
    pgbackrest --stanza=life --log-level-console=off --output=json info
}

full_backup_labels() {
    local info
    info="$(backup_info)" || return 1
    jq -r '.[0].backup[]? | select(.type == "full") | .label' <<< "$info"
}

verify_backup() {
    local label="$1" info report code
    info="$(backup_info)" || return 1
    if jq -e --arg label "$label" '.[0].backup[] | select(.label == $label) | .error == true' \
        <<< "$info" > /dev/null; then
        return 1
    fi
    report="$(pgbackrest --stanza=life --set="$label" --output=text --verbose verify 2>&1)"
    code=$?
    echo "$report"
    is_verification_ok "$code" "$report"
}

apply_retention() {
    local labels label
    labels="$(full_backup_labels)" || return 1
    for label in $(select_expired_backups "$daily" "$weekly" <<< "$labels"); do
        pgbackrest --stanza=life --set="$label" expire || return 1
        record "EXPIRED $label"
    done
}

run_backup() {
    local labels label
    record "STARTED full backup"
    if ! pgbackrest --stanza=life --type=full backup; then
        fail "Falló la copia de seguridad diaria o su transferencia."
        return
    fi
    labels="$(full_backup_labels)"
    label="$(tail -n 1 <<< "$labels")"
    record "COMPLETED $label"
    if [ -z "$label" ] || ! verify_backup "$label"; then
        fail "Falló la verificación de integridad de la copia $label."
        return
    fi
    record "VERIFIED $label"
    apply_retention || fail "Falló la retención de las copias antiguas."
}

attempt_backup() {
    last_attempt="$(date -u +%Y%m%d)"
    run_backup
}

check_archiving() {
    local failing
    if ! failing="$(psql -h /var/run/postgresql -U life_backup -d postgres -Atc \
        "SELECT COALESCE(last_failed_time > COALESCE(last_archived_time, '-infinity'), false) FROM pg_stat_archiver")"; then
        fail_throttled database "No se pudo consultar el estado del archivado de WAL."
    elif [ "$failing" = "t" ]; then
        fail_throttled archive "Está fallando el archivado de WAL: el disco de la base puede llenarse."
    fi
}

if ! configure-pgbackrest.sh; then
    fail "Las copias de seguridad no están configuradas."
    sleep "$repeat_seconds"
    exit 1
fi

until pgbackrest --stanza=life stanza-create && pgbackrest --stanza=life check; do
    if [ "$SECONDS" -ge 300 ]; then
        fail_throttled stanza "No se puede preparar el repositorio de copias."
    fi
    sleep 30
done

labels="$(full_backup_labels)"
last_attempt="$(tail -n 1 <<< "$labels" | cut -c1-8)"
if [ -z "$last_attempt" ]; then
    attempt_backup
fi

next_check=0
while true; do
    if is_backup_due "$(date -u +%Y%m%d)" "$(date -u +%H:%M)" "$backup_time" "$last_attempt"; then
        attempt_backup
    fi
    if [ "$SECONDS" -ge "$next_check" ]; then
        next_check=$((SECONDS + check_seconds))
        check_archiving
    fi
    sleep 60
done
