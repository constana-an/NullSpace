#!/bin/zsh
# V12 build: Tools/Visual12/build.sh <tag> [dev]   -> Builds/Visual12/<tag>/NullSpace.app
set -u
cd "$(dirname $0)/../.."
tag="$1"; dev="${2:-}"
U=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
dest="Builds/Visual12/$tag"
[[ -e "$dest" ]] && { echo "exists: $dest"; exit 1; }
[[ -e Temp/UnityLockfile ]] && pgrep -f "^/Applications/Unity/Hub/Editor/.*Unity " >/dev/null && { echo "Unity running"; exit 1; }
mkdir Logs/.verify.lock 2>/dev/null || { echo "verify lock held"; exit 1; }
trap 'rmdir Logs/.verify.lock' EXIT
mkdir -p "$dest"
extra=(); [[ "$dev" == dev ]] && extra=(-developmentBuild)
perl -e 'alarm shift; exec @ARGV' 3000 "$U" -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.BuildScript.BuildMacOS $extra \
  -buildVersion "$tag" -buildOutput "$PWD/$dest/NullSpace.app" -logFile "$PWD/Logs/build-$tag.log" </dev/null
grep -F '[BuildScript] Succeeded' "Logs/build-$tag.log" || { echo BUILD FAILED; grep -E 'error CS|\[BuildScript\]|Exception' "Logs/build-$tag.log" | head -30; exit 1; }
codesign --verify --deep --strict "$dest/NullSpace.app" && echo SIGNED-OK
cat "$dest/version.txt"
