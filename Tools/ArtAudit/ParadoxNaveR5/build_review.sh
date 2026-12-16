#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")"/../../..
r="$PWD/Builds/SanctuaryCinematicR5"; er="$PWD/Builds/SanctuaryCinematicR5/notes"; source_dir="$PWD/Tools/ArtAudit/ParadoxNaveR5"
rt=Assets/_Project/Scripts/SanctuaryR5Preview.cs
ed=Assets/_Project/Scripts/Editor/SanctuaryR5PreviewBuild.cs
terr=Assets/_Project/Scripts/Rendering/SanctuaryTerraces.cs
lock=Logs/.verify.lock; unity=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
app="$r/build/SanctuaryR5FinalReview.app"
test -x "$unity" && test ! -e "$rt" && test ! -e "$ed" && test ! -e "$app"
git diff --quiet HEAD -- "$terr"
mkdir -p "$r/gen" "$er" "$r/build"
for asset in CleftA.bytes CleftB.bytes CanalWing.fbx OverturnedStair.fbx OverturnedDoor.fbx; do test -s "$r/gen/$asset"; done
mkdir -p Logs; mkdir "$lock";echo "$$ R5 $(date +%T)" > "$lock/owner"
cleanup() {
    for f in "$rt" "$ed"; do [[ ! -f "$f" ]] || mv "$f" "$er/used-$(basename "$f").txt"; [[ ! -f "$f.meta" ]] || mv "$f.meta" "$er/used-$(basename "$f").meta"; done
    if [[ -f "$er/preview-terrain-only.cs.txt" && -f "$er/original-terrain.cs.txt" ]] && cmp -s "$terr" "$er/preview-terrain-only.cs.txt"; then cp "$er/original-terrain.cs.txt" "$terr"; fi
    if grep -q "^$$ R5 " "$lock/owner"; then unlink "$lock/owner";rmdir "$lock"; fi
}
trap cleanup EXIT
cp "$terr" "$er/original-terrain.cs.txt"
python3 - "$terr" "$er/preview-terrain-only.cs.txt" <<'PY'
from pathlib import Path
import sys
p,q=map(Path,sys.argv[1:]);t=p.read_text()
v='            var data = Resources.Load<TextAsset>(DataPath);'
assert t.count(v)==1
q.write_text(t.replace(v,"""            #if DEVELOPMENT_BUILD
            var data = Resources.Load<TextAsset>(SanctuaryR5Preview.Terrain(DataPath));
            #else
"""+v+"""
            #endif"""))
p.write_text(q.read_text())
PY
cp "$source_dir/SanctuaryR5Preview.cs.txt" "$rt"; cp "$source_dir/SanctuaryR5PreviewBuild.cs.txt" "$ed"
perl -e 'alarm shift; exec @ARGV' 1500 "$unity" -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.SanctuaryR5PreviewBuild.Build -r5build "$app" -r5assets "$r/gen" \
  -logFile "$PWD/Logs/Cine-r5-recompose.log" </dev/null
grep -F '[R5 Build] SUCCESS' Logs/Cine-r5-recompose.log
codesign --verify --deep --strict "$app"
