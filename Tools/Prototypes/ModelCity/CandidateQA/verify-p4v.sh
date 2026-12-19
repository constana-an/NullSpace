#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
name="The Model City P3 Same Desk";app="$PWD/Build/$name.app"
codesign --verify --deep --strict "$app"
test "$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")" = 0.98.0
mkdir -p qa
bash verify-mac.sh > qa/p4v-16-native.txt
test "$(grep -c '^PASS:' qa/p4v-16-native.txt)" = 16
q=$(mktemp -d "$PWD/qa/p4v-native.XXXXXX");echo "$q" > qa/p4v-native-latest
"$app/Contents/MacOS/$name" -batchmode -logFile "$q/player.log" -city-seam-check beyond "$q" \
 -city-p4h-film -city-p4i-film -city-p4j-film -city-p4k-film -city-p4l-film -city-p4m-film -city-p4n-film -city-p4o-film -city-p4p-film -city-p4q-film -city-p4r-film -city-p4s-film -city-p4t-film -city-p4u-film -city-p4v-film -city-p3y-film -city-p4e-film -city-p4d-film -city-p4c-film -city-p3l-film -city-p3w-film -city-north-p2-movie -city-p4b-film -city-p4a-film -city-p3r-film -city-p3p-sound -city-p3z-film -city-p3v-film > "$q/stdout.txt"
grep '^PASS:' "$q"/{beyond,p3h-scale-native,p3i-cut-native,p3j-street-native,p3r-crossing-native,p4b-r09-physical-proof,p3v-working-room-native}.txt
for f in p4h-two-beats p4e-entry-register p4e-return-latch-action p4e-return-register p4d-actual-shadow-states p4d-north-three-depths;do test -s "$q/$f.txt";cat "$q/$f.txt";done
/usr/bin/python3 CandidateQA/sound-film.py "$q" --p4v-focus
/opt/homebrew/bin/ffmpeg -v error -xerror -i "$q/movie-p3p-with-sound.mp4" -map 0:v:0 -map 0:a:0 -f null -
/opt/homebrew/bin/ffprobe -v error -show_streams -show_format -of json "$q/movie-p3p-with-sound.mp4" > "$q/p4v-video.json"

/usr/bin/python3 CandidateQA/verify-p4i-masks.py "$q" | tee "$q/p4i-art-proof.txt"

/usr/bin/python3 CandidateQA/verify-p4j-masks.py "$q" | tee "$q/p4j-art-proof.txt"

/usr/bin/python3 CandidateQA/verify-p4k-masks.py "$q" | tee "$q/p4k-art-proof.txt"
/usr/bin/python3 CandidateQA/verify-p4l-reflection.py "$q" | tee "$q/p4l-art-proof.txt"

/usr/bin/python3 CandidateQA/verify-p4q-photography.py "$q" | tee "$q/p4q-art-proof.txt"
/usr/bin/python3 CandidateQA/verify-p4r-finale.py "$q" | tee "$q/p4r-art-proof.txt"
/usr/bin/python3 CandidateQA/verify-p4s-exterior.py "$q" | tee "$q/p4s-art-proof.txt"
/usr/bin/python3 CandidateQA/verify-p4t-continuity.py "$q" | tee "$q/p4t-art-proof.txt"
/usr/bin/python3 CandidateQA/verify-p4u-pacing.py "$q" "${2:?Pass the P4T comparison directory as the second argument}" | tee "$q/p4u-art-proof.txt"
/usr/bin/python3 CandidateQA/verify-p4v-late.py "$q" "${1:?Pass the signed P4U all-flags baseline recording as argument one}" | tee "$q/p4v-art-proof.txt"
