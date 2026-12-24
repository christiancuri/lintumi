#!/usr/bin/env bash
# Tests publish.sh without the server: stand-ins for ssh and scp work on a local folder, and a local web server is the
# public address.
# Usage: apps/windows/scripts/test-publish.sh    (needs jq, curl, python3 and safe-rm)
set -euo pipefail

HERE="$(cd "$(dirname "$0")" && pwd)"
T="$(mktemp -d)"
SERVER=""
trap '[[ -z "$SERVER" ]] || { kill "$SERVER"; wait "$SERVER" 2>/dev/null || true; }; safe-rm "$T"' EXIT
mkdir -p "$T/bin" "$T/www"
export STATE="$T/state" RELEASE_HOST=test-host RELEASE_DIR="$T/www/windows" RETRY_DELAY=0 YES=1
export PATH="$T/bin:$PATH"

# state: "log" = every write; "fail" = name whose upload fails; "corrupt" = name damaged on the way; "down" = no answer.
cat >"$T/bin/ssh" <<'SSH'
#!/usr/bin/env bash
set -euo pipefail
[[ ! -e "$STATE/down" ]] || exit 255
[[ "${*: -2:1}" == test-host ]] || { echo "unexpected ssh $*" >&2; exit 2; }
mv() { command mv "$@"; echo "upload $(basename "${@: -1}")" >>"$STATE/log"; }
rm() { safe-rm "${@: -1}"; echo "delete $(basename "${@: -1}")" >>"$STATE/log"; }
sha256sum() { shasum -a 256 "$@"; }
export -f mv rm sha256sum
bash -c "${*: -1}"
SSH
cat >"$T/bin/scp" <<'SCP'
#!/usr/bin/env bash
set -euo pipefail
from="${*: -2:1}"; to="${*: -1}"
[[ "$to" == test-host:* ]] || { echo "unexpected scp $*" >&2; exit 2; }
[[ "$(cat "$STATE/fail" 2>/dev/null)" != "$(basename "$from")" ]] || { echo half >"${to#*:}"; exit 1; }
cp "$from" "${to#*:}"
[[ "$(cat "$STATE/corrupt" 2>/dev/null)" != "$(basename "$from")" ]] || echo x >>"${to#*:}"
SCP
chmod +x "$T/bin/ssh" "$T/bin/scp"

python3 -u -m http.server 0 --bind 127.0.0.1 --directory "$T/www" >"$T/server.log" 2>&1 &
SERVER=$!
for _ in $(seq 50); do grep -q 'port ' "$T/server.log" && break; sleep 0.1; done
FEED_URL="http://127.0.0.1:$(sed -n 's/.* port \([0-9]*\) .*/\1/p' "$T/server.log")/windows"
export FEED_URL
WWW="$RELEASE_DIR"

forget() { [[ ! -e "$1" ]] || safe-rm "$1"; }
reset() { forget "$WWW"; forget "$STATE"; mkdir -p "$STATE"; : >"$STATE/log"; }
sha() { shasum -a 256 "$1" | cut -d' ' -f1; }

# pack <version> [<previous version>]: a fake result of pack.sh in $T/<version>.
pack() {
  local dir="$T/$1" kinds="full" older='[]' kind file entries='[]'
  forget "$dir"; mkdir -p "$dir"
  if [[ -n "${2:-}" ]]; then kinds="full delta"; older="$(jq .Assets "$T/$2/releases.win-x64.json")"; fi
  for kind in $kinds; do
    file="Lintumi-$1-win-x64-$kind.nupkg"
    echo "$1 $kind ${CONTENT:-}" >"$dir/$file"
    entries="$(jq --arg v "$1" --arg f "$file" --arg k "$kind" --arg s "$(sha "$dir/$file" | tr a-f A-F)" --argjson z "$(($(wc -c <"$dir/$file")))" \
      '. + [{Version: $v, Type: (if $k == "full" then "Full" else "Delta" end), FileName: $f, SHA256: $s, Size: $z}]' <<<"$entries")"
  done
  jq -n --argjson a "$entries" --argjson b "$older" '{Assets: ($a + $b)}' >"$dir/releases.win-x64.json"
  echo "setup $1" >"$dir/lintumi-setup.exe"
  (cd "$dir" && for file in *; do echo "$(sha "$file")  $file"; done >"$T/sums" && mv "$T/sums" checksums.txt)
}
run() { "$HERE/publish.sh" "$@" >"$T/out" 2>&1; }
ok() { run "$@" || { cat "$T/out"; echo "FAILED: publish.sh $*"; exit 1; }; }
fails() { local text="$1"; shift; if run "$@" || ! grep -q -- "$text" "$T/out"; then cat "$T/out"; echo "FAILED: expected \"$text\""; exit 1; fi; }
# log_is <writes so far, short names>
log_is() {
  local log
  log="$(sed -e 's/Lintumi-//' -e 's/-win-x64-\([a-z]*\)\.nupkg/-\1/' -e 's/releases.win-x64.json/feed/' \
    -e 's/lintumi-setup.exe/setup/' "$STATE/log" | paste -sd, -)"
  [[ "$log" == "$1" ]] || { cat "$T/out"; echo "FAILED: wrote \"$log\", expected \"$1\""; exit 1; }
}
passed() { echo "ok - $*"; }

