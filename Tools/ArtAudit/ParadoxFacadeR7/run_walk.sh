#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR7"
app="$r/build/SanctuaryR7RevealReview.app"
end="${1:-$r/checks-reproduced}"
mode="${2:-terrace}"
case "$mode" in terrace|bay|loggia) ;; *) exit 2;; esac
routes="$PWD/Tools/BuildTour/c7_sanctuary_cine_r7"
codesign --verify --deep --strict "$app"
xb=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$app/Contents/Info.plist")
for s in walk flank;do
  for v in base "$mode";do
    out="$end/$s-$v"; test ! -e "$out";mkdir -p "$out/profile"
    file="${routes}_walk.json"
    add=()
    if [[ "$s" == walk ]];then
      add=(-record "$out/video" -recordClean -recordFps 30 -recordQuality 87)
    else file="${routes}_flanks.json";fi
    caffeinate -dims perl -e 'alarm shift;exec @ARGV' 600 "$app/Contents/MacOS/$xb" \
      -operaCandidateProfile "$out/profile" -level Level_ParadoxSanctuary -tour shots -tourShots "$file" \
      -tourOut "$out" -aa smaa-high -frametimes -screen-fullscreen 0 -screen-width 1280 -screen-height 720 \
      -logFile "$out/run.log" -sanctuaryR7 "$v" ${add[@]+"${add[@]}"} >"$out/console.txt" 2>&1 </dev/null
    if grep -Eq 'focus=False|focus=lost|^\[Tour\] FAIL|TIMEOUT|^Shader error|^ERROR:|^[A-Za-z.]+Exception:' "$out/run.log";then
        echo "Check $out/run.log";exit 4
    fi
  done
done
python3 Tools/ArtAudit/ParadoxFacadeR7/verify_walk.py "$end" "$mode"
