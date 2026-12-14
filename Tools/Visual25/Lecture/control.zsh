#!/bin/zsh
# Matched chapter-only control. The main project and the study project remain untouched.
set -eu
cd "${0:a:h}/../../.."
T=Tools/Visual25/Lecture
W="$PWD/Builds/Visual25/StudyProject"
D="${1:A}"
X="$D/ControlProject"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
[[ ! -e "$D" && ! -e Temp/UnityLockfile && ! -e "$W/Temp/UnityLockfile" ]]
mkdir Logs/.verify.lock
trap 'rmdir Logs/.verify.lock' EXIT
mkdir -p "$X"
cp -cpR "$W"/{Assets,Packages,ProjectSettings,Documentation,Tools,Library} "$X/"
cp "$W/Library/Lecture-before.shader" "$X/Assets/_Project/Art/Shaders/SHD_School_Compiled.shader"
for item in Scripts/Rendering/SchoolAxisMarkings.cs Scripts/Editor/{LevelSceneGenerator,SchoolStudy,MenuBackdropScenes,BuildSceneGuard}.cs Data/Styles/ArtParts.json Tests/EditMode/ChapterDetailsTests.cs;do
    cp "Assets/_Project/$item" "$X/Assets/_Project/$item"
done
python3 -B - "$X/Assets/_Project/Scripts/Editor/LectureReview.cs" <<'PY'
from pathlib import Path
import sys
p=Path(sys.argv[1])
s=p.read_text()
assert s.count('m.name == "LT Fixed Rake" && m.enabled) != 1')==1
s=s.replace('m.name == "LT Fixed Rake" && m.enabled) != 1','m.name == "LT Fixed Rake" && m.enabled) != 0')
p.write_text(s.replace('Missing fixed lecture seating','Control must use the original seating'))
PY
caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 2400 "$U" -batchmode -quit -projectPath "$X" \
    -executeMethod NullSpace.EditorTools.LectureReview.Build -buildVersion v25.0-lt-control \
    -buildOutput "$D/NullSpace.app" -logFile "$D/build.log" </dev/null
grep -F '[LT] success' "$D/build.log"
codesign --verify --deep --strict "$D/NullSpace.app"