pack 1.0.0; pack 1.0.1 1.0.0; pack 1.0.2 1.0.1

reset
fails "needs --first-release" "$T/1.0.0"
touch "$STATE/down"
fails "cannot read test-host" "$T/1.0.0" --first-release
safe-rm "$STATE/down"
DRY_RUN=1 ok "$T/1.0.0" --first-release
grep -q "nothing was uploaded" "$T/out"; log_is ""; [[ ! -e "$WWW" ]]
passed "a dry run writes nothing, and a missing feed needs --first-release and an answer"

ok "$T/1.0.0" --first-release
log_is "upload 1.0.0-full,upload setup,upload feed"
passed "first release, in the safe order"

: >"$STATE/log"; ok "$T/1.0.1"
log_is "upload 1.0.1-full,upload 1.0.1-delta,upload setup,upload feed"
: >"$STATE/log"; ok "$T/1.0.2"
log_is "upload 1.0.2-full,upload 1.0.2-delta,upload setup,upload feed,delete 1.0.0-full"
[[ -f "$WWW/Lintumi-1.0.1-win-x64-delta.nupkg" && -f "$WWW/Lintumi-1.0.1-win-x64-full.nupkg" ]]
[[ "$(jq '.Assets | length' "$WWW/releases.win-x64.json")" == 5 ]]
passed "every delta, the last two full packages, and every version in the feed"

: >"$STATE/log"
fails "not newer" "$T/1.0.1"
fails "not the first release" "$T/1.0.0" --first-release
pack 1.0.3 1.0.0
fails "changed since this was packed" "$T/1.0.3"
mv "$WWW/releases.win-x64.json" "$T/feed"
fails "packages of other versions" "$T/1.0.0" --first-release
mv "$T/feed" "$WWW/releases.win-x64.json"
log_is ""
passed "refuses an old version, a second first release, a stale feed and a lost one"

pack 1.0.3 1.0.2
touch "$T/1.0.3/rehearsal"
fails "rehearsal is never published" "$T/1.0.3"
safe-rm "$T/1.0.3/rehearsal"
passed "refuses a rehearsal"

echo Lintumi-1.0.3-win-x64-delta.nupkg >"$STATE/corrupt"
fails "Nothing is live yet" "$T/1.0.3"
! grep -q 1.0.3 "$WWW/releases.win-x64.json" || { echo "FAILED: 1.0.3 went live"; exit 1; }
safe-rm "$STATE/corrupt"
fails "already published with other contents" "$T/1.0.3"
passed "a damaged upload never goes live and is never replaced"

reset
ok "$T/1.0.0" --first-release
for name in Lintumi-1.0.1-win-x64-delta.nupkg lintumi-setup.exe releases.win-x64.json; do
  echo "$name" >"$STATE/fail"
  fails "could not upload $name" "$T/1.0.1"
  cmp -s "$T/1.0.0/releases.win-x64.json" "$WWW/releases.win-x64.json" || { echo "FAILED: the feed changed"; exit 1; }
done
safe-rm "$STATE/fail"; : >"$STATE/log"
ok "$T/1.0.1"
log_is "upload feed"
: >"$STATE/log"; ok "$T/1.0.1"
log_is ""
passed "a failed upload leaves the old feed, and running again finishes the job"

# A rollback withdraws 1.0.2 from the feed; its number cannot be used again, the next one works.
ok "$T/1.0.2"
jq '.Assets |= map(select(.Version != "1.0.2"))' "$T/1.0.2/releases.win-x64.json" >"$WWW/releases.win-x64.json"
CONTENT=other pack 1.0.2 1.0.1
fails "already published with other contents" "$T/1.0.2"
pack 1.0.3 1.0.1; : >"$STATE/log"; ok "$T/1.0.3"
log_is "upload 1.0.3-full,upload 1.0.3-delta,upload setup,upload feed,delete 1.0.2-full"
passed "publishing after a rollback"

echo x >>"$T/1.0.3/lintumi-setup.exe"
fails "do not match" "$T/1.0.3"
passed "a changed file is refused"
