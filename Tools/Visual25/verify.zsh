#!/bin/zsh
# Run in a clone with its own generated scenes, test outputs and Git index.
set -eu
cd "${0:a:h}/../.."
O="${1:A}"
W="$PWD/Builds/Visual25/StudyProject"
D="$O/verify"
[[ -d "$W/Library" && ! -e "$D" && ! -e "$W/.git" && ! -e "$W/Temp/UnityLockfile" ]]
[[ ! -e "$W-shard2" && ! -e "$W-shard3" ]]
while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile ]];do sleep 4;done
mkdir Logs/.verify.lock
R="$PWD"
trap 'rmdir "$R/Logs/.verify.lock"' EXIT
mkdir "$D"
git rev-parse HEAD > "$D/head"
if [[ -f "$O/before/index" ]];then
    cp -p "$O/before/index" "$D/study-index"
else
    cp -p "$(git rev-parse --git-path index)" "$D/study-index"
fi
export GIT_DIR="$R/.git" GIT_WORK_TREE="$W" GIT_INDEX_FILE="$D/study-index" GIT_OPTIONAL_LOCKS=0
if [[ "$(df -g "$W"|awk 'END{print $4}')" -ge 15 ]];then
    for n in 2 3;do
        mkdir "$W-shard$n"
        cp -cpR "$W/Tools" "$W/Assets" "$W-shard$n/"
    done
fi
cd "$W"
git status --porcelain -uall > "$D/inputs"
rc=0
EXHAUSTIVE='C1M|Level0|Tutorial|RoomRotation|Gravity|C3|Cut|Fold|Paper|C4|School|C5|Monument|Anamorph|Night|C6|SnowInn|IceBlock|Shoji' Tools/verify.sh auto > "$D/auto.log" 2>&1 || rc=$?
echo "$rc" > "$D/auto.rc"
cp -pR TestResults Logs "$D/"
for n in 2 3;do
    if [[ -d "$W-shard$n" ]];then
        mkdir "$D/shard$n"
        for sub in Logs TestResults Screenshots;do
            if [[ -d "$W-shard$n/$sub" ]];then cp -pR "$W-shard$n/$sub" "$D/shard$n/";fi
        done
    fi
done
if [[ -d Screenshots ]];then cp -pR Screenshots "$D/";fi
tail -10 "$D/auto.log" |cut -c1-220
exit "$rc"
