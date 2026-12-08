#!/bin/bash
set -euo pipefail

configure-pgbackrest.sh || echo "WARNING: the WAL is not being archived." >&2

exec docker-entrypoint.sh "$@"
