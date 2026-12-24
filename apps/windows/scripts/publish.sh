#!/usr/bin/env bash
# Puts a release packed by pack.sh on our own server, for the app's updater and for the site (docs/releasing.md).
#
# Usage: [YES=1] [DRY_RUN=1] apps/windows/scripts/publish.sh <folder made by pack.sh> [--first-release]
#        DRY_RUN=1 stops before the upload. --first-release starts the feed: without it, a missing feed is an error.
# Env:   RELEASE_HOST    ssh host (default: personal-vps)
#        RELEASE_DIR     folder there (default: /opt/lintumi/releases/windows)
#        FEED_URL        its public address (tests)
#        RETRY_DELAY     seconds between attempts to read a public file (default 5)
#
# The app reads https://lintumi.com/releases/windows/releases.win-x64.json, which lists every version.
# lintumi-setup.exe is the newest installer under a name that never changes. The order keeps
# every client working at each step: packages under new names, checked through the public address; then the installer;
# then the feed, the moment the version goes live; then full packages older than the previous version go.
# If it stops half way, run it again with the same folder: packages already there and identical are kept.
set -euo pipefail

HOST="${RELEASE_HOST:-personal-vps}"
DIR="${RELEASE_DIR:-/opt/lintumi/releases/windows}"
FEED_URL="${FEED_URL:-https://lintumi.com/releases/windows}"
RETRY_DELAY="${RETRY_DELAY:-5}"
APP=Lintumi
CHANNEL=win-x64
JSON="releases.$CHANNEL.json"
SETUP="lintumi-setup.exe"

step() { printf '\n==> %s\n' "$*"; }
warn() { printf 'warning: %s\n' "$*" >&2; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }
sha256() { shasum -a 256 "$1" | cut -d' ' -f1; }
remote() { ssh -o BatchMode=yes -o ConnectTimeout=15 "$HOST" "$@"; }

# version_gt <a> <b>: true when a > b.
version_gt() { jq -en --arg a "$1" --arg b "$2" '($a | split(".") | map(tonumber)) > ($b | split(".") | map(tonumber))' >/dev/null; }

# newest <feed.json>: its highest full version, empty when there is none.
newest() { jq -r '[.Assets[] | select(.Type == "Full") | .Version | split(".") | map(tonumber)] | max // [] | join(".")' "$1"; }

# without <feed.json> <version>: the feed as it was before that version.
without() { jq --arg v "$2" '.Assets |= map(select(.Version != $v))' "$1"; }

# put <file> <name>: never leaves half a file under its real name.
put() {
  scp -q -o BatchMode=yes "$1" "$HOST:$DIR/.$2.part" || die "could not upload $2"
  remote "chmod 644 '$DIR/.$2.part' && mv -f '$DIR/.$2.part' '$DIR/$2'" || die "could not put $2 in place"
  echo "$2"
}

# public_is <name> <sha256> [plain]: what the public address serves. The query makes every cache ask the server; "plain"
# asks for the address that people use.
public_is() {
  local query="?check=$2-$RANDOM" attempt
  [[ "${3:-}" != plain ]] || query=""
  for attempt in 1 2 3 4 5 6; do
    [[ "$attempt" == 1 ]] || sleep "$RETRY_DELAY"
    if curl -fsSL -H 'Cache-Control: no-cache' -o "$WORK/public" "$FEED_URL/$1$query" 2>/dev/null \
      && [[ "$(sha256 "$WORK/public")" == "$2" ]]; then return 0; fi
  done
  return 1
}

