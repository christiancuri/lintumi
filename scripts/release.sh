#!/usr/bin/env bash
# Publishes one version of lintumi: Android, Mac and Windows, always the three together. See docs/releasing.md.
#
#   DRY_RUN=1 scripts/release.sh    checks everything, changes nothing
#   scripts/release.sh              checks everything, asks, publishes (YES=1 does not ask)
#   --first-windows-release         only for the very first Windows version: starts its update feed
#
# The version comes from the VERSION file, and the builds are already made. Safe to run again after a stop: each step
# looks at what is live first. Nobody sees half a release on GitHub: it stays a draft until the update feeds are up.
set -euo pipefail
cd "$(dirname "$0")/.."

REPO="christiancuri/lintumi"
# The Android release key. Public: every APK carries it. A phone refuses an update signed with another one.
APK_CERT_SHA1="f12a9f55bfa6cb0724e934e45177c090754e70b1"

step() { printf '\n==> %s\n' "$*"; }
ok() { printf 'ok       %s\n' "$*"; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }
problems=0
problem() { printf 'PROBLEM  %s\n' "$*" >&2; problems=$((problems + 1)); }
sha() { shasum -a 256 "$1" | cut -d' ' -f1; }

# newer <a> <b>: a comes after b.
newer() { [[ "$1" != "$2" && "$(printf '%s\n%s\n' "$1" "$2" | sort -t. -k1,1n -k2,2n -k3,3n | tail -1)" == "$1" ]]; }

VERSION="$(tr -d '[:space:]' <VERSION)"
[[ "$VERSION" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "the VERSION file must have x.y.z"
FIRST_WINDOWS=()
case "$*" in
  "") ;;
  --first-windows-release) FIRST_WINDOWS=(--first-release) ;;
  *) die "usage: [DRY_RUN=1] [YES=1] scripts/release.sh [--first-windows-release]. The version comes from the VERSION file" ;;
esac
TAG="v$VERSION"
APK="apps/android/dist/lintumi-$VERSION.apk"
DMG="apps/macos/build/release/dist/lintumi-$VERSION.dmg"
WINDOWS_DIR="apps/windows/artifacts/release/$VERSION"
WORK="$(mktemp -d)"
trap 'safe-rm "$WORK"' EXIT
SETUP="$WORK/lintumi-$VERSION-setup.exe" # On our server the name has no version.
SUMS="$WORK/checksums.txt"

# ---- Checks: all of them, so that one run shows everything that is missing ----

check_code() {
  [[ "$(git branch --show-current)" == main ]] || problem "not on the main branch"
  [[ -z "$(git status --porcelain)" ]] || problem "there are changes without a commit"
  HEAD_SHA="$(git rev-parse HEAD)"
  local remote runs
  remote="$(git ls-remote origin refs/heads/main | cut -f1)"
  [[ "$remote" == "$HEAD_SHA" ]] && ok "main is pushed" || problem "main here is not main on GitHub: push or pull first"
  runs="$(gh run list --repo "$REPO" --commit "$HEAD_SHA" --event push --limit 50 --json status,conclusion \
    -q '.[] | .status + " " + .conclusion')" || { problem "cannot read the CI runs"; return; }
  if [[ -z "$runs" ]]; then
    problem "CI did not run on this commit"
  elif grep -qvxE 'completed (success|skipped|neutral)' <<<"$runs"; then
    problem "CI is not green on this commit"
  else
    ok "CI is green"
  fi
}

# Sets RELEASE to none, draft or public.
check_github() {
  local releases tag draft tagged
  RELEASE=none
  releases="$(gh api --paginate "repos/$REPO/releases" -q '.[] | [.tag_name, (.draft | tostring)] | @tsv')" \
    || { problem "cannot read the GitHub releases"; return; }
  while IFS=$'\t' read -r tag draft; do
    [[ -n "$tag" ]] || continue
    if [[ "$tag" == "$TAG" ]]; then
      if [[ "$draft" == true ]]; then RELEASE=draft; else RELEASE=public; fi
    elif [[ "$draft" == false && "$tag" =~ ^v[0-9]+\.[0-9]+\.[0-9]+$ ]]; then
      newer "$VERSION" "${tag#v}" || problem "$VERSION is not newer than $tag on GitHub"
    fi
  done <<<"$releases"
  # For an annotated tag, the line with ^{} has the commit.
  tagged="$(git ls-remote origin "refs/tags/$TAG" "refs/tags/$TAG^{}" | tail -1 | cut -f1)"
  [[ -z "$tagged" || "$tagged" == "$HEAD_SHA" ]] || problem "$TAG is already the tag of another commit"
  ok "GitHub release $TAG: $RELEASE"
}

