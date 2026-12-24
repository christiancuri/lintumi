#!/usr/bin/env bash
# Run on this machine: builds both images, loads them on the VPS over SSH and
# deploys them. No registry. The server's .env and api.env are never touched.
#   deploy/publish.sh [ssh host]
set -euo pipefail
cd "$(dirname "$0")/.."

host="${1:-personal-vps}"
tag="$(date -u +%Y%m%d%H%M%S)"
for app in api web; do
  docker buildx build --platform linux/amd64 --load -f "apps/$app/Dockerfile" -t "lintumi-$app:$tag" .
done
docker save "lintumi-api:$tag" "lintumi-web:$tag" | gzip | ssh "$host" 'gunzip | docker load'
scp -q deploy/docker-compose.yml deploy/Caddyfile deploy/deploy.sh deploy/api.env.example "$host:/opt/lintumi/"
ssh "$host" "cd /opt/lintumi && chmod +x deploy.sh && API_TAG=$tag WEB_TAG=$tag ./deploy.sh"
