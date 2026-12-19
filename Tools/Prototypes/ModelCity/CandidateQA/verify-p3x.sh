#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
name="The Model City P3 Same Desk"
app="$PWD/Build/$name.app"
codesign --verify --deep --strict "$app"
test "$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")" = 0.74.0
mkdir -p qa
bash verify-mac.sh > qa/p3x-16-native.txt
test "$(grep -c '^PASS:' qa/p3x-16-native.txt)" = 16
q="$PWD/qa/p3x-native"; mkdir "$q"
"$app/Contents/MacOS/$name" -batchmode -logFile "$q/player.log" -city-seam-check beyond "$q" \
 -city-p3l-film -city-p3o-film -city-p3s-film -city-p3p-sound -city-p3t-film -city-p3v-film -city-p3n-film -city-p3q-film -city-p3w-film > "$q/stdout.txt"
grep '^PASS:' "$q"/{beyond,p3w-native,p3v-same-light-native,p3v-working-room-native}.txt
/usr/bin/python3 CandidateQA/sound-film.py "$q" --p3w-focus
/usr/bin/python3 CandidateQA/cut-p3w.py "$q"
