#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
ref="${1:?path to prior Mac app}"; fixture="${2:?path to native QA fixture directory}"
r="${P4D_PROFILE_APP:-$PWD/Build/The Model City P3 Same Desk.app}"
pool=$(mktemp -d "$PWD/qa/p4d-profile.XXXXXX");echo "$pool" > qa/p4d-profile-latest
name="The Model City P3 Same Desk"
for scene in sun north outside;do
 f="$fixture/profile-$scene.json"
 [[ "$scene" != outside ]] || f="$fixture/chapter.json"
 for ver in P4C P4D;do
   app="$ref";[[ "$ver" != P4D ]] || app="$r"
   d="$pool/$scene-$ver";mkdir "$d";cp "$f" "$d/chapter.json"
   "$app/Contents/MacOS/$name" -screen-fullscreen 0 -screen-width 1280 -screen-height 800 -logFile "$d/player.log" \
     -city-seam-check p3u-profile "$d" -city-p3u-profile "$scene" 1280 800 normal > "$d/stdout.txt"
   grep '^PASS:' "$d/p3u-profile.txt"
 done
done
