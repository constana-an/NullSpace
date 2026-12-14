#!/bin/zsh
set -eu
set -C
cd "${0:a:h}/../.."
W="$PWD/Builds/Visual25/StudyProject"
O="${1:A}"
[[ ! -e "$W" && ! -e Temp/UnityLockfile && ! -e "$O/before" ]]
mkdir Logs/.verify.lock
trap 'rmdir Logs/.verify.lock' EXIT
mkdir -p "$W/Logs" "$W/TestResults" "$O/before"
git rev-parse HEAD > "$O/before/head"
git status --short -uall > "$O/before/status"
cp -p "$(git rev-parse --git-path index)" "$O/before/index"
cp -cpR Assets ProjectSettings Packages Library Documentation Tools "$W/"
cp -p .gitignore .gitattributes CLAUDE.md "$W/"
cp -p Logs/verify-last-* "$W/Logs/"
[[ "$(git rev-parse HEAD)" == "$(cat "$O/before/head")" ]]
for v in 22 21 23 24;do python3 -B "Tools/Visual$v/prepare.py" "$W";done
python3 -B Tools/Visual22/sight.py "$W"
