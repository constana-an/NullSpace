#!/bin/bash
# Fixed-camera capture: capture.sh <tag> <shots.json> <outname> [extra args]
set -euo pipefail
cd "$(dirname "$0")"/../../..
tag="$1"; shots="$2"; name="$3"; shift 3
app="$PWD/Builds/SanctuaryCineV2/$tag/Sanctuary.app"
xb=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$app/Contents/Info.plist")
out="$PWD/Builds/SanctuaryCineV2/$tag/$name"; rm -rf "$out"; mkdir -p "$out/profile"
caffeinate -dims perl -e 'alarm shift;exec @ARGV' 900 "$app/Contents/MacOS/$xb" \
  -operaCandidateProfile "$out/profile" -level Level_ParadoxSanctuary -tour shots -tourShots "$shots" \
  -tourOut "$out" -aa smaa-high -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
  -logFile "$out/run.log" "$@" >"$out/console.txt" 2>&1 </dev/null || true
if grep -Eq 'focus=False|focus=lost|^\[Tour\] FAIL|TIMEOUT|^Shader error|Exception:' "$out/run.log"; then echo "CHECK $out/run.log"; grep -E 'focus=|FAIL|TIMEOUT|Exception' "$out/run.log" | head; exit 4; fi
ls "$out"/*.png | wc -l
