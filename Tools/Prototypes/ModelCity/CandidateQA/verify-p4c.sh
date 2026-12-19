#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
name="The Model City P3 Same Desk";app="$PWD/Build/$name.app"
codesign --verify --deep --strict "$app"
test "$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")" = 0.79.0
mkdir -p qa
bash verify-mac.sh > qa/p4c-16-native.txt
test "$(grep -c '^PASS:' qa/p4c-16-native.txt)" = 16
q=$(mktemp -d "$PWD/qa/p4c-native.XXXXXX");echo "$q" > qa/p4c-native-latest
"$app/Contents/MacOS/$name" -batchmode -logFile "$q/player.log" -city-seam-check beyond "$q" \
 -city-p4c-film -city-p4b-film -city-p4a-film -city-p3r-film -city-p3p-sound -city-p3z-film -city-p3v-film > "$q/stdout.txt"
grep '^PASS:' "$q"/{beyond,p3h-scale-native,p3i-cut-native,p3j-street-native,p3r-crossing-native,p4b-r09-physical-proof,p3v-working-room-native}.txt
test -s "$q/p4c-opening-window.txt" && test -s "$q/p4c-return-window.txt"
/usr/bin/python3 CandidateQA/sound-film.py "$q" --p4c-focus
/opt/homebrew/bin/ffmpeg -v error -xerror -i "$q/movie-p3p-with-sound.mp4" -map 0:v:0 -map 0:a:0 -f null -
/opt/homebrew/bin/ffprobe -v error -show_streams -show_format -of json "$q/movie-p3p-with-sound.mp4" > "$q/p4c-video.json"
