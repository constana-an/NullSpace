#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
name="The Model City P3 Same Desk"
app="$PWD/Build/$name.app"
codesign --verify --deep --strict "$app"
test "$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")" = 0.75.0
mkdir -p qa
bash verify-mac.sh > qa/p3y-16-native.txt
test "$(grep -c '^PASS:' qa/p3y-16-native.txt)" = 16
q="$PWD/qa/p3y-native";mkdir "$q"
"$app/Contents/MacOS/$name" -batchmode -logFile "$q/player.log" -city-seam-check beyond "$q" \
 -city-p3l-film -city-p3o-film -city-p3s-film -city-p3p-sound -city-p3y-film -city-p3t-film -city-p3v-film -city-p3w-film > "$q/stdout.txt"
grep '^PASS:' "$q"/{beyond,p3y-native,p3w-native,p3v-working-room-native}.txt
/usr/bin/python3 CandidateQA/sound-film.py "$q" --p3y-focus
/opt/homebrew/bin/ffmpeg -v error -xerror -i "$q/with-sound-p3y-fold.mp4" -map 0:v:0 -map 0:a:0 -f null -
/opt/homebrew/bin/ffprobe -v error -show_streams -show_format -of json "$q/with-sound-p3y-fold.mp4" > "$q/p3y-video-format.json"
