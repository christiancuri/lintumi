#!/usr/bin/env bash
# Run on the VPS from /opt/lintumi, after the images are loaded (see publish.sh).
#   API_TAG=<tag> WEB_TAG=<tag> ./deploy.sh   # either one, or both
#   ./deploy.sh                               # apply the config again
# Going back: the same, with an older tag that `docker images` still lists.
set -euo pipefail
cd "$(dirname "$0")"

want_api="${API_TAG:-}" want_web="${WEB_TAG:-}"
for f in .env api.env; do [ -f "$f" ] || { echo "missing $PWD/$f" >&2; exit 1; }; done
# shellcheck source=/dev/null
[ -f .tags ] && . ./.tags
export API_TAG="${want_api:-${API_TAG:-}}" WEB_TAG="${want_web:-${WEB_TAG:-}}"

docker compose config --quiet
echo "Deploying api=$API_TAG web=$WEB_TAG"
docker compose up -d --remove-orphans --wait --wait-timeout 180
printf 'API_TAG=%s\nWEB_TAG=%s\n' "$API_TAG" "$WEB_TAG" > .tags

# Caddy runs with `admin off`: a changed Caddyfile only applies on restart.
sum="$(sha256sum Caddyfile | cut -d' ' -f1)"
if [ "$sum" != "$(cat .caddyfile.sha256 2>/dev/null || true)" ]; then
  docker compose restart caddy
  echo "$sum" > .caddyfile.sha256
fi
docker compose ps
