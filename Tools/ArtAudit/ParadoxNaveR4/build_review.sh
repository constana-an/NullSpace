#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
root="$PWD/Tools/ArtAudit/ParadoxNaveR4"
r="$PWD/Builds/SanctuaryCinematicR4"
unity=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
b="Assets/_Project/Scripts/Editor/SanctuaryR4NaveStudyBuild.cs";s="Assets/_Project/Scripts/SanctuaryR4NaveStudy.cs"
lock=Logs/.verify.lock
test -x "$unity" && test ! -e "$s" && test ! -e "$b"
out="$r/build/SanctuaryR4BondStudy.app"
test ! -e "$out"
mkdir -p Logs "$r/build" "$r/notes" "$r/checks"
blender=/Applications/Blender.app/Contents/MacOS/Blender
gen="$(mktemp -d "$r/review-mesh.XXXXXX")"
"$blender" -b -t 2 --python-exit-code 1 --python "$root/nave_sections.py" -- "$gen" > "$r/checks/redo-meshes.out" 2>&1
"$blender" -b -t 2 --python-exit-code 1 --python "$root/check_nave_sections.py" -- "$gen" > "$r/checks/redo-mesh-qa.out" 2>&1
grep -F '[R4] imports and existing aperture masks passed' "$r/checks/redo-mesh-qa.out"
mkdir "$lock"; echo "$$ R4 $(date +%T)" > "$lock/owner"
cleanup(){
    for g in "$s" "$b";do [[ ! -f "$g" ]] || unlink "$g"; [[ ! -f "$g.meta" ]] || mv "$g.meta" "$r/notes/$(basename "$g").generated.meta"; done
    if grep -q "^$$ R4 " "$lock/owner"; then unlink "$lock/owner"; rmdir "$lock"; fi
}
trap cleanup EXIT
cp "$root/SanctuaryR4NaveStudy.cs.txt" "$s"; cp "$root/SanctuaryR4NaveStudyBuild.cs.txt" "$b"
out="$r/build/SanctuaryR4BondStudy.app"
perl -e 'alarm shift; exec @ARGV' 1500 "$unity" -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.SanctuaryR4NaveStudyBuild.Build -r4build "$out" \
  -r4assets "$gen" -logFile "$PWD/Logs/Cine-r4-bond.log" </dev/null
grep -F '[R4 Nave Build] SUCCESS' Logs/Cine-r4-bond.log
codesign --verify --deep --strict "$out"
cp "$root/Open_Review.command" "$r/Open Sanctuary R4 Study.command"
