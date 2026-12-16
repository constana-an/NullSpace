#!/bin/bash
set -euo pipefail
here="$(cd "$(dirname "$0")" && pwd)"
app="$here/build/SanctuaryR4BondStudy.app"
mode="${1:-section}"
case "$mode" in r3|quiet|section|key|rhythm|arch|arch-rhythm|bond-soft|bond-strong) ;; *) exit 2;; esac
exe=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$app/Contents/Info.plist")
mkdir -p "$here/ManualProfiles/$mode"
exec "$app/Contents/MacOS/$exe" -operaCandidateProfile "$here/ManualProfiles/$mode" \
  -level Level_ParadoxSanctuary -sanctuaryR4 "$mode" -noupdatecheck \
  -screen-fullscreen 0 -screen-width 1280 -screen-height 720 -aa smaa-high
