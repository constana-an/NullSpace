#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
p="The Model City P3 Same Desk"; r="$PWD/qa/p3v-native"; mkdir -p "$PWD/qa/p3v-profile"
for scene in sun north outside;do
 if [[ "$scene" = outside ]];then source="$r/chapter.json"; else source="$r/profile-$scene.json";fi
 d="$PWD/qa/p3v-profile/$scene"; mkdir "$d"
 cp "$source" "$d/chapter.json"
 "$PWD/Build/$p.app/Contents/MacOS/$p" -screen-fullscreen 0 -screen-width 1280 -screen-height 800 -logFile "$d/player.log" \
    -city-seam-check p3u-profile "$d" -city-p3u-profile "$scene" 1280 800 normal > "$d/stdout.txt"
 grep '^PASS:' "$d/p3u-profile.txt"
done
