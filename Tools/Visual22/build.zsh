#!/bin/zsh
set -eu
cd "${0:a:h}/../.."
W="$PWD/Builds/Visual22/StudyProject"
D="$PWD/Builds/Visual22/${1:?unused version}"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
[[ "$1" == v22.0-parallel<-> && ! -e "$D" && ! -e Temp/UnityLockfile && ! -e "$W/Temp/UnityLockfile" ]]
mkdir Logs/.verify.lock
trap 'rmdir Logs/.verify.lock' EXIT
if [[ ! -d "$W" ]];then
 mkdir -p "$W/Logs" "$W/TestResults"
 cp -cR Assets ProjectSettings Packages Library Documentation Tools "$W/"
 cp -p .gitignore .gitattributes CLAUDE.md "$W/"
 cp -p Logs/verify-last-* "$W/Logs/"
elif [[ "${2:-}" != --prepared ]];then
 echo "Existing study. Use a new, closed disposable copy.";exit 1
fi
if [[ "${2:-}" != --prepared ]];then
 for v in 22 21 23 24;do python3 -B "Tools/Visual$v/prepare.py" "$W";done
 if [[ "$1" != v22.0-parallel1 ]];then python3 -B Tools/Visual22/sight.py "$W";fi
fi
[[ -s "$W/Assets/_Project/Scripts/Rooms/V21Trace.cs" ]]
if [[ "$1" != v22.0-parallel1 ]];then
 grep -q SightBatch22 "$W/Assets/_Project/Scripts/Rooms/SocketGazeDiscovery.cs"
fi
mkdir "$D"
date
perl -e 'alarm shift; exec @ARGV' 3000 "$U" -batchmode -quit -projectPath "$W" -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS -buildVersion "$1" -buildOutput "$D/NullSpace.app" -logFile "$D/build.log" </dev/null
grep -F '[BuildScript] Succeeded' "$D/build.log"
codesign --verify --deep --strict "$D/NullSpace.app"
date
