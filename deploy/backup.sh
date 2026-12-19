#!/usr/bin/env bash
# Runs in the backup container. Keeps 14 days in /docker/legends/backups.
# Restore: gunzip -c backups/<file> | docker compose exec -T db sh -c 'mysql -u root -p"$MYSQL_ROOT_PASSWORD" legends_circle'
set -uo pipefail
umask 077
export MYSQL_PWD="$DB_PASSWORD"
trap 'exit 0' TERM

dump() {
  local file="/backups/legends-$(date -u +%Y%m%d-%H%M%S).sql.gz"
  # Written under another name first, so a failed dump never looks like a backup.
  if mysqldump -h db -u legends --single-transaction --no-tablespaces --routines legends_circle | gzip > "$file.part"; then
    mv "$file.part" "$file"
    echo "Saved $file"
    find /backups -name 'legends-*.sql.gz' -mtime +14 -delete
  else
    rm -f "$file.part"
    echo "Backup failed" >&2
    return 1
  fi
}

while true; do
  if dump; then
    now=$(date -u +%s)
    next=$(date -u -d 'today 02:30' +%s)
    [ "$next" -gt "$now" ] || next=$((next + 86400))
    pause=$((next - now))
  else
    pause=600
  fi
  sleep "$pause" & wait $!
done
