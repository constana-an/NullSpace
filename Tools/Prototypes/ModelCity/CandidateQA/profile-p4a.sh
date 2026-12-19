#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
r="${P4A_FIXTURES:-$PWD/qa/p4a-all-native}"; pool="$PWD/qa/p4a-profile";mkdir "$pool"
name="The Model City P3 Same Desk"
for scene in canyon outside;do
 [[ "$scene" != outside ]] && fixture="$r/profile-canyon.json" || fixture="$r/chapter.json"
 for ver in P3Z P4A;do
   if [ "$ver" = P3Z ];then app="${1:?provide the original Mac .app}";else app="${P4A_PROFILE_APP:-$PWD/Build/$name.app}";fi
   d="$pool/$scene-$ver";mkdir "$d"
   cp "$fixture" "$d/chapter.json"
   "$app/Contents/MacOS/$name" -screen-fullscreen 0 -screen-width 1280 -screen-height 800 -logFile "$d/player.log" \
    -city-seam-check p3u-profile "$d" -city-p3u-profile "$scene" 1280 800 normal > "$d/stdout.txt"
   grep '^PASS:' "$d/p3u-profile.txt"
 done
done
