#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."; app="The Model City P3 Same Desk"
r="$PWD/qa/candidate-route"
out="$PWD/qa/profile"; mkdir -p "$out"
test -z "$(ls -A "$out")"
printf '%s\n' "$1" > "$out/mode.txt"
for setting in "$1";do
 for spec in canyon glass sun north outside;do
  if [[ "$spec" == outside ]]; then fixture="$r/chapter.json"; else fixture="$r/profile-$spec.json"; fi
  for resolution in 1280x800 800x500; do
   w=${resolution%x*};h=${resolution#*x}
   p="$out/$spec-$resolution-$setting"; mkdir -p "$p"
   cp "$fixture" "$p/chapter.json"
   "$PWD/Build/$app.app/Contents/MacOS/$app" -screen-fullscreen 0 -screen-width "$w" -screen-height "$h" \
     -logFile "$p/player.log" -city-seam-check p3u-profile "$p" -city-p3u-profile "$spec" "$w" "$h" "$setting" > "$p/stdout.log"
   cat "$p/p3u-profile.txt"; grep -q '^PASS:' "$p/p3u-profile.txt"
  done
 done
done
