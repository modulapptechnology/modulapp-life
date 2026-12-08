#!/bin/bash
set -euo pipefail

config=/etc/pgbackrest/pgbackrest.conf
repository="${BACKUP_REPOSITORY_TYPE:-s3}"

required=(BACKUP_CIPHER_PASS)
if [ "$repository" = "s3" ]; then
    required+=(BACKUP_R2_ENDPOINT BACKUP_R2_BUCKET BACKUP_R2_ACCESS_KEY_ID BACKUP_R2_SECRET_ACCESS_KEY)
fi

missing=()
for name in "${required[@]}"; do
    if [ -z "${!name:-}" ]; then
        missing+=("$name")
    fi
done

if [ "${#missing[@]}" -gt 0 ]; then
    echo "Backups are not configured. Missing variables: ${missing[*]}" >&2
    exit 1
fi

umask 077
{
    echo "[global]"
    echo "repo1-type=$repository"
    if [ "$repository" = "s3" ]; then
        echo "repo1-path=/life"
        echo "repo1-s3-endpoint=$BACKUP_R2_ENDPOINT"
        echo "repo1-s3-bucket=$BACKUP_R2_BUCKET"
        echo "repo1-s3-region=auto"
        echo "repo1-s3-uri-style=path"
        echo "repo1-s3-key=$BACKUP_R2_ACCESS_KEY_ID"
        echo "repo1-s3-key-secret=$BACKUP_R2_SECRET_ACCESS_KEY"
    else
        echo "repo1-path=/var/lib/pgbackrest"
    fi
    echo "repo1-cipher-type=aes-256-cbc"
    echo "repo1-cipher-pass=$BACKUP_CIPHER_PASS"
    echo "repo1-retention-full=9999999"
    echo "repo1-retention-archive-type=full"
    echo "repo1-retention-archive=${BACKUP_RETENTION_DAILY:-7}"
    echo "compress-type=zst"
    echo "start-fast=y"
    echo "log-level-console=info"
    echo "log-level-file=off"
    echo
    echo "[life]"
    echo "pg1-path=/var/lib/postgresql/data"
    echo "pg1-socket-path=/var/run/postgresql"
    echo "pg1-database=ModulLifeProd"
    echo "pg1-user=life_backup"
} > "$config"

if [ "$(id -u)" = "0" ]; then
    chown postgres:postgres "$config"
fi
