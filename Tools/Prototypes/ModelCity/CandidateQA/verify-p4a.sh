#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
name="The Model City P3 Same Desk";app="$PWD/Build/$name.app"
codesign --verify --deep --strict "$app"
test "$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")" = 0.77.0
mkdir -p qa
bash verify-mac.sh > qa/p4a-16-native.txt
test "$(grep -c '^PASS:' qa/p4a-16-native.txt)" = 16
q="$PWD/qa/p4a-all-native";mkdir "$q"
"$app/Contents/MacOS/$name" -batchmode -logFile "$q/player.log" -city-seam-check beyond "$q" \
 -city-p4a-film -city-p3r-film -city-p3l-film -city-p3o-film -city-p3s-film -city-p3p-sound -city-p3n-film -city-p3z-film -city-p3t-film -city-p3w-film -city-p3y-film -city-p3v-film > "$q/stdout.txt"
grep '^PASS:' "$q"/{beyond,p3z-native,p3t-room-native,p3y-native,p3w-native,p3v-working-room-native,p3r-empty}.txt
/usr/bin/python3 CandidateQA/sound-film.py "$q" --p4a-focus
/opt/homebrew/bin/ffmpeg -v error -xerror -i "$q/movie-p3p-with-sound.mp4" -map 0:v:0 -map 0:a:0 -f null -
/opt/homebrew/bin/ffprobe -v error -show_streams -show_format -of json "$q/movie-p3p-with-sound.mp4" > "$q/p4a-video-timing.json"
