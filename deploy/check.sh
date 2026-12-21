#!/usr/bin/env bash
# The check after each deploy: the browser tests marked "Deploy", against the live site.
# It opens check accounts (an address on a reserved domain that never receives mail) and deletes them
# through the pages, and enters and leaves both demo accounts.
#
# Two levels:
#   critical  the site is up, every public page opens, and an account can sign up, sign in and be deleted.
#             When one fails, the previous version is put back (rollback.sh on the server).
#   quality   layout, script errors, detail pages, bookings and the demo buttons.
#             When one fails, the new version stays live and the failures are reported.
# After a rollback an alert goes out by email (alert.sh on the server), so it is noticed even when nobody
# watches the deploy.
# Whatever happens, remove-check-accounts runs at the end, so no check account stays on the site.
#   ./deploy/check.sh [ssh-host]
set -euo pipefail
host="${1:-hostinger-vps}"

site_host="$(ssh "$host" "grep '^LEGENDS_HOST=' /docker/legends/.env | cut -d= -f2")"
url="https://$site_host"
version="$(ssh "$host" "cat /docker/legends/src/VERSION 2>/dev/null || echo unknown")"
# Without migrations: the site that is running already applied them.
command="cd /docker/legends && docker compose exec -T -e Database__MigrateOnStartup=false web dotnet LegendsCircle.Web.dll"

log="$(mktemp)"
cleanup() { ssh "$host" "$command remove-check-accounts" || true; rm -f "$log"; }
trap cleanup EXIT

wait_healthy() {
  for _ in $(seq 1 60); do
    curl -sf "$url/health" > /dev/null && return 0
    sleep 2
  done
  return 1
}

# The names of the tests that failed, from the output of run_tests.
failed_tests() {
  grep -E '^[[:space:]]+Failed ' "$log" | sed -E 's/^[[:space:]]+Failed (LegendsCircle\.E2E\.)?//; s/ \[[^]]*\]$//' | sort -u
}

# Emails the owner through alert.sh on the server: the title, the lines given, then the failed tests.
# Never stops the script.
alert() {
  local title="$1"; shift
  {
    printf '%s\n' "$@"
    if [[ -n "$(failed_tests || true)" ]]; then
      echo "בדיקות שנכשלו:"
      failed_tests | sed 's/^/• /' || true
    fi
  } | jq -R . | jq -s --arg title "$title" '{title: $title, lines: .}' \
    | ssh "$host" /docker/legends/alert.sh || true
}

rollback() {
  local reason="$1"
  echo "CRITICAL: $reason. Putting the previous version back." >&2
  if ! ssh "$host" /docker/legends/rollback.sh; then
    alert "חזרה אוטומטית נכשלה: הגרסה $version נשארה באוויר" \
      "בדיקה קריטית נכשלה אחרי העלאה, והחזרה לגרסה הקודמת נכשלה." \
      "האתר: $url" "הגרסה שנכשלה: $version" "הסיבה: $reason" \
      "צריך להיכנס לשרת עכשיו."
    exit 1
  fi
  local restored
  restored="$(ssh "$host" "cat /docker/legends/src/VERSION 2>/dev/null || echo unknown")"
  if wait_healthy; then
    echo "The previous version is live again. Version $version did not stay." >&2
    alert "חזרה אוטומטית לגרסה $restored" \
      "בדיקה קריטית נכשלה אחרי העלאה, והאתר חזר לבד לגרסה הקודמת. הוא עובד." \
      "האתר: $url" "הגרסה שנכשלה: $version" "הגרסה שבאוויר עכשיו: $restored" \
      "הסיבה: $reason" \
      "הקוד של הגרסה שנכשלה נשמר בשרת ב-/docker/legends/src.failed."
  else
    echo "The previous version does not answer either. Look at the server now." >&2
    alert "האתר לא עונה גם אחרי חזרה לגרסה $restored" \
      "בדיקה קריטית נכשלה אחרי העלאה, האתר חזר לגרסה הקודמת, אבל גם היא לא עונה." \
      "האתר: $url" "הגרסה שנכשלה: $version" "הסיבה: $reason" \
      "צריך להיכנס לשרת עכשיו."
  fi
  exit 1
}

run_tests() {
  E2E_BASE_URL="$url" \
  E2E_LINK_COMMAND="ssh $host '$command check-link {email}'" \
  E2E_CLEANUP_COMMAND="ssh $host '$command remove-check-accounts'" \
    dotnet test tests/LegendsCircle.E2E --filter "$1" --logger "console;verbosity=normal" | tee -a "$log"
}

echo "Checking version $version at $url"
wait_healthy || rollback "$url/health does not answer"
run_tests "Category=Deploy&Severity=Critical" || rollback "a critical check failed"

if ! run_tests "Category=Deploy&Severity!=Critical"; then
  echo "Quality checks failed (see above). Version $version stays live: nothing critical is broken." >&2
  exit 1
fi
echo "The check after the deploy passed: version $version is live."
