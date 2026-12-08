FROM postgres:16

RUN apt-get update \
    && apt-get install -y --no-install-recommends pgbackrest jq curl ca-certificates \
    && rm -rf /var/lib/apt/lists/* \
    && mkdir -p /etc/pgbackrest /var/lib/pgbackrest /var/lib/life-backup \
    && chown -R postgres:postgres /etc/pgbackrest /var/lib/pgbackrest /var/lib/life-backup

COPY --chmod=755 configure-pgbackrest.sh postgres-entrypoint.sh run-backups.sh /usr/local/bin/
COPY backup-lib.sh /usr/local/lib/life-backup/backup-lib.sh
COPY create-backup-user.sql /docker-entrypoint-initdb.d/

ENTRYPOINT ["postgres-entrypoint.sh"]
CMD ["postgres"]
