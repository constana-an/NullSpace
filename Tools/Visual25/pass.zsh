#!/bin/zsh
set -C
P="${1:A}"
O="${2:A}"
[[ -x "$P" && -d "$O" ]] || exit 1
cd "${0:a:h}/../.."
function one_study {
    local k="$1" rc=0
    shift
    echo "$(date) $k begin"
    caffeinate -dimsu "$@" > "$O/$k.log" 2>&1 || rc=$?
    echo "$(date) $k rc=$rc"
}
for chapter in "${@:3}";do
    if [[ "$chapter" == Paper ]];then
        one_study Paper python3 -B Tools/Visual25/paper.py "$P" "$O/Paper"
    elif [[ "$chapter" == (Inn|School|Newton) ]];then
        one_study "$chapter" zsh "Tools/Visual25/$chapter/run.zsh" "$P" "$O/$chapter"
    else
        exit 64
    fi
done
date
