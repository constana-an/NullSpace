#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR7"; c="$r/notes"; tools="$PWD/Tools/ArtAudit/ParadoxFacadeR7"
runtime=Assets/_Project/Scripts/SanctuaryR7FacadePreview.cs
editor=Assets/_Project/Scripts/Editor/SanctuaryR7FacadeBuild.cs
clip=Assets/_Project/Scripts/Editor/SanctuaryR7FacadeClipping.cs
lock=Logs/.verify.lock
unity=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
app="$r/build/SanctuaryR7RevealReview.app"
test -x "$unity"; test ! -e "$runtime"; test ! -e "$editor"; test ! -e "$clip"; test ! -e "$app"
mkdir -p Logs "$c" "$r/build"; mkdir "$lock"; echo "$$ R7 $(date +%T)" >"$lock/owner"
cleanup() {
 for path in "$runtime" "$editor" "$clip";do
    [[ ! -f "$path" ]] || mv "$path" "$c/used-$(basename "$path").txt"
    [[ ! -f "$path.meta" ]] || mv "$path.meta" "$c/used-$(basename "$path").meta"
 done
 if grep -q "^$$ R7 " "$lock/owner";then unlink "$lock/owner";rmdir "$lock";fi
}
trap cleanup EXIT
for path in "$runtime" "$editor" "$clip";do cp "$tools/$(basename "$path").txt" "$path";done
perl -e 'alarm shift;exec @ARGV' 1500 "$unity" -batchmode -quit -projectPath "$PWD" \
 -executeMethod NullSpace.EditorTools.SanctuaryR7FacadeBuild.Build -r7build "$app" -r7assets "$r/gen" \
 -logFile "$PWD/Logs/Cine-r7-reveal.log" </dev/null
grep -F '[R7 Build] SUCCESS' Logs/Cine-r7-reveal.log
codesign --verify --deep --strict "$app"
