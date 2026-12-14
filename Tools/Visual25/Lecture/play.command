#!/bin/zsh
set -eu
cd "${0:a:h}"
exe="$PWD/NullSpace.app/Contents/MacOS/NULL SPACE"
[[ -x "$exe" ]]
mkdir -p profiles
profile="$(mktemp -d "$PWD/profiles/lecture-XXXXXX")"
echo "本次存档与日志 $profile"
echo "从二楼进入阶梯教室，在房间中心按 Q、V、A、R，转完再按 Q、R。"
exec "$exe" -level Level_C4_School -lectureVisit -operaCandidateProfile "$profile" -logFile "$profile/player.log" \
  -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -monitor 1 -aa smaa-high -v21Study "$@"
