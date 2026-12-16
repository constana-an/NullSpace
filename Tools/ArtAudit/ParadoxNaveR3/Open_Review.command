#!/bin/bash
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
app="$here/build/SanctuaryNaveRimR3.app"
mode="${1:-sync-m}"
case "$mode" in baseline|jamb|splay|sync-s|sync-m|sync-l|rim-s|rim-m) ;; *) exit 2;; esac
exe=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$app/Contents/Info.plist")
mkdir -p "$here/ManualProfiles/$mode"
exec "$app/Contents/MacOS/$exe" -operaCandidateProfile "$here/ManualProfiles/$mode" \
  -level Level_ParadoxSanctuary -sanctuaryR3 "$mode" -noupdatecheck \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -aa smaa-high
