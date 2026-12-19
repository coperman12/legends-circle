#!/usr/bin/env bash
# Deploys the committed code (HEAD) to the server. Run from the repository root:
#   ./deploy/deploy.sh [ssh-host]
# Only committed files are sent (git archive), so .env and build output never leave this machine.
set -euo pipefail
host="${1:-hostinger-vps}"

if ! git diff --quiet HEAD; then
  echo "There are uncommitted changes. Commit them first: only HEAD is deployed."
  exit 1
fi

git archive --format=tar.gz HEAD | ssh "$host" /docker/legends/receive.sh
