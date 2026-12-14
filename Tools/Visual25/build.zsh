#!/bin/zsh
set -eu
cd "${0:a:h}/../.."
W="$PWD/Builds/Visual25/StudyProject"
D="$PWD/Builds/Visual25/${1:?fresh version}"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
[[ "$1" == v25.0-r<-> && ! -e "$D" && ! -e "$W/Temp/UnityLockfile" && ! -e "$W/.git" ]]
while [[ -e Temp/UnityLockfile ]] || ! mkdir Logs/.verify.lock 2>/dev/null;do sleep 4;done
trap 'rmdir Logs/.verify.lock' EXIT
if [[ "${2:-}" != --prepared ]];then
 for dir in School Newton Inn .;do python3 -B "Tools/Visual25/$dir/prepare.py" "$W";done
fi
[[ -f "$W/Assets/_Project/Scripts/Rendering/ScaleProbe25.cs" ]]
mkdir "$D"
date
caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 2400 "$U" -batchmode -quit -projectPath "$W" -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS -buildVersion "$1" -buildOutput "$D/NullSpace.app" -logFile "$D/build.log" </dev/null
grep -F '[BuildScript] Succeeded' "$D/build.log"
codesign --verify --deep --strict "$D/NullSpace.app"
date
