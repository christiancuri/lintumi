#!/usr/bin/env bash
# Prints what CHANGELOG.md says about one version, as Markdown. Fails when it says nothing.
#   scripts/changelog.sh 0.2.0
set -euo pipefail
cd "$(dirname "$0")/.."

notes="$(awk -v version="${1:?usage: scripts/changelog.sh x.y.z}" '
  /^## / { if (found) exit; found = ($2 == version); next }
  found
' CHANGELOG.md)"
# $( ) drops the blank lines at the end; this drops the ones at the start.
notes="$(sed '/./,$!d' <<<"$notes")"
[[ -n "$notes" ]] || { echo "error: CHANGELOG.md has no notes in \"## $1\"" >&2; exit 1; }
printf '%s\n' "$notes"
