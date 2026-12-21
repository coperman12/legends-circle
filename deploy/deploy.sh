#!/usr/bin/env bash
# Deploys the committed code (HEAD) to the server. Run from the repository root:
#   ./deploy/deploy.sh [ssh-host]
# Afterwards it runs ./deploy/check.sh against the live site.
# Only committed files are sent (git archive), so .env and build output never leave this machine.
set -euo pipefail
host="${1:-hostinger-vps}"

if ! git diff --quiet HEAD; then
  echo "There are uncommitted changes. Commit them first: only HEAD is deployed."
  exit 1
fi

git archive --format=tar.gz HEAD | ssh "$host" /docker/legends/receive.sh "$(git rev-parse --short HEAD)"

# A full pass through the live site, with an account that is opened and deleted again.
# SKIP_CHECK=1 skips it, for example when the check itself is what changed and is broken.
if [[ "${SKIP_CHECK:-0}" != "1" ]]; then
  "$(dirname "$0")/check.sh" "$host"
fi
