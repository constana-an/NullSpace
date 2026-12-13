#!/bin/zsh
# Install next to the signed study app, never inside it.
set -eu
cd "${0:a:h}"
exe="./NullSpace.app/Contents/MacOS/NULL SPACE"
[[ -x "$exe" && -s terraces.bin ]] || { echo '缺少神殿外景或程序文件'; exit 1; }
level=Level_ParadoxSanctuary
if [[ "${0:t}" == 02-* ]]; then level=Level_C7_Opera; fi
mkdir -p profiles
profile="$(mktemp -d "$PWD/profiles/$(date +%Y%m%d-%H%M%S)-XXXXXX")"
echo "神殿外景第二轮。独立存档和日志位于 $profile"
exec "$exe" -level "$level" -operaCandidateProfile "$profile" -logFile "$profile/player.log" \
    -aa smaa-high -v20Landscape "$PWD/terraces.bin" "$@"
