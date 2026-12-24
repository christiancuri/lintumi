#!/usr/bin/env bash
# Tests release.sh with invented files and a pretend GitHub, git and publish scripts. Touches nothing real, needs no network.
set -euo pipefail
cd "$(dirname "$0")"

T="$(mktemp -d)"
trap 'safe-rm "$T"' EXIT
export T
mkdir -p "$T/bin" "$T/repo/scripts" "$T/repo/apps/android/dist" "$T/repo/apps/macos/build/release/dist" \
  "$T/repo/apps/windows/scripts" "$T/repo/apps/windows/artifacts/release/0.2.0" "$T/sdk/build-tools/36.0.0"
cp release.sh changelog.sh "$T/repo/scripts/"
cd "$T/repo"
echo 0.2.0 >VERSION
printf '# Changelog\n\n## 0.2.0\n\n- New.\n\n## 0.1.0\n\n- First.\n' >CHANGELOG.md
APK=apps/android/dist/lintumi-0.2.0.apk
DMG=apps/macos/build/release/dist/lintumi-0.2.0.dmg
WIN=apps/windows/artifacts/release/0.2.0
echo apk >"$APK"; echo dmg >"$DMG"; echo setup >"$WIN/lintumi-setup.exe"; echo full >"$WIN/Lintumi-0.2.0-win-x64-full.nupkg"

fake() { { echo '#!/usr/bin/env bash'; cat; } >"$1"; chmod +x "$1"; }
fake "$T/bin/git" <<'EOF'
case "$*" in
  "branch --show-current") echo main ;;
  "status --porcelain") cat "$T/dirty" 2>/dev/null || true ;;
  "rev-parse HEAD") echo abc ;;
  "ls-remote origin refs/heads/main") printf '%s\trefs/heads/main\n' "${REMOTE_SHA:-abc}" ;;
  "ls-remote origin refs/tags/"*) ;;
  *) echo "unexpected: git $*" >&2; exit 1 ;;
