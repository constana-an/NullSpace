#!/bin/bash
# Build the opera+sanctuary review player from this worktree: build_review.sh <tag>
set -euo pipefail
cd "$(dirname "$0")"/../../..
tag="${1:?tag}"
out="$PWD/Builds/SanctuaryCineV2/$tag"; app="$out/Sanctuary.app"
unity=/Applications/Unity/Hub/Editor/6000.3.28f1/Unity.app/Contents/MacOS/Unity
lock=Logs/.verify.lock
test ! -e "$app"
mkdir -p Logs "$out"; mkdir "$lock"; echo "$$ CineV2 $(date +%T)" >"$lock/owner"
cleanup(){ if grep -q "^$$ CineV2 " "$lock/owner" 2>/dev/null; then rm -f "$lock/owner"; rmdir "$lock"; fi; }
trap cleanup EXIT
perl -e 'alarm shift;exec @ARGV' 3600 "$unity" -batchmode -quit -projectPath "$PWD" \
  -executeMethod NullSpace.EditorTools.OperaChapterReviewBuild.Build -operaBuild "$app" \
  -logFile "$out/build.log" </dev/null
grep -F 'OPERA_REVIEW_BUILD' "$out/build.log"
git rev-parse HEAD >"$out/commit.txt"; git status --short >>"$out/commit.txt"
echo "built $app"
