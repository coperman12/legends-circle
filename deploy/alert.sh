#!/usr/bin/env bash
# Runs on the server as /docker/legends/alert.sh. Reads a JSON alert { "title": "...", "lines": ["..."] }
# from stdin and posts it to the webhook in ALERT_WEBHOOK_URL (.env), which emails the site owner.
# deploy/check.sh calls it after a rollback, so the owner hears about it even when nobody watches the deploy.
# The webhook address is a secret: it lives only in .env.
# It never fails: with no address, or when the webhook does not answer, it prints a warning and exits 0,
# so an alert can never stop a rollback.
set -uo pipefail
cd /docker/legends

url="$(grep '^ALERT_WEBHOOK_URL=' .env 2>/dev/null | cut -d= -f2-)"
if [[ -z "$url" ]]; then
  echo "No ALERT_WEBHOOK_URL in .env: alert not sent." >&2
  exit 0
fi
if curl -sf --max-time 15 -H 'Content-Type: application/json' --data-binary @- "$url" > /dev/null; then
  echo "Alert sent."
else
  echo "The alert webhook did not answer: alert not sent." >&2
fi
exit 0
