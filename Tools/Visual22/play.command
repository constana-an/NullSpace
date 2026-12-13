#!/bin/zsh
# Copy beside the corresponding signed .app using the file names below.
set -eu
cd "${0:a:h}"
exe="./NullSpace.app/Contents/MacOS/NULL SPACE"
[[ -x "$exe" ]] || { echo '找不到试玩包。';exit 1; }
case "${0:t}" in
    21-学校走廊.command) level=Level_C4_School;flag=-v21Study;;
    22-量两次.command) level=Level_C3_C1_MeasureTwice;flag=-v22Sight;;
    22-两张票.command) level=Level_C3_T3_TwoTickets;flag=-v22Sight;;
    22-光剪.command) level=Level_C3_F2_LightCut;flag=-v22Sight;;
    22-折纸.command) level=Level_C3_F3_Origami;flag=-v22Sight;;
    23-夜厅门牌.command) level=Level_C5_Monument;flag=-v23Plate;;
    24-雪宿门槛.command) level=Level_C6_SnowInn;flag=-v24Study;;
    *) echo '请保留原来的启动文件名。';exit 1;;
esac
mkdir -p profiles
profile="$(mktemp -d "$PWD/profiles/$(date +%Y%m%d-%H%M%S)-XXXXXX")"
echo "本次试玩的存档和日志保存在 $profile"
exec "$exe" -level "$level" -operaCandidateProfile "$profile" -logFile "$profile/player.log" -aa smaa-high "$flag" "$@"
