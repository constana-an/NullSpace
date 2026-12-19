#!/bin/bash
set -euo pipefail
helpers="$(cd "$(dirname "$0")" && pwd)"
cd "$helpers/.."; n="The Model City P3 Same Desk"
codesign --verify --deep --strict "Build/$n.app"
mkdir -p qa
bash verify-mac.sh > qa/p3w-16-native.txt
test "$(grep -c '^PASS:' qa/p3w-16-native.txt)" = 16
q="$PWD/qa/p3w-native"; mkdir "$q"
"$PWD/Build/$n.app/Contents/MacOS/$n" -batchmode -logFile "$q/player.log" -city-seam-check beyond "$q" \
 -city-p3l-film -city-p3o-film -city-p3s-film -city-p3p-sound -city-p3t-film -city-p3v-film -city-p3n-film -city-p3q-film -city-p3w-film > "$q/stdout.txt"
grep '^PASS:' "$q"/{beyond,p3w-native,p3v-same-light-native,p3v-working-room-native}.txt
python3 "$helpers/sound-film.py" "$q" --p3w-focus
python3 "$helpers/cut-p3w.py" "$q"
