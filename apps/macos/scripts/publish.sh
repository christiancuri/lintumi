#!/usr/bin/env bash
# Puts the release made by scripts/release.sh on our own server, for Sparkle and for the site.
#
# Usage: make publish VERSION=x.y.z [YES=1] [DRY_RUN=1]
#        DRY_RUN=1 stops before the upload. The files to upload are then in build/release/dist.
# Env:   RELEASE_HOST    ssh host (default: personal-vps)
#        RELEASE_DIR     folder there (default: /opt/lintumi/releases)
#
# The app reads https://lintumi.com/releases/appcast.xml. It lists every version, newest first; each item points at
# that version's DMG and is signed with the EdDSA key of the login keychain, account "lintumi" (make sparkle-key).
# lintumi.dmg is the newest DMG under a name that never changes. The appcast goes last: until then nobody is told.
# Release notes come from the root CHANGELOG.md. Safe to run again: what is already live is only checked.
# scripts/release.sh at the root runs this together with the other apps: every release has all of them.
set -euo pipefail

HOST="${RELEASE_HOST:-personal-vps}"
DIR="${RELEASE_DIR:-/opt/lintumi/releases}"
SITE="https://lintumi.com"
BASE_URL="$SITE/releases"
MIN_SYSTEM_VERSION="26.0"
SPARKLE_ACCOUNT="lintumi"
APP_TITLE="lintumi"

step() { printf '\n==> %s\n' "$*"; }
warn() { printf 'warning: %s\n' "$*" >&2; }
die() { printf 'error: %s\n' "$*" >&2; exit 1; }
remote() { ssh -o BatchMode=yes -o ConnectTimeout=15 "$HOST" "$@"; }

