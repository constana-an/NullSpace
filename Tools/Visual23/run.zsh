#!/bin/zsh
# Each sample has its own player process, save, metadata and either timing or pictures.
set -eu
T="${0:a:h}"
cd "$T/../.."
P="${1:A}"
O="${2:A}"
mode="${3:-all}"
[[ -x "$P" && "$O" != / ]]
# Leave earlier evidence intact. Pass retry to allocate a fresh directory, or
# pass a named retry-* directory as the second argument to resume that set.
if [[ "$mode" == retry ]];then
    if [[ "${O:t}" != retry-* ]];then
        mkdir -p "$O"
        O="$(mktemp -d "$O/retry-XXXXXXXX")"
    fi
    mode=all
fi
retry_batch=0
if [[ "$mode" == extra && -d "$O/retry-1" ]];then
    # Resume and validate the paired samples before collecting additional pairs.
    zsh "$T/run.zsh" "$P" "$O/retry-1" all
fi
if [[ "${O:t}" == retry-* || "$mode" == extra || "$mode" == plate ]];then
    retry_batch=1
    mkdir -p "$O/rejected"
    echo "V23 retry output $O"
fi
python3 -B "$T/routes.py" "$O"
function newton_run_one {
    setopt localtraps
    local reserved=0
    local kind=$1 label=$2 route=$3
    shift 3
    local d="$O/$kind/$label"
    [[ ! -e "$d" ]] || { echo "Existing V23 output $d"; return 1; }
    local lock=../NullSpace-c8-m0/Temp/UnityLockfile
    while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile || -e "$lock" ]];do sleep 4;done
    date
    if [[ "$kind" == time ]];then
        until mkdir Logs/.verify.lock 2>/dev/null;do sleep 5;done
        reserved=1
        trap 'rmdir Logs/.verify.lock' EXIT
    fi
    local key="$(git rev-parse HEAD)"
    local code=0 overlap=0
    caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$P" "$d" Level_C5_Monument shots \
      -monitor 1 -aa smaa-high -tourShots "$O/$route.json" "$@" &
    local child=$!
    while kill -0 "$child" 2>/dev/null; do
        if [[ ( $reserved == 0 && -e Logs/.verify.lock ) || -e Temp/UnityLockfile || -e "$lock" ]];then overlap=1;fi
        sleep 1
    done
    wait "$child" || code=$?
    if [[ "$(git rev-parse HEAD)" != "$key" ]];then overlap=1;fi
    echo "$overlap" > "$d/overlap"
    [[ $code == 0 ]] || return "$code"
    grep -qF '[Tour] start 1920x1080 vSync=1' "$d/run.log"
    grep -qF 'to=night via=Socket_H1_D' "$d/run.log"
    if [[ "$kind" != film ]];then grep -qF 'to=day via=Socket_H1_S' "$d/run.log";fi
    if [[ "$kind" == time ]];then
        [[ -s "$d/v23.csv" ]]
        grep -qF 'connect Socket_E3_R Socket_E4_R ok' "$d/run.log"
    fi
}
function newton_check {
    python3 -B - "$T" "$1" "$2" <<'PY'
from pathlib import Path
import re,sys
sys.path.insert(0,sys.argv[1])
from analyze import log,trace
from routes import routes
d=Path(sys.argv[2])
kind=sys.argv[3]
text=log(d)
assert (d/'profile').is_dir()
assert ('-v23Plate' in (d/'meta.txt').read_text())==d.name.startswith('plate')
assert ('-v23Study' in (d/'meta.txt').read_text())==d.name.startswith('study')
if kind=='time':
    assert (d/'overlap').read_text().strip()=='0', 'concurrent project activity'
    trace(d)
elif kind=='views':
    assert 'to=day via=Socket_H1_S' in text
    for step in routes()['views']:
        if step.startswith('shot '):
            assert (d/(step[5:]+'.png')).stat().st_size>0,step
elif kind=='film':
    n=int(re.search(r'\[Record\] (\d+) frame',text)[1])
    photos=sorted((d/'movie').glob('frame_*.jpg'))
    assert len(photos)==n and n>322
    assert all(f.name==f'frame_{i:06d}.jpg' and f.stat().st_size>0 for i,f in enumerate(photos))
PY
}
function newton_reject {
    local dest="$(mktemp -d "$O/rejected/$1-$2-XXXXXXXX")"
    [[ -d "$dest" && ! -L "$3" && -d "$3" ]] || return 1
    mv "$3" "$dest/$2" || return 1
    echo "V23 rejected $dest/$2"
}
function newton_take {
    if [[ "$retry_batch" == 0 ]];then
        newton_run_one "$@"
        return
    fi
    local kind=$1 label=$2
    local d="$O/$kind/$label"
    if [[ -e "$d" ]];then
        if newton_check "$d" "$kind";then
            echo "V23 keep $d"
            return 0
        fi
        newton_reject "$kind" "$label" "$d"
    fi
    local attempt
    for attempt in {1..5};do
        echo "V23 $kind/$label attempt $attempt"
        if newton_run_one "$@" && newton_check "$d" "$kind";then return 0;fi
        [[ ! -e "$d" ]] || newton_reject "$kind" "$label" "$d"
        if (( attempt < 5 ));then sleep 4;fi
    done
    echo "V23 exhausted attempts for $d. Resume this directory after restoring focus." >&2
    return 1
}
if [[ "$mode" == all || "$mode" == measure ]];then
    for label in base1 study1 study2 base2 base3 study3;do
        flags=(-v23Trace)
        if [[ "$label" == study* ]];then flags+=(-v23Study);fi
        newton_take time "$label" bench "${flags[@]}"
    done
fi
if [[ "$mode" == all || "$mode" == views ]];then
    newton_take views base views
    newton_take views plate views -v23Plate
fi
if [[ "$mode" == all || "$mode" == film ]];then
    for label in base plate;do
        flags=()
        if [[ "$label" == plate ]];then flags+=(-v23Plate);fi
        newton_take film "$label" film -record "$O/film/$label/movie" -recordFps 30 -recordQuality 95 "${flags[@]}"
    done
fi
if [[ "$mode" == extra ]];then
    newton_take views study views -v23Study
    newton_take time base4 bench -v23Trace
    newton_take time study4 bench -v23Trace -v23Study
fi
if [[ "$mode" == plate ]];then
    for label in base5 plate5 plate6 base6 base7 plate7;do
        flags=(-v23Trace)
        if [[ "$label" == plate* ]];then flags+=(-v23Plate);fi
        newton_take time "$label" bench "${flags[@]}"
    done
fi
date
