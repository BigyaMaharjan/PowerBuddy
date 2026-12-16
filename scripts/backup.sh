#!/usr/bin/env sh
# Logical backup of the application database.
# Usage: PGPASSWORD=... ./scripts/backup.sh <db-host> <destination-dir>
# Also back up the Data Protection keys volume (/keys). Without it, stored Google refresh tokens cannot be decrypted after a restore.
# Restore test: pg_restore -h <host> -U powerbuddy -d <empty-test-db> --clean <file>
set -eu
host="${1:?usage: backup.sh <db-host> <destination-dir>}"
dest="${2:?usage: backup.sh <db-host> <destination-dir>}"
stamp=$(date -u +%Y%m%dT%H%M%SZ)
pg_dump -h "$host" -U powerbuddy -d powerbuddy -Fc -f "$dest/powerbuddy-$stamp.dump"
echo "Wrote $dest/powerbuddy-$stamp.dump"
