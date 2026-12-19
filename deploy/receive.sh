#!/usr/bin/env bash
# Runs on the server as /docker/legends/receive.sh. Reads a .tar.gz of the repository from stdin,
# swaps it into ./src, rebuilds the image and restarts the site.
# It always uses the server's own docker-compose.yml and .env, so the sender can replace the code
# but cannot change volumes, networks or secrets.
set -euo pipefail
cd /docker/legends
test -f .env || { echo "Missing /docker/legends/.env (see deploy/env.example)"; exit 1; }

rm -rf src.new && mkdir src.new
tar -xzf - -C src.new
rm -rf src && mv src.new src

docker compose up -d --build
docker image prune -f > /dev/null
echo "Deployed $(date -u +%FT%TZ)"
