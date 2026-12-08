#!/bin/bash
set -uo pipefail
source "$(dirname "$0")/../backup-lib.sh"
unset BACKUP_TELEGRAM_BOT_TOKEN BACKUP_SMTP_USERNAME
history="$(for offset in $(seq 0 37); do date -u -d "2026-11-01 +$offset day" +%Y%m%d-030000F; done)"
expected_kept="$(printf '202611%s-030000F\n' 08 15 22 29; printf '202612%s-030000F\n' 02 03 04 05 06 07 08)"
same_day=$'20261208-030000F\n20261208-120000F'
ok_report=$'stanza: life\nstatus: ok\n  backup: 20261208-030000F, status: valid'
error_report=$'stanza: life\nstatus: error\n  backup: 20261208-030000F, status: invalid'
result() { if "$@" > /dev/null 2>&1; then echo yes; else echo no; fi; }
alert_with() (
    telegram_code="$1" email_code="$2"
    send_telegram() { echo telegram; return "$telegram_code"; }
    send_email() { echo email; return "$email_code"; }
    notify_failure "test" 2> /dev/null
    echo "exit $?"
)
failures=0
assert_equals() {
    if [ "$2" = "$3" ]; then
        echo "PASS $1"
    else
        echo "FAIL $1: expected '$2', got '$3'"
        failures=$((failures + 1))
    fi
}

kept="$(comm -23 <(sort <<< "$history") <(select_expired_backups 7 4 <<< "$history" | sort))"
expired_same_day="$(select_expired_backups 7 4 <<< "$same_day")"
expired_below_limit="$(select_expired_backups 7 4 <<< "20261208-030000F")"
expired_without_backups="$(select_expired_backups 7 4 <<< "")"
due_at_time="$(result is_backup_due 20261208 03:00 03:00 20261207)"
due_before_time="$(result is_backup_due 20261208 02:59 03:00 20261207)"
due_twice="$(result is_backup_due 20261208 04:00 03:00 20261208)"
verified="$(result is_verification_ok 0 "$ok_report")"
verified_with_damage="$(result is_verification_ok 0 "$error_report")"
verified_with_failure="$(result is_verification_ok 1 "$ok_report")"
telegram_without_settings="$(result send_telegram "test")"
email_without_settings="$(result send_email "test")"
alert_by_telegram="$(alert_with 0 0)"
alert_by_email="$(alert_with 1 0)"
alert_lost="$(alert_with 1 1)"

assert_equals "keeps 7 daily and 4 weekly backups" "$expected_kept" "$kept"
assert_equals "removes the older backup of the same day" "20261208-030000F" "$expired_same_day"
assert_equals "removes nothing below the limit" "" "$expired_below_limit"
assert_equals "removes nothing without backups" "" "$expired_without_backups"
assert_equals "backup is due at the scheduled time" "yes" "$due_at_time"
assert_equals "backup is not due before the time" "no" "$due_before_time"
assert_equals "backup runs once a day" "no" "$due_twice"
assert_equals "accepts a verified backup" "yes" "$verified"
assert_equals "rejects a damaged backup" "no" "$verified_with_damage"
assert_equals "rejects a failed verification" "no" "$verified_with_failure"
assert_equals "Telegram needs its settings" "no" "$telegram_without_settings"
assert_equals "email needs its settings" "no" "$email_without_settings"
assert_equals "alerts only by Telegram when it works" $'telegram\nexit 0' "$alert_by_telegram"
assert_equals "falls back to email" $'telegram\nemail\nexit 0' "$alert_by_email"
assert_equals "reports an alert that could not be sent" $'telegram\nemail\nexit 1' "$alert_lost"
exit "$((failures > 0))"
