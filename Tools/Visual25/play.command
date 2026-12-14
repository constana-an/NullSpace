#!/bin/zsh
# Install alongside the signed r2 app under the names below.
set -eu
cd "${0:A:h}"
exe="./NullSpace.app/Contents/MacOS/NULL SPACE"
[[ -x "$exe" ]] || { echo '找不到同目录的 NullSpace.app。'; exit 1; }
flags=(-v25Probe -v25Default -aa smaa-high -monitor 1)
case "${0:t}" in
    01-折纸拉远.command) level=Level_C3_F3_Origami;flags+=(-v22Sight -v25Paper -v25Arc);;
    02-折纸原版.command) level=Level_C3_F3_Origami;flags+=(-v22Sight);;
    03-歌剧院原生.command) level=Level_C7_Opera;;
    04-歌剧院85.command) level=Level_C7_Opera;flags+=(-v25Scale);;
    05-两张票原生.command) level=Level_C3_T3_TwoTickets;flags+=(-v22Sight);;
    06-两张票85.command) level=Level_C3_T3_TwoTickets;flags+=(-v22Sight -v25Scale);;
    *) echo '请保留原来的启动文件名。';exit 1;;
esac
if [[ "${0:t}" == 0[12]-* ]];then
    flags+=(-screen-fullscreen 0 -screen-width 1920 -screen-height 1080)
else
    flags+=(-screen-fullscreen 1 -screen-width 2880 -screen-height 1864)
fi
mkdir -p profiles
profile="$(mktemp -d "$PWD/profiles/$(date +%Y%m%d-%H%M%S)-XXXXXX")"
echo "存档与日志 $profile"
exec "$exe" -level "$level" -operaCandidateProfile "$profile" -logFile "$profile/player.log" "${flags[@]}" "$@"
