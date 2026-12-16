#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR6"; cfg="$r/notes"; scripts="$PWD/Tools/ArtAudit/ParadoxBelfryR6"
rt=Assets/_Project/Scripts/SanctuaryR6BelfryPreview.cs
ed=Assets/_Project/Scripts/Editor/SanctuaryR6BelfryBuild.cs
lock=Logs/.verify.lock
unity=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
app="$r/build/SanctuaryR6SummitReview.app"
test -e "$r/gen/BellVoice.fbx"; test -x "$unity"; test ! -e "$rt"; test ! -e "$ed"; test ! -e "$app"
mkdir -p Logs "$cfg" "$r/build"; mkdir "$lock"; echo "$$ R6 $(date +%T)" > "$lock/owner"
cleanup() {
 for f in "$rt" "$ed";do
   [[ ! -f "$f" ]] || mv "$f" "$cfg/used-$(basename "$f").txt"
   [[ ! -f "$f.meta" ]] || mv "$f.meta" "$cfg/used-$(basename "$f").meta"
 done
 if grep -q "^$$ R6 " "$lock/owner"; then unlink "$lock/owner";rmdir "$lock"; fi
}
trap cleanup EXIT
cp "$scripts/SanctuaryR6BelfryPreview.cs.txt" "$rt";cp "$scripts/SanctuaryR6BelfryBuild.cs.txt" "$ed"
perl -e 'alarm shift; exec @ARGV' 1500 "$unity" -batchmode -quit -projectPath "$PWD" \
 -executeMethod NullSpace.EditorTools.SanctuaryR6BelfryBuild.Build \
 -r6build "$app" -r6assets "$r/gen" -logFile "$PWD/Logs/Cine-r6-summit.log" </dev/null
grep -F '[R6 Build] SUCCESS' Logs/Cine-r6-summit.log
codesign --verify --deep --strict "$app"
