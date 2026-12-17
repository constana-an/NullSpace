#!/bin/bash
# Same fixed cameras on two opera builds: P28 acceptance (control) and the repacked-lightmap candidate.
# usage: run_shots.sh <control.app> <candidate.app> <outdir>
set -euo pipefail
cd "$(dirname "$0")"/../../..
control="$1"; candidate="$2"; mkdir -p "$3"; end="$(cd "$3" && pwd)"
for route in c7_finishviews c7_opera_p11; do
  for side in control candidate; do
    app=$([[ $side == control ]] && echo "$control" || echo "$candidate")
    xb=$(/usr/libexec/PlistBuddy -c 'Print CFBundleExecutable' "$app/Contents/Info.plist")
    out="$end/$route/$side"; test ! -e "$out"; mkdir -p "$out/profile"
    caffeinate -dims perl -e 'alarm shift;exec @ARGV' 900 "$app/Contents/MacOS/$xb" \
      -operaCandidateProfile "$out/profile" -level Level_C7_Opera -tour shots -tourShots "$PWD/Tools/BuildTour/$route.json" \
      -tourOut "$out" -aa smaa-high -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 \
      -logFile "$out/run.log" >"$out/console.txt" 2>&1 </dev/null || echo "exit $? $out"
    if grep -Eq 'focus=False|focus=lost|^\[Tour\] FAIL|TIMEOUT|^Shader error|^ERROR:|^[A-Za-z.]+Exception:' "$out/run.log"; then
      echo "Check $out/run.log"
    fi
    grep -h "^\[Tour\] PASS\|^\[Tour\] FAIL" "$out/run.log" | tail -1 | sed "s|^|$route/$side |" || echo "$route/$side no PASS line"
  done
done
