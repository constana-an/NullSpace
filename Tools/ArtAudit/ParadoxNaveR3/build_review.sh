#!/bin/bash
# Dev-only review. The two readable render mesh copies live in a scratch scene, not in production.
set -euo pipefail
cd "$(dirname "$0")"/../../..
home="$PWD/Tools/ArtAudit/ParadoxNaveR3"
r="$PWD/Builds/SanctuaryCinematicR3"
out="$r/build/SanctuaryNaveRimR3.app"
unity=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
b="Assets/_Project/Scripts/Editor/SanctuaryR3NaveStudyBuild.cs"
s="Assets/_Project/Scripts/SanctuaryR3NaveStudy.cs"
lock=Logs/.verify.lock
result="$PWD/Logs/Cine-r3-review.log"
test -x "$unity" && test ! -e "$s" && test ! -e "$b" && test ! -e "$s.meta" && test ! -e "$b.meta"
test ! -e "$out"
mkdir -p Logs "$r/build" "$r/notes"
mkdir "$lock"
echo "$$ r3 nave review $(date +%T)" > "$lock/owner"
cleanup(){
    for src in "$s" "$b"; do
        [[ ! -f "$src" ]] || mv "$src" "$r/notes/review-$(basename "$src").txt"
        [[ ! -f "$src.meta" ]] || mv "$src.meta" "$r/notes/review-$(basename "$src").meta"
    done
    if grep -q "^$$ r3 nave review " "$lock/owner"; then unlink "$lock/owner"; rmdir "$lock"; fi
}
trap cleanup EXIT
cp "$home/SanctuaryR3NaveStudy.cs.txt" "$s"
cp "$home/SanctuaryR3NaveStudyBuild.cs.txt" "$b"
perl -e 'alarm shift; exec @ARGV' 1500 "$unity" -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.SanctuaryR3NaveStudyBuild.Build -r3build "$out" -logFile "$result" </dev/null
grep -F '[R3 Nave Build] SUCCESS' "$result"
codesign --verify --deep --strict "$out"
