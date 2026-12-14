#!/bin/zsh
# Run both arms from the same signed executable. Do not reuse an output path.
set -eu
set -C
[[ $# == 2 ]] || exit 64
T="${0:a:h}"
P="${1:A}"
O="${2:A}"
cd "$T/../../.."
[[ -x "$P" && ! -e "$O" ]] || exit 64
attempts=${V25_INN_ATTEMPTS:-3}
[[ "$attempts" == [1-5] ]] || exit 64
mkdir -p "${O:h}"
mkdir "$O"
mkdir "$O/rejected"
shasum -a 256 "$P" > "$O/player.sha256"
git rev-parse HEAD > "$O/head"
function capture_inn {
    setopt localtraps
    local mode25=$1 name25=$2 folder="$O/$1/$2" args25="$O/$1/route.json"
    local c8="../NullSpace-c8-m0/Temp/UnityLockfile"
    local -a switches
    local study=False attempt outcome overlap child rejected head_before
    switches=(-v24Study -v22Trace -v25TraceInn)
    if [[ "$name25" == study* ]];then
        switches+=(-v25Inn)
        study=True
    fi
    for (( attempt=1;attempt<=attempts;attempt++ ));do
        [[ ! -e "$folder" ]] || return 1
        while [[ -e Temp/UnityLockfile || -e "$c8" ]] || ! mkdir Logs/.verify.lock 2>/dev/null; do sleep 3;done
        trap 'rmdir Logs/.verify.lock' EXIT
        head_before="$(git rev-parse HEAD)"
        echo "$(date '+%T') $mode25 $name25 try=$attempt"
        outcome=0
        overlap=0
        zsh Tools/Visual12/ns12_tour.sh "$P" "$folder" Level_C6_SnowInn shots \
            -monitor 1 -aa smaa-high -tourShots "$args25" "${switches[@]}" &
        child=$!
        while kill -0 "$child" 2>/dev/null; do
            if [[ -e Temp/UnityLockfile || -e "$c8" ]]; then overlap=1;fi
            sleep 1
        done
        wait "$child" || outcome=$?
        [[ "$head_before" == "$(git rev-parse HEAD)" ]] || overlap=1
        rmdir Logs/.verify.lock
        trap - EXIT
        [[ -d "$folder" ]] || return 1
        if [[ $outcome == 0 && $overlap == 0 ]] &&
           grep -Fq 'rc=0 ' "$folder/meta.txt" &&
           grep -Fq '[V24] interior=True ice=False' "$folder/run.log" &&
           grep -Fq "[Inn25] study=$study" "$folder/run.log" &&
           grep -Fq '[Tour] start 1920x1080 vSync=1' "$folder/run.log" &&
           grep -Fq ' fov=75 ' "$folder/run.log" &&
           grep -Fq '[Tour] expect nofall ok' "$folder/run.log" &&
           [[ -s "$folder/inn25.csv" && -s "$folder/trace22.csv" && -s "$folder/events22.csv" ]] &&
           python3 -B "$T/analyze.py" check "$folder";then
            return 0
        fi
        rejected="$O/rejected/$mode25-$name25-try$attempt"
        [[ ! -e "$rejected" ]] || return 1
        mv "$folder" "$rejected"
        echo "rc=$outcome overlap=$overlap saved=$rejected"
        if (( attempt<attempts )); then sleep 4;fi
    done
    return 1
}
for group in timing shots;do
    mkdir "$O/$group"
    python3 -B "$T/routes.py" "$group" > "$O/$group/route.json"
    if [[ "$group" == timing ]];then
        for label in base1 study1 study2 base2 base3 study3; do capture_inn "$group" "$label";done
    else
        for label in base study;do capture_inn "$group" "$label";done
    fi
done
shasum -a 256 -c "$O/player.sha256"