main() {
  local dir="" first=0 version previous="" name sum there answer live=0 packages=() upload=() old=()
  while [[ $# -gt 0 ]]; do
    case "$1" in
      --first-release) first=1 ;;
      -*) die "unknown option $1" ;;
      *) [[ -z "$dir" ]] || die "one folder only"; dir="${1%/}" ;;
    esac
    shift
  done
  [[ -n "$dir" && -f "$dir/$JSON" && -f "$dir/$SETUP" && -f "$dir/checksums.txt" ]] || die "usage: publish.sh <folder made by pack.sh> [--first-release]"
  [[ ! -e "$dir/rehearsal" ]] || die "a rehearsal is never published: pack again without FEED_URL"
  for name in jq curl ssh scp shasum; do command -v "$name" >/dev/null || die "'$name' is required"; done
  WORK="$(mktemp -d)"
  trap 'safe-rm "$WORK"' EXIT

  step "Checking the files"
  (cd "$dir" && shasum -a 256 -c checksums.txt) || die "the files do not match checksums.txt: pack again"
  version="$(newest "$dir/$JSON")"
  [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "$JSON has no version"
  while IFS= read -r name; do
    [[ "$name" == "$APP-$version-$CHANNEL-full.nupkg" || "$name" == "$APP-$version-$CHANNEL-delta.nupkg" ]] || die "unexpected package $name"
    [[ -f "$dir/$name" ]] || die "$name is missing"
    jq -e --arg f "$name" --arg s "$(sha256 "$dir/$name")" 'any(.Assets[]; .FileName == $f and (.SHA256 | ascii_downcase) == $s)' \
      "$dir/$JSON" >/dev/null || die "$name does not match $JSON"
    packages+=("$name")
  done < <(jq -r --arg v "$version" '.Assets[] | select(.Version == $v) | .FileName' "$dir/$JSON")
  [[ " ${packages[*]} " == *"-full.nupkg "* ]] || die "no full package"
  for name in "${packages[@]}" "$SETUP" "$JSON"; do grep -q "  $name\$" "$dir/checksums.txt" || die "checksums.txt does not list $name"; done

  step "Reading $HOST:$DIR"
  # The marker tells "nothing there yet" from "the server did not answer", which must never start a new feed.
  remote "cd '$DIR' 2>/dev/null && ls -1 | grep -E '^$APP-.*[.]nupkg\$'; echo end-of-list" >"$WORK/list" || die "cannot read $HOST over ssh"
  [[ "$(tail -1 "$WORK/list")" == end-of-list ]] || die "cannot read $HOST:$DIR over ssh"
  remote "if [ -f '$DIR/$JSON' ]; then cat '$DIR/$JSON'; else echo no-feed; fi" >"$WORK/live.json" || die "cannot read $HOST over ssh"
  without "$dir/$JSON" "$version" >"$WORK/older.json"
  if [[ "$(cat "$WORK/live.json")" != no-feed ]]; then
    jq -e '.Assets | length > 0' "$WORK/live.json" >/dev/null || die "the feed on the server is broken"
    if cmp -s "$WORK/live.json" "$dir/$JSON"; then
      live=1
      previous="$(newest "$WORK/older.json")"
      echo "$version is already live: finishing the remaining steps"
    else
      [[ "$first" == 0 ]] || die "there is a live feed: not the first release"
      previous="$(newest "$WORK/live.json")"
      version_gt "$version" "$previous" || die "$version is not newer than $previous, already published"
      jq -en --slurpfile l "$WORK/live.json" --slurpfile n "$WORK/older.json" \
        '($n[0].Assets | sort_by(.FileName)) == ($l[0].Assets | sort_by(.FileName))' >/dev/null || die "the live feed changed since this was packed: pack again"
      [[ " ${packages[*]} " == *"-delta.nupkg "* ]] || die "no delta package"
    fi
  else
    [[ "$first" == 1 ]] || die "no feed at $HOST:$DIR/$JSON. The very first release needs --first-release"
    [[ -z "$(newest "$WORK/older.json")" ]] || die "$JSON has older versions: not the first release"
    # Packages without a feed: the feed was lost, and a new one would drop the versions people have.
    ! grep -E "^$APP-" "$WORK/list" | grep -qv "^$APP-$version-" || die "the server has packages of other versions: not the first release"
  fi
  echo "live version: ${previous:-none}"

  for name in "${packages[@]}"; do
    if grep -qx "$name" "$WORK/list"; then
      there="$(remote "sha256sum '$DIR/$name'" | cut -d' ' -f1)"
      [[ "$there" == "$(sha256 "$dir/$name")" ]] || die "$name is already published with other contents. Never replace a package: use a new version number"
      echo "already there and identical: $name"
    else
      upload+=("$name")
    fi
  done
  # Only clients one version behind patch from the previous full package, so two are enough.
  while IFS= read -r name; do
    [[ "$name" == "$APP-$version-"* || ( -n "$previous" && "$name" == "$APP-$previous-"* ) ]] || old+=("$name")
  done < <(grep -E "^$APP-[0-9]+[.][0-9]+[.][0-9]+-$CHANNEL-full[.]nupkg\$" "$WORK/list" || true)

  step "To upload to $HOST:$DIR"
  for name in ${upload[@]+"${upload[@]}"} "$SETUP" "$JSON"; do ls -lh "$dir/$name"; done
  for name in ${old[@]+"${old[@]}"}; do echo "to delete there: $name"; done
  if [[ "${DRY_RUN:-0}" == 1 ]]; then
    echo "DRY_RUN=1: nothing was uploaded"
    return 0
  fi
  if [[ "${YES:-0}" != 1 ]]; then
    printf '\npublish lintumi %s for Windows? [y/N] ' "$version"
    read -r answer </dev/tty || answer=""
    [[ "$answer" == [yY]* ]] || die "aborted"
  fi

  step "Packages"
  remote "mkdir -p '$DIR' && chmod 755 '$DIR'"
  for name in ${upload[@]+"${upload[@]}"}; do put "$dir/$name" "$name"; done
  for name in "${packages[@]}"; do
    public_is "$name" "$(sha256 "$dir/$name")" || die "$FEED_URL/$name is not what was uploaded. Nothing is live yet"
  done

  step "Installer"
  sum="$(sha256 "$dir/$SETUP")"
  if [[ "$(remote "sha256sum '$DIR/$SETUP' 2>/dev/null || true" | cut -d' ' -f1)" == "$sum" ]]; then
    echo "already there and identical: $SETUP"
  else
    put "$dir/$SETUP" "$SETUP"
  fi
  public_is "$SETUP" "$sum" || die "$FEED_URL/$SETUP is not what was uploaded. The feed is as it was"

  step "Publishing $version"
  [[ "$live" == 1 ]] || put "$dir/$JSON" "$JSON"
  sum="$(sha256 "$dir/$JSON")"
  public_is "$JSON" "$sum" && public_is "$JSON" "$sum" plain || die "$FEED_URL/$JSON is not the new feed"

  step "Cleaning up"
  for name in ${old[@]+"${old[@]}"}; do
    remote "rm -f '$DIR/$name'" || die "could not delete $name"
    echo "deleted $name"
  done
  # The version is out either way, so an old copy in a cache is only worth a warning.
  public_is "$SETUP" "$(sha256 "$dir/$SETUP")" plain || warn "a cache still serves the old $FEED_URL/$SETUP: purge that address in Cloudflare"
  printf '\npublished: %s/%s (%s)\n' "$FEED_URL" "$SETUP" "$version"
}

if [[ "${BASH_SOURCE[0]:-}" == "$0" ]]; then
  main "$@"
fi
