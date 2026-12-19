#!/bin/bash
set -euo pipefail
helpers="$(cd "$(dirname "$0")" && pwd)"
cd "$helpers/.."; name="The Model City P3 Same Desk"
app="$PWD/Build/$name.app"; player="$app/Contents/MacOS/$name"
mkdir -p qa
codesign --verify --deep --strict "$app"
bash verify-mac.sh > qa/16-native-checks.txt
test "$(grep -c '^PASS:' qa/16-native-checks.txt)" -eq 16
one="$PWD/qa/p3v-native"; mkdir "$one"
"$player" -batchmode -logFile "$one/player.log" -city-seam-check beyond "$one" -city-p2-r09-movie -city-p2-canyon-movie \
   -city-north-p2-movie -city-p2-movie -city-p3l-film -city-p3m-film -city-p2-fold-movie -city-p3n-film \
   -city-p3o-film -city-p3p-sound -city-p3q-film -city-p3r-film -city-p3s-film -city-p3t-film -city-p3v-film > "$one/player.stdout"
grep -h '^PASS:' "$one/beyond.txt" "$one/p3v-working-room-native.txt" "$one/p3v-same-light-native.txt"
python3 "$helpers/sound-film.py" "$one"
python3 "$helpers/cut-p3v.py" "$one"
