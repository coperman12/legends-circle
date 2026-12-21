#!/usr/bin/env bash
# The check after each deploy: the browser tests marked "Deploy", against the live site.
# It opens a check account (an address on a reserved domain that never receives mail), books, cancels
# and deletes it through the pages, and enters and leaves both demo accounts. Whatever happens,
# remove-check-accounts runs at the end, so no check account stays on the site.
#   ./deploy/check.sh [ssh-host]
set -euo pipefail
host="${1:-hostinger-vps}"

site_host="$(ssh "$host" "grep '^LEGENDS_HOST=' /docker/legends/.env | cut -d= -f2")"
url="https://$site_host"
# Without migrations: the site that is running already applied them.
command="cd /docker/legends && docker compose exec -T -e Database__MigrateOnStartup=false web dotnet LegendsCircle.Web.dll"

echo "Waiting for $url/health"
for _ in $(seq 1 60); do
  curl -sf "$url/health" > /dev/null && break
  sleep 2
done

status=0
E2E_BASE_URL="$url" \
E2E_LINK_COMMAND="ssh $host '$command check-link {email}'" \
E2E_CLEANUP_COMMAND="ssh $host '$command remove-check-accounts'" \
  dotnet test tests/LegendsCircle.E2E --filter "Category=Deploy" --logger "console;verbosity=normal" || status=$?

ssh "$host" "$command remove-check-accounts"
if [[ $status -ne 0 ]]; then
  echo "The check after the deploy FAILED. The new version is live: look at the failures above." >&2
  exit "$status"
fi
echo "The check after the deploy passed."
