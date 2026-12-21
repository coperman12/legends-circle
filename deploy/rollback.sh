#!/usr/bin/env bash
# Runs on the server as /docker/legends/rollback.sh: puts back the version that ran before the last deploy.
# deploy/check.sh calls it when a critical check fails. It can also be run by hand.
# Only the code goes back. Migrations only add tables and columns, so the previous code runs on the newer
# schema, and the previous code re-creates its own stored procedures when it starts.
set -euo pipefail
cd /docker/legends

if ! docker image inspect legends-circle:previous > /dev/null 2>&1; then
  echo "No previous version to go back to." >&2
  exit 1
fi

failed="$(cat src/VERSION 2>/dev/null || echo unknown)"
docker tag legends-circle:previous legends-circle:latest
docker compose up -d --no-build web
if [[ -d src.previous ]]; then
  rm -rf src.failed && mv src src.failed && mv src.previous src
fi
echo "Rolled back from $failed to $(cat src/VERSION 2>/dev/null || echo 'the previous version') $(date -u +%FT%TZ)"