check_android() {
  [[ -f "$APK" ]] || { problem "no Android app: $APK (cd apps/android && ./gradlew dist)"; return; }
  local sdk tools badging
  sdk="${ANDROID_HOME:-$(sed -n 's/^sdk\.dir=//p' apps/android/local.properties 2>/dev/null)}"
  tools="$(ls -d "$sdk"/build-tools/* 2>/dev/null | sort -V | tail -1)"
  [[ -n "$tools" ]] || { problem "no Android build tools: set ANDROID_HOME"; return; }
  badging="$("$tools/aapt2" dump badging "$APK")" || { problem "$APK cannot be read"; return; }
  grep -q "^package: name='com.lintumi.app' .*versionName='$VERSION'" <<<"$badging" || problem "$APK is not com.lintumi.app $VERSION"
  "$tools/apksigner" verify --print-certs "$APK" >"$WORK/apk.txt" 2>&1 || problem "$APK is not signed"
  if grep -qi "SHA-1 digest: $APK_CERT_SHA1" "$WORK/apk.txt"; then ok "Android $VERSION"; else problem "$APK does not have the release key"; fi
}

# check_app <name> <file> <how to make it> <command...>: the publish script of each computer app knows its own checks.
check_app() {
  local name="$1" file="$2" how="$3"
  shift 3
  [[ -f "$file" ]] || { problem "no $name app: $file ($how)"; return; }
  if DRY_RUN=1 "$@" >"$WORK/check.txt" 2>&1; then ok "$name $VERSION"; else
    sed 's/^/         /' "$WORK/check.txt" >&2
    problem "$name is not ready"
  fi
}

mac() { make -s -C apps/macos publish VERSION="$VERSION"; }
windows() { apps/windows/scripts/publish.sh "$WINDOWS_DIR" ${FIRST_WINDOWS[@]+"${FIRST_WINDOWS[@]}"}; }

step "Checking lintumi $VERSION"
for tool in git gh make shasum safe-rm; do command -v "$tool" >/dev/null || die "$tool is missing"; done
check_code
check_github
if scripts/changelog.sh "$VERSION" >"$WORK/notes.md"; then ok "notes in CHANGELOG.md"; else problem "write the notes of $VERSION in CHANGELOG.md"; fi
check_android
check_app Mac "$DMG" "cd apps/macos && make release" mac
check_app Windows "$WINDOWS_DIR/Lintumi-$VERSION-win-x64-full.nupkg" "apps/windows/scripts/pack.sh" windows
[[ "$problems" == 0 ]] || die "$problems problem(s): nothing was published"

cp "$WINDOWS_DIR/lintumi-setup.exe" "$SETUP"
for file in "$APK" "$DMG" "$SETUP"; do printf '%s  %s\n' "$(sha "$file")" "$(basename "$file")"; done >"$SUMS"
step "To publish"
cat "$SUMS"
if [[ "${DRY_RUN:-0}" == 1 ]]; then
  echo "DRY_RUN=1: nothing was published"
  exit 0
fi
if [[ "${YES:-0}" != 1 ]]; then
  printf '\npublish lintumi %s for Android, Mac and Windows? [y/N] ' "$VERSION"
  read -r answer </dev/tty || answer=""
  [[ "$answer" == [yY]* ]] || die "nothing was published"
fi

# ---- Publishing ----

# The files on GitHub, as "name sha256:...".
assets() { gh release view "$TAG" --repo "$REPO" --json assets -q '.assets[] | .name + " " + .digest'; }

step "GitHub release $TAG"
if [[ "$RELEASE" == none ]]; then
  gh release create "$TAG" --repo "$REPO" --draft --target "$HEAD_SHA" --title "lintumi $VERSION" --notes-file "$WORK/notes.md"
elif [[ "$RELEASE" == draft ]]; then
  gh release edit "$TAG" --repo "$REPO" --draft --target "$HEAD_SHA" --title "lintumi $VERSION" --notes-file "$WORK/notes.md"
fi
there="$(assets)"
for file in "$APK" "$DMG" "$SETUP" "$SUMS"; do
  name="$(basename "$file")"
  if grep -qxF "$name sha256:$(sha "$file")" <<<"$there"; then
    echo "$name is there"
  elif [[ "$RELEASE" == public ]]; then
    die "$TAG is public with another $name: a published version never changes"
  else
    gh release upload "$TAG" "$file" --repo "$REPO" --clobber
  fi
done
there="$(assets)"
for file in "$APK" "$DMG" "$SETUP" "$SUMS"; do
  grep -qxF "$(basename "$file") sha256:$(sha "$file")" <<<"$there" || die "$(basename "$file") on GitHub is not the one here"
done

step "Mac update feed"
YES=1 mac
step "Windows update feed"
YES=1 windows

step "GitHub release $TAG goes public"
[[ "$RELEASE" == public ]] || gh release edit "$TAG" --repo "$REPO" --draft=false --latest
latest="$(gh api "repos/$REPO/releases/latest" -q .tag_name)"
[[ "$latest" == "$TAG" ]] || die "the latest release on GitHub is $latest, not $TAG"

step "lintumi $VERSION is out: Android, Mac and Windows"
echo "https://github.com/$REPO/releases/tag/$TAG"
