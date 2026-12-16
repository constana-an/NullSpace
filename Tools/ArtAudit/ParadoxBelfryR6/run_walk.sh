#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR6"
a="$r/build/SanctuaryR6SummitReview.app"
dest="${1:-$r/checks-reproduced}"
route="$PWD/Tools/BuildTour/c7_sanctuary_cine_r6_walk.json"
codesign --verify --deep --strict "$a"
xb=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$a/Contents/Info.plist")
for k in base high;do
 p="$dest/walk-$k"; test ! -e "$p"; mkdir -p "$p/profile"
 caffeinate -dims perl -e 'alarm shift;exec @ARGV' 600 "$a/Contents/MacOS/$xb" \
  -operaCandidateProfile "$p/profile" -level Level_ParadoxSanctuary -tour shots \
  -tourShots "$route" -tourOut "$p" -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
  -aa smaa-high -frametimes -logFile "$p/run.log" -sanctuaryR6 "$k" \
  -record "$p/video" -recordClean -recordFps 30 -recordQuality 87 >"$p/console.txt" 2>&1 </dev/null
 if grep -Eq 'focus=False|focus=lost|^\[Tour\] FAIL|TIMEOUT|^Shader error|^ERROR:|^[A-Za-z.]+Exception:' "$p/run.log";then
   echo "Focus, route or runtime error in $p/run.log"; exit 4
 fi
done
/usr/bin/env python3 Tools/ArtAudit/ParadoxBelfryR6/verify_walk.py "$dest"
