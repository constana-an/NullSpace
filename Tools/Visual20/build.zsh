#!/bin/zsh
set -eu
T="${0:a:h}"
cd "$T/../.."
R="$PWD"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
work="$R/Builds/Visual20/StudyProject"
tag="${1:?new version required}"
dest="$R/Builds/Visual20/$tag"
[[ "$tag" == v20.0-study<-> && ! -e "$dest" && ! -e Temp/UnityLockfile && ! -e "$work/Temp/UnityLockfile" ]]
mkdir Logs/.verify.lock
trap 'rmdir "$R/Logs/.verify.lock"' EXIT
if [[ -e "$work" ]];then
 echo 'StudyProject already exists. Archive the previous study before building from a fresh copy.' >&2
 exit 1
else
 mkdir -p "$work"
 cp -cR Assets Packages ProjectSettings Library Tools Documentation "$work/"
fi
python3 -B "$T/prepare.py" "$work"
mkdir "$dest"
cd "$work"
perl -e 'alarm shift; exec @ARGV' 3000 "$U" -batchmode -quit -projectPath "$work" -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS -buildVersion "$tag" -buildOutput "$dest/NullSpace.app" -logFile "$dest/build.log" </dev/null
grep -F '[BuildScript] Succeeded' "$dest/build.log"
codesign --verify --deep --strict "$dest/NullSpace.app" && echo SIGNED-OK
