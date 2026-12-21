#!/usr/bin/env bash
# Runs the load test in Docker, so k6 needs no install.
#   tests/load/run.sh [smoke|load|stress|spike|live] [base-url]
# The default target is the local stack (docker compose up). Against any other address
# only "smoke" and "live" run: the server is shared with other sites.
set -euo pipefail

profile="${1:-smoke}"
base="${2:-http://localhost:8080}"
k6_image="grafana/k6:2.4.0"

case "$base" in
  http://localhost*|http://127.0.0.1*) ;;
  *)
    if [[ "$profile" != "live" && "$profile" != "smoke" ]]; then
      echo "Only the smoke or live profile may run against $base." >&2
      exit 1
    fi
    ;;
esac

# The site listens on the host's 127.0.0.1 only. On Linux the container shares the host's network;
# Docker Desktop (Mac, Windows) cannot, and reaches the host as host.docker.internal instead.
network=(--network host)
target="$base"
if [[ "$(uname -s)" != "Linux" ]]; then
  network=(--add-host=host.docker.internal:host-gateway)
  target="${base/localhost/host.docker.internal}"
  target="${target/127.0.0.1/host.docker.internal}"
fi

here="$(cd "$(dirname "$0")" && pwd)"
stamp="$(date -u +%Y%m%d-%H%M%S)"
mkdir -p "$here/results"

# As the current user, so k6 can write its reports into the mounted folder.
docker run --rm -i "${network[@]}" --user "$(id -u):$(id -g)" \
  -e BASE_URL="$target" -e PROFILE="$profile" \
  -e K6_WEB_DASHBOARD=true -e K6_WEB_DASHBOARD_EXPORT="/load/results/$profile-$stamp.html" \
  -v "$here:/load" \
  "$k6_image" run --summary-export "/load/results/$profile-$stamp.json" /load/site.js

echo "Report: $here/results/$profile-$stamp.html"
