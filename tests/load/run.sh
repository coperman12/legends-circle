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

# Inside the container, the host's localhost is host.docker.internal.
target="${base/localhost/host.docker.internal}"
target="${target/127.0.0.1/host.docker.internal}"

here="$(cd "$(dirname "$0")" && pwd)"
stamp="$(date -u +%Y%m%d-%H%M%S)"
mkdir -p "$here/results"

docker run --rm -i \
  --add-host=host.docker.internal:host-gateway \
  -e BASE_URL="$target" -e PROFILE="$profile" \
  -e K6_WEB_DASHBOARD=true -e K6_WEB_DASHBOARD_EXPORT="/load/results/$profile-$stamp.html" \
  -v "$here:/load" \
  "$k6_image" run --summary-export "/load/results/$profile-$stamp.json" /load/site.js

echo "Report: $here/results/$profile-$stamp.html"
