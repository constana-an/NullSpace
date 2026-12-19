#!/bin/bash
set -euo pipefail
helpers="$(cd "$(dirname "$0")" && pwd)"
cd "$helpers/.."
name="The Model City P3 Same Desk"; here="$PWD"
app="$here/Build/$name.app"; bin="$app/Contents/MacOS/$name"
mkdir -p qa
codesign --verify --deep --strict "$app"
test -x "$bin"
if [[ "${1:-}" == --clean-build ]]; then
 bash ./rebuild-mac.sh
fi
bash verify-mac.sh > qa/16-native-checks.txt
test "$(grep -c '^PASS:' qa/16-native-checks.txt)" -eq 16
route="$here/qa/candidate-route"
mkdir "$route"
"$bin" -batchmode -logFile "$route/player.log" -city-seam-check beyond "$route" \
 -city-p2-r09-movie -city-p2-canyon-movie -city-north-p2-movie -city-p2-movie -city-p3l-film -city-p3m-film \
 -city-p2-fold-movie -city-p3n-film -city-p3o-film -city-p3p-sound -city-p3q-film -city-p3r-film -city-p3s-film -city-p3t-film -city-p3u-film \
 > "$route/player.stdout"
grep '^PASS:' "$route/beyond.txt"
python3 "$helpers/sound-film.py" "$route"
python3 "$helpers/cut-candidate.py" "$route"
