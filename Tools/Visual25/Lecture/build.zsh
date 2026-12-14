#!/bin/zsh
set -eu
cd "${0:a:h}/../../.."
T=Tools/Visual25/Lecture
W="$PWD/Builds/Visual25/StudyProject"
D="$PWD/Builds/Visual25/${1:?fresh version}"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
[[ "$1" == v25.0-r<-> && ! -e "$D" && ! -e "$W/.git" && -f "$W/Assets/_Project/Data/Lecture/rake.bytes" ]]
[[ ! -e Temp/UnityLockfile && ! -e "$W/Temp/UnityLockfile" ]]
mkdir Logs/.verify.lock
trap 'rmdir Logs/.verify.lock' EXIT
mkdir "$D"
cp "$T/LectureReview.cs.txt" "$W/Assets/_Project/Scripts/Editor/LectureReview.cs"
date
caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 4800 "$U" -batchmode -quit -projectPath "$W" \
    -executeMethod NullSpace.EditorTools.LectureReview.Build -buildVersion "$1" \
    -buildOutput "$D/NullSpace.app" -logFile "$D/build.log" </dev/null
grep -F '[LT] success' "$D/build.log"
codesign --verify --deep --strict "$D/NullSpace.app"
cp -n "$T/play.command" "$D/阶梯教室.command"
date