# version_gt <a> <b>: true when a > b (numeric x.y.z compare).
version_gt() {
  local IFS=. a b i
  read -r -a a <<<"$1"
  read -r -a b <<<"$2"
  for i in 0 1 2; do
    ((10#${a[i]} > 10#${b[i]})) && return 0
    ((10#${a[i]} < 10#${b[i]})) && return 1
  done
  return 1
}

# Minimal Markdown -> HTML for the Sparkle release notes (headings, bullets,
# paragraphs, `code`, **bold**). Input is escaped first, so "]]>" can't end the CDATA.
md_to_html() {
  sed -e 's/&/\&amp;/g' -e 's/</\&lt;/g' -e 's/>/\&gt;/g' | awk '
    function inline(s) {
      while (match(s, /`[^`]+`/)) s = substr(s, 1, RSTART-1) "<code>" substr(s, RSTART+1, RLENGTH-2) "</code>" substr(s, RSTART+RLENGTH)
      while (match(s, /\*\*[^*]+\*\*/)) s = substr(s, 1, RSTART-1) "<b>" substr(s, RSTART+2, RLENGTH-4) "</b>" substr(s, RSTART+RLENGTH)
      return s
    }
    function close_list() { if (inlist) { print "</ul>"; inlist = 0 } }
    /^[[:space:]]*$/ { close_list(); next }
    /^#+ / { close_list(); sub(/^#+ /, ""); print "<h3>" inline($0) "</h3>"; next }
    /^[[:space:]]*[-*] / { if (!inlist) { print "<ul>"; inlist = 1 } sub(/^[[:space:]]*[-*] /, ""); print "<li>" inline($0) "</li>"; next }
    { close_list(); print "<p>" inline($0) "</p>" }
    END { close_list() }
  '
}

empty_appcast() {
  cat <<XML
<?xml version="1.0" encoding="utf-8"?>
<rss version="2.0" xmlns:sparkle="http://www.andymatuschak.org/xml-namespaces/sparkle" xmlns:dc="http://purl.org/dc/elements/1.1/">
  <channel>
    <title>$APP_TITLE</title>
    <link>$BASE_URL/appcast.xml</link>
    <description>Updates for $APP_TITLE</description>
    <language>en</language>
  </channel>
</rss>
XML
}

# appcast_item <version> <build> <dmg url> <length> <ed signature> <notes html file>
appcast_item() {
  cat <<XML
    <item>
      <title>$APP_TITLE $1</title>
      <link>$SITE</link>
      <pubDate>$(LC_ALL=C date -u '+%a, %d %b %Y %H:%M:%S +0000')</pubDate>
      <sparkle:version>$2</sparkle:version>
      <sparkle:shortVersionString>$1</sparkle:shortVersionString>
      <sparkle:minimumSystemVersion>$MIN_SYSTEM_VERSION</sparkle:minimumSystemVersion>
      <description><![CDATA[
$(cat "$6")
      ]]></description>
      <enclosure url="$3" length="$4" type="application/octet-stream" sparkle:edSignature="$5"/>
    </item>
XML
}

# insert_item <appcast in> <item file> <appcast out>: new item goes first (before
# the first existing <item>, or before </channel> in an empty feed).
insert_item() {
  awk -v itemfile="$2" '
    function emit(   l) { while ((getline l < itemfile) > 0) print l; close(itemfile); done = 1 }
    !done && /<item>/ { emit() }
    !done && /<\/channel>/ { emit() }
    { print }
  ' "$1" >"$3"
  grep -q "<sparkle:shortVersionString>" "$3" || return 1
}


# fetch_appcast <out>: the feed on the server, or an empty one before the first release. Never an empty one because
# the server did not answer: that would drop the older versions.
fetch_appcast() {
  remote "if [ -f '$DIR/appcast.xml' ]; then cat '$DIR/appcast.xml'; fi" >"$1" || die "cannot read $HOST:$DIR over ssh"
  if [[ -s "$1" ]]; then
    xmllint --noout "$1" || die "the feed on the server is not well-formed"
  else
    empty_appcast >"$1"
    echo "no feed on the server yet: starting one"
  fi
}

# put <file> <name>: never leaves half a file under its real name.
put() {
  scp -q -o BatchMode=yes "$1" "$HOST:$DIR/.$2.part"
  remote "chmod 644 '$DIR/.$2.part' && mv -f '$DIR/.$2.part' '$DIR/$2'"
  echo "$2"
}

# verify <dmg> <appcast>: what the site gives is what is here.
verify() {
  step "Verifying"
  # Asks for the file itself, not for a copy that a cache may have.
  curl -fsSL -H 'Cache-Control: no-cache' "$BASE_URL/appcast.xml" | cmp - "$2" || die "$BASE_URL/appcast.xml is not the new feed"
  local url
  for url in "$BASE_URL/$(basename "$1")" "$BASE_URL/lintumi.dmg"; do
    [[ "$(curl -fsSL "$url" | shasum -a 256 | cut -d' ' -f1)" == "$(shasum -a 256 "$1" | cut -d' ' -f1)" ]] \
      || die "$url is not the DMG of this version"
  done
  echo "live: $BASE_URL/$(basename "$1")"
}

main() {
  cd "$(dirname "$0")/.."
  local dist="$PWD/build/release/dist" work="$PWD/build/release/publish" version="${VERSION:-}"
  [[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ ]] || die "usage: make publish [YES=1] [DRY_RUN=1]"
  [[ "$version" == "$(tr -d '[:space:]' <../../VERSION)" ]] || die "$version is not the version in the VERSION file, which all the apps share"
  local name="lintumi-$version" app="$PWD/build/release/export/lintumi.app"
  local dmg="$dist/$name.dmg" zip="$dist/$name.zip" appcast="$dist/appcast.xml"

  step "Checking $name"
  [[ -f "$dmg" && -f "$zip" && -d "$app" ]] || die "no release of $version here: run make release VERSION=$version"
  (cd "$dist" && shasum -a 256 -c checksums.txt) || die "the files changed after make release"
  xcrun stapler validate -q "$dmg" || die "$name.dmg is not notarized"
  local build key
  [[ "$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")" == "$version" ]] \
    || die "the exported app is not $version"
  build="$(/usr/libexec/PlistBuddy -c 'Print CFBundleVersion' "$app/Contents/Info.plist")"

  local sparkle
  sparkle="$(scripts/sparkle-tools.sh)" || die "could not find or download the Sparkle tools"
  key="$("$sparkle/generate_keys" --account "$SPARKLE_ACCOUNT" -p)" || die "no Sparkle key in the login keychain: make sparkle-key"
  # Another key would lock out everybody who has this version.
  [[ "$key" == "$(/usr/libexec/PlistBuddy -c 'Print SUPublicEDKey' "$app/Contents/Info.plist")" ]] \
    || die "the app does not have the public half of the '$SPARKLE_ACCOUNT' key"

  mkdir -p "$work"
  local notes="$work/notes.md"
  ../../scripts/changelog.sh "$version" >"$notes"
  md_to_html <"$notes" >"$work/notes.html"

  step "Appcast"
  fetch_appcast "$work/feed.xml"
  local newest signature length
  newest="$(sed -n 's:.*<sparkle\:shortVersionString>\(.*\)</sparkle\:shortVersionString>.*:\1:p' "$work/feed.xml" | head -1)"
  if [[ "$newest" == "$version" ]]; then
    signature="$(sed -n 's/.*sparkle:edSignature="\([^"]*\)".*/\1/p' "$work/feed.xml" | head -1)"
    "$sparkle/sign_update" --account "$SPARKLE_ACCOUNT" --verify "$dmg" "$signature" \
      || die "$version is already live with another DMG: a published version never changes"
    cp "$work/feed.xml" "$appcast"
    echo "$version is already live, with this DMG"
    [[ "${DRY_RUN:-0}" == 1 ]] || verify "$dmg" "$appcast"
    return 0
  fi
  [[ -z "$newest" ]] || version_gt "$version" "$newest" || die "$version is not newer than $newest, already published"
  signature="$("$sparkle/sign_update" --account "$SPARKLE_ACCOUNT" -p "$dmg")" || die "sign_update failed"
  length="$(stat -f %z "$dmg")"
  "$sparkle/sign_update" --account "$SPARKLE_ACCOUNT" --verify "$dmg" "$signature" || die "the signature does not verify"
  appcast_item "$version" "$build" "$BASE_URL/$name.dmg" "$length" "$signature" "$work/notes.html" >"$work/item.xml"
  insert_item "$work/feed.xml" "$work/item.xml" "$appcast" || die "could not add the version to the feed"
  xmllint --noout "$appcast" || die "the new feed is not well-formed"
  cp "$dmg" "$dist/lintumi.dmg"
  echo "$(grep -c '<item>' "$appcast") version(s), newest $version ($build)"

  step "To upload to $HOST:$DIR"
  ls -lh "$dmg" "$dist/lintumi.dmg" "$zip" "$dist/checksums.txt" "$appcast"
  if [[ "${DRY_RUN:-0}" == 1 ]]; then
    echo "DRY_RUN=1: nothing was uploaded"
    return 0
  fi
  if [[ "${YES:-0}" != 1 ]]; then
    local answer
    printf '\npublish %s %s (build %s)? [y/N] ' "$APP_TITLE" "$version" "$build"
    read -r answer </dev/tty || answer=""
    [[ "$answer" == [yY]* ]] || die "aborted"
  fi

  step "Uploading"
  remote "mkdir -p '$DIR' && chmod 755 '$DIR'"
  put "$dmg" "$name.dmg"
  put "$zip" "$name.zip"
  put "$dist/checksums.txt" checksums.txt
  put "$dist/lintumi.dmg" lintumi.dmg
  put "$appcast" appcast.xml

  verify "$dmg" "$appcast"
}

if [[ "${BASH_SOURCE[0]:-}" == "$0" ]]; then
  main "$@"
fi