esac
EOF
fake "$T/bin/gh" <<'EOF'
state="$(cat "$T/state")"
case "$*" in
  "run list "*) echo "${CI:-completed success}" ;;
  "api "*"/releases/latest "*) if [[ "$state" == public ]]; then echo v0.2.0; else echo v0.1.0; fi ;;
  "api "*"/releases "*)
    printf '%s\tfalse\n' "${LIVE:-v0.1.0}"
    case "$state" in draft) printf 'v0.2.0\ttrue\n' ;; public) printf 'v0.2.0\tfalse\n' ;; esac ;;
  "release view "*) for f in "$T"/assets/*; do [[ ! -f "$f" ]] || echo "$(basename "$f") sha256:$(shasum -a 256 "$f" | cut -d' ' -f1)"; done ;;
  "release create "*" --draft "*) echo draft >"$T/state"; echo "github draft" >>"$T/log" ;;
  "release edit "*"--draft=false"*) echo public >"$T/state"; echo "github public" >>"$T/log" ;;
  "release edit "*" --draft "*) ;;
  "release upload "*) cp "$4" "$T/assets/"; echo "upload $(basename "$4")" >>"$T/log" ;;
  *) echo "unexpected: gh $*" >&2; exit 1 ;;
esac
EOF
fake "$T/publish" <<'EOF'
[[ "${DRY_RUN:-0}" != 1 ]] || { [[ "${BAD:-}" != "$1" ]] || { echo "bad $1" >&2; exit 1; }; exit 0; }
[[ "${YES:-0}" == 1 ]] || { echo "$1 would ask" >&2; exit 1; }
[[ "${STOP:-}" != "$1" ]] || exit 1
echo "$1 feed" >>"$T/log"
EOF
fake "$T/bin/make" <<<'exec "$T/publish" mac'
fake apps/windows/scripts/publish.sh <<<'[[ "$1" == apps/windows/artifacts/release/0.2.0 ]] || exit 1; echo "${2:-}" >"$T/first"; exec "$T/publish" windows'
fake "$T/sdk/build-tools/36.0.0/aapt2" <<'EOF'
echo "package: name='com.lintumi.app' versionCode='200' versionName='${APK_VERSION:-0.2.0}'"
EOF
fake "$T/sdk/build-tools/36.0.0/apksigner" <<<'echo "Signer #1 certificate SHA-1 digest: ${APK_KEY:-f12a9f55bfa6cb0724e934e45177c090754e70b1}"'
export PATH="$T/bin:$PATH" ANDROID_HOME="$T/sdk"

reset() { echo none >"$T/state"; : >"$T/log"; safe-rm "$T/assets" >/dev/null; mkdir "$T/assets"; }
fail() { echo "FAILED: $*" >&2; cat "$T/out" >&2; exit 1; }
passes() { local what="$1"; shift; env "$@" scripts/release.sh >"$T/out" 2>&1 || fail "$what"; echo "ok: $what"; }
# refuses <what> <text> <env...>: stops, says why, and publishes nothing.
refuses() {
  local what="$1" text="$2"; shift 2
  reset
  if env "$@" YES=1 scripts/release.sh >"$T/out" 2>&1; then fail "$what was accepted"; fi
  grep -q "$text" "$T/out" || fail "$what: no reason given"
  [[ ! -s "$T/log" ]] || fail "$what: something was published"
  echo "ok: refuses $what"
}
log_is() { [[ "$(tr '\n' ',' <"$T/log")" == "$1" ]] || { cat "$T/log" >&2; fail "wrong order"; }; }
mkdir "$T/assets"

reset
passes "a dry run" DRY_RUN=1
log_is ""

FILES="upload lintumi-0.2.0.apk,upload lintumi-0.2.0.dmg,upload lintumi-0.2.0-setup.exe,upload checksums.txt,"
passes "a release" YES=1
log_is "github draft,${FILES}mac feed,windows feed,github public,"
(cd "$T/assets" && shasum -a 256 -c checksums.txt >/dev/null) || fail "checksums"
passes "the same release again" YES=1
log_is "github draft,${FILES}mac feed,windows feed,github public,mac feed,windows feed,"
echo other >"$DMG"
if YES=1 scripts/release.sh >"$T/out" 2>&1; then fail "a public file was replaced"; fi
grep -q "never changes" "$T/out" || fail "a public file: no reason given"
echo dmg >"$DMG"
echo "ok: never replaces a public file"

reset
if STOP=windows YES=1 scripts/release.sh >"$T/out" 2>&1; then fail "went on after a stop"; fi
log_is "github draft,${FILES}mac feed,"
[[ "$(cat "$T/state")" == draft ]] || fail "public after a stop"
passes "going on after a stop" YES=1
log_is "github draft,${FILES}mac feed,mac feed,windows feed,github public,"

reset
DRY_RUN=1 scripts/release.sh --first-windows-release >"$T/out" 2>&1 || fail "first Windows release"
[[ "$(cat "$T/first")" == --first-release ]] || fail "--first-release was not passed on"
echo "ok: first Windows release"

for file in "$APK" "$DMG" "$WIN/Lintumi-0.2.0-win-x64-full.nupkg"; do
  mv "$file" "$T/away"
  refuses "a release without $(basename "$file")" "no .* app"
  mv "$T/away" "$file"
done
refuses "a red CI" "not green" CI="completed failure"
refuses "a running CI" "not green" CI="in_progress "
refuses "a commit that is not pushed" "push or pull" REMOTE_SHA=def
refuses "an old version" "not newer" LIVE=v0.10.0
refuses "an APK of another version" "is not com.lintumi.app 0.2.0" APK_VERSION=0.1.0
refuses "an APK with another key" "release key" APK_KEY=00
refuses "a bad Mac build" "Mac is not ready" BAD=mac
refuses "a bad Windows build" "Windows is not ready" BAD=windows
echo " M file" >"$T/dirty"
refuses "changes without a commit" "without a commit"
safe-rm "$T/dirty" >/dev/null
echo 0.3.0 >VERSION
refuses "a version without notes" "write the notes"
echo "all passed"
