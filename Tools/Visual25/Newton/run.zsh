#!/bin/zsh
# One signed player. Reserve the machine for one child at a time. Re-run the
# same command after interruption to keep valid runs and quarantine failures.
set -eu
[[ $# == 2 && "$1" = /* && "$2" = /* && -x "$1" ]]
P="${1:A}"
O="${2:A}"
T="${0:a:h}"
cd "$T/../../.."
[[ "$O" != / ]]
mkdir -p "$O/rejected"
python3 -B "$T/report.py" setup "$O" "$P"
function capture_newton {
    setopt localtraps
    local kind=$1 label=$2
    shift 2
    local target="$O/$kind/$label" owner=0
    local lock=../NullSpace-c8-m0/Temp/UnityLockfile
    if [[ "${V25_LOCK_HELD:-0}" != 1 ]]; then
        until mkdir Logs/.verify.lock 2>/dev/null;do sleep 4;done
        owner=1
        trap 'rmdir Logs/.verify.lock' EXIT
    fi
    while [[ -e Temp/UnityLockfile || -e "$lock" ]];do sleep 4;done
    local before="$(git rev-parse HEAD)" overlap=0 code=0
    caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$P" "$target" Level_C5_Monument shots \
      -monitor 1 -aa smaa-high -tourShots "$O/$kind.json" "$@" &
    local child=$!
    while kill -0 "$child" 2>/dev/null; do
        if [[ -e Temp/UnityLockfile || -e "$lock" || ( $owner == 1 && ! -d Logs/.verify.lock ) ]];then overlap=1;fi
        sleep 1
    done
    wait "$child" || code=$?
    if [[ "$(git rev-parse HEAD)" != "$before" ]];then overlap=1;fi
    [[ -d "$target" ]] || return 1
    echo "$overlap" > "$target/overlap"
    [[ "$code" == 0 && "$overlap" == 0 ]]
}
function quarantine_newton {
    local rejected="$(mktemp -d "$O/rejected/$1-$2-XXXXXXXX")"
    [[ -d "$rejected" && -d "$O/$1/$2" && ! -L "$O/$1/$2" ]] || return 1
    mv "$O/$1/$2" "$rejected/$2" || return 1
    echo "V25Newton rejected $rejected/$2"
}
function take_newton {
    local kind=$1 label=$2 attempt
    local target="$O/$kind/$label"
    if [[ -e "$target" ]];then
        if python3 -B "$T/report.py" check "$target";then
            echo "V25Newton keep $target"
            return 0
        fi
        quarantine_newton "$kind" "$label"
    fi
    for attempt in {1..3};do
        date
        echo "V25Newton $kind/$label attempt $attempt"
        if capture_newton "$@" && python3 -B "$T/report.py" check "$target";then return 0;fi
        [[ ! -e "$target" ]] || quarantine_newton "$kind" "$label"
        if (( attempt < 3 ));then sleep 4;fi
    done
    echo "V25Newton interrupted. Resume this directory after restoring focus." >&2
    return 1
}
for label in base1 newton1 newton2 base2 base3 newton3;do
    flags=(-v23Trace)
    if [[ "$label" == newton* ]];then flags+=(-v25Newton);fi
    take_newton time "$label" "${flags[@]}"
done
take_newton views base
take_newton views newton -v25Newton -v25NewtonAudit
date
