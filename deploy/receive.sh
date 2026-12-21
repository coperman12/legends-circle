#!/usr/bin/env bash
# Runs on the server as /docker/legends/receive.sh. Reads a .tar.gz of the repository from stdin,
# swaps it into ./src, rebuilds the image and restarts the site.
# It always uses the server's own docker-compose.yml and .env, so the sender can replace the code
# but cannot change volumes, networks or secrets.
# The version that was running is kept (image legends-circle:previous and ./src.previous) for rollback.sh.
#   receive.sh [version-label]
set -euo pipefail
cd /docker/legends
test -f .env || { echo "Missing /docker/legends/.env (see deploy/env.example)"; exit 1; }
version="${1:-unknown}"

rm -rf src.new && mkdir src.new
tar -xzf - -C src.new

if docker image inspect legends-circle:latest > /dev/null 2>&1; then
  docker tag legends-circle:latest legends-circle:previous
fi
if [[ -d src ]]; then
  rm -rf src.previous && mv src src.previous
fi
mv src.new src
echo "$version" > src/VERSION

docker compose up -d --build
docker image prune -f > /dev/null
echo "Deployed $version $(date -u +%FT%TZ)"
