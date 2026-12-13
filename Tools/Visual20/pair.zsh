#!/bin/zsh
# Each process uses its own candidate profile. Keep inconclusive samples for diagnosis.
set -eu
T="${0:a:h}"
cd "$T/../.."
exe="${1:A}"
O="${2:A}"
action="$3"
base=sunset
current=terraces
if [[ "${4:-}" == ridge ]];then
    [[ "$action" != early ]]
    base=terraces
    current=ridge
fi
[[ -x "$exe" && -s "$O/$base.bin" && -s "$O/$current.bin" ]]
lock=../NullSpace-c8-m0/Temp/UnityLockfile
mkdir -p "$O/rejected"

function sanctuary_take {
    local group=$1 key=$2 version=$3
    shift 3
    local dir="$O/$group/$key" attempt child busy rc
    [[ ! -e "$dir" ]] || { echo "Output already exists: $dir"; return 1; }
    for attempt in {1..8}; do
        while [[ -e Temp/UnityLockfile || -e Logs/.verify.lock || -e "$lock" ]]; do sleep 4; done
        date
        caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$exe" "$dir" "$@" \
            -aa smaa-high -monitor 1 -v20Landscape "$O/$version.bin" &
        child=$!
        busy=0
        while kill -0 "$child" 2>/dev/null; do
            if [[ -e "$lock" || -e Logs/.verify.lock || -e Temp/UnityLockfile ]]; then busy=1; fi
            sleep 1
        done
        rc=0
        wait "$child" || rc=$?
        if [[ $rc != 0 || ($busy != 0 && ("$action" == measure || "$action" == early)) ]]; then
            echo "invalid $group/$key attempt=$attempt busy=$busy rc=$rc"
            mv "$dir" "$O/rejected/$group-$key-$(date +%s)"
            [[ $busy == 1 ]] || return 1
            continue
        fi
        grep -q '^rc=0 ' "$dir/meta.txt"
        grep '^\[V20\]' "$dir/run.log"
        if [[ "$version" != sunset ]]; then grep '^\[Terrace\]' "$dir/run.log"; fi
        return 0
    done
    return 1
}

case "$action" in
  measure)
    [[ ! -e "$O/time" && ! -e "$O/door" && ! -e "$O/timing.csv" && ! -e "$O/door.csv" ]]
    for group in time door; do
        seqkeys=("${base}1" "${current}1" "${current}2" "${base}2" "${base}3" "${current}3")
        inputs=()
        for key in "${seqkeys[@]}"; do
            version="${key%?}"
            if [[ "$group" == time ]]; then
                sanctuary_take time "$key" "$version" Level_ParadoxSanctuary shots -tourShots "$O/walk.json"
                inputs+=("$O/time/$key")
                python3 -B "$T/timing.py" "$O/time/$key/test.csv" "$O/time/$key"
            else
                sanctuary_take door "$key" "$version" Level_C7_Opera opera -tourInput straight
            fi
            sleep 2
        done
        if [[ "$group" == time ]]; then
            python3 -B "$T/timing.py" "$O/timing.csv" "${inputs[@]}" > "$O/summary.txt"
            cat "$O/summary.txt"
        else
            python3 -B "$T/door.py" "$O"
        fi
    done
    ;;
  early)
    [[ ! -e "$O/early" && ! -e "$O/early.csv" ]]
    for key in sunset1 terraces1 terracesEarly1 terracesEarly2 sunset2 terraces2 terraces3 terracesEarly3 sunset3; do
        opts=()
        version=terraces
        if [[ "$key" == sunset* ]]; then version=sunset; fi
        if [[ "$key" == terracesEarly* ]]; then opts=(-v20Early); fi
        sanctuary_take early "$key" "$version" Level_C7_Opera opera -tourInput straight "${opts[@]}"
        grep -E '^\[TerraceArrival\]|^\[Tour\] frames phase=crossing' "$O/early/$key/run.log"
        sleep 2
    done
    python3 -B "$T/early.py" "$O"
    ;;
  capture)
    for key in fixedFilm fixedFilmOff; do
        version=$current
        if [[ "$key" == fixedFilmOff ]]; then version=$base; fi
        sanctuary_take movies "$key" "$version" Level_ParadoxSanctuary shots -tourShots "$O/fixed.json" \
            -record "$O/movies/$key/raw" -recordFps 30 -recordClean
    done
    python3 -B "$T/clips.py" "$O/movies/fixedFilm" "$O/movies/fixedFilmOff"
    ;;
  passage)
    for version in "$base" "$current"; do
        sanctuary_take crossing "$version" "$version" Level_C7_Opera opera -tourInput angle -tourPhotos
        sanctuary_take reduced "$version" "$version" Level_C7_Opera opera -tourInput straight -tourReduced -tourPhotos
    done
    ;;
  *) echo "usage: zsh pair.zsh executable evidence-directory measure|early|capture|passage [ridge]"; exit 64 ;;
esac
