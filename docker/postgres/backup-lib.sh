select_expired_backups() {
    local daily="$1" weekly="$2"
    local label day week daily_count=0 weekly_count=0
    local -A kept_days=() kept_weeks=()
    local -a older=()

    while read -r label; do
        day="${label:0:8}"
        if [ -z "${kept_days[$day]:-}" ] && [ "$daily_count" -lt "$daily" ]; then
            kept_days[$day]=1
            kept_weeks[$(date -u -d "$day" +%G%V)]=1
            daily_count=$((daily_count + 1))
        else
            older+=("$label")
        fi
    done < <(sed '/^$/d' | sort -r)

    for label in "${older[@]}"; do
        week="$(date -u -d "${label:0:8}" +%G%V)"
        if [ -z "${kept_weeks[$week]:-}" ] && [ "$weekly_count" -lt "$weekly" ]; then
            kept_weeks[$week]=1
            weekly_count=$((weekly_count + 1))
        else
            echo "$label"
        fi
    done
}

is_backup_due() {
    local today="$1" now="$2" scheduled="$3" last_attempt="$4"
    [ "$last_attempt" != "$today" ] && [[ ! "$now" < "$scheduled" ]]
}

is_verification_ok() {
    local exit_code="$1" report="$2"
    [ "$exit_code" -eq 0 ] && grep -q '^status: ok' <<< "$report"
}

send_telegram() {
    local text="$1"
    [ -n "${BACKUP_TELEGRAM_BOT_TOKEN:-}" ] && [ -n "${BACKUP_TELEGRAM_CHAT_ID:-}" ] || return 1
    printf 'url = "https://api.telegram.org/bot%s/sendMessage"\n' "$BACKUP_TELEGRAM_BOT_TOKEN" |
        curl --silent --fail --max-time 30 --output /dev/null --config - \
            --data-urlencode "chat_id=$BACKUP_TELEGRAM_CHAT_ID" \
            --data-urlencode "text=$text"
}

send_email() {
    local text="$1" from message code
    [ -n "${BACKUP_SMTP_USERNAME:-}" ] && [ -n "${BACKUP_SMTP_PASSWORD:-}" ] &&
        [ -n "${BACKUP_EMAIL_TO:-}" ] || return 1
    from="${BACKUP_EMAIL_FROM:-$BACKUP_SMTP_USERNAME}"
    message="$(mktemp)"
    printf 'From: %s\r\nTo: %s\r\nSubject: ModulApp Life: alerta de copias de seguridad\r\nContent-Type: text/plain; charset=utf-8\r\n\r\n%s\r\n' \
        "$from" "$BACKUP_EMAIL_TO" "$text" > "$message"
    printf 'user = "%s:%s"\n' "$BACKUP_SMTP_USERNAME" "$BACKUP_SMTP_PASSWORD" |
        curl --silent --fail --max-time 60 --ssl-reqd --config - \
            --url "${BACKUP_SMTP_URL:-smtp://smtp.gmail.com:587}" \
            --mail-from "$from" --mail-rcpt "$BACKUP_EMAIL_TO" --upload-file "$message"
    code=$?
    rm -f "$message"
    return "$code"
}

notify_failure() {
    local text="ModulApp Life - $1"
    send_telegram "$text" && return 0
    send_email "$text" && return 0
    echo "The alert could not be sent: $text" >&2
    return 1
}
