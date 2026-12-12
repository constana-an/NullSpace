#!/bin/zsh
# The same script is installed as P01.command through P04.command.
set -eu
umask 077
cd "${0:A:h}"
id="${0:t:r}"
case "$id" in P0[1234]) ;; *) print '请保留入口的原文件名。'; exit 1 ;; esac
app='./运行文件/NullSpace.app/Contents/MacOS/NULL SPACE'
[[ -x "$app" && -f ./运行文件/events.awk ]] || { print '请先完整解压试玩包。'; exit 1; }
print "NULL SPACE    $id"
print '两段可以分开玩。第一段结束后，退出游戏，回到这里开始第二段。'
print '随时可以停。游戏会在本机保存进度，系统音量和操作偏好沿用本机设置。'
print '可选的本机日志会记录游戏内输入和运行信息。交给主持人的文件只含编号、时间、位置、关卡和动作结果。'
print '不会录音、录屏或自动上传。'
read -r 'consent?输入 y 同意记录，输入 n 只玩不记，直接回车退出。 '
case "$consent" in y|Y) share=yes ;; n|N) share=no ;; *) exit 0 ;; esac
read -r 'whichPart?回车开始第一段，输入 2 直接开始第二段。 '
case "$whichPart" in ""|1) phase=A ;; 2) phase=B ;; *) exit 0 ;; esac
root="$HOME/Library/Application Support/NullSpace-R7"
mkdir -p "$root/$id"
while true; do
  session="$(mktemp -d "$root/$id/$phase-XXXXXXXX")"
  stamp="${session:t}"
  mkdir "$session/profile"
  if [[ "$phase" == A ]]; then
    level=Level_01_Entry
    print '第一段玩到第 4 关结束就可以退出。'
  else
    level=Level_C7_Opera
    print '第二段按自己的节奏玩。想停时就退出游戏。'
  fi
  gameArgs=(-operaCandidateProfile "$session/profile" -level "$level")
  if [[ "$share" == yes ]]; then
    gameArgs+=(-frametimes -logFile "$session/player.log")
    if [[ "$phase" == A ]]; then gameArgs+=(-openingTrace); fi
  else
    gameArgs+=(-logFile /dev/null)
  fi
  rc=0
  "$app" "${gameArgs[@]}" >/dev/null 2>&1 || rc=$?
  if [[ "$share" == yes ]]; then
    dest="$HOME/NullSpace-R7/回收/$id"
    mkdir -p "$dest"
    # Only publish the allowlisted file after validation. Never offer the raw Player.log for transfer.
    if [[ -s "$session/player.log" ]] && LC_ALL=C /usr/bin/awk -v who="$id" -v part="$phase" -v ticket="$stamp" -f ./运行文件/events.awk "$session/player.log" > "$session/events.tmp"; then
      /bin/mv -n "$session/events.tmp" "$dest/$id-$stamp.tsv"
      print "本段事件文件已保存在 ~/NullSpace-R7/回收/$id/$id-$stamp.tsv"
    else
      print "本段没有生成可交回的事件文件。请告诉主持人本段编号 $id-$stamp，保留现场记录。"
    fi
  fi
  if (( rc != 0 )); then print "本段没有正常退出（$rc）。请告诉主持人。"; fi
  [[ "$phase" == A ]] || break
  read -r 'more?回车开始第二段，输入 q 结束。 '
  [[ -z "$more" ]] || break
  phase=B
done
if [[ "$share" == yes ]]; then print '只需把本次的 .tsv 文件交给主持人。'; fi
print '谢谢试玩。'
