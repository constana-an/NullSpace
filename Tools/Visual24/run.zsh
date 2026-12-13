#!/bin/zsh
# Run once per output group. Retain each partial run in place on failure.
set -eu
T="${0:a:h}"
P="${1:A}"
O="${2:A}"
mode="$3"
cd "$T/../.."
[[ -x "$P" && "$O" != "$PWD" && ! -e "$O/$mode" ]]
mkdir -p "$O/$mode"
function take24 {
    setopt localtraps
    local reserved=0
    local path24=$1 json24=$2 state24=$3
    shift 3
    local -a extra
    local desired="interior=False ice=False"
    extra=()
    case "$state24" in
        ice) extra=(-v24Ice); desired="interior=False ice=True";;
        study) extra=(-v24Study); desired="interior=True ice=False";;
        base) ;;
        *) return 64;;
    esac
    local attempt rc head_before busy child bad
    local attempts=${V24_ATTEMPTS:-1}
    if [[ "${O:t}" == retry-* && -z "${V24_ATTEMPTS:-}" ]]; then attempts=3;fi
    [[ "$attempts" == [1-5] ]] || return 64
    local c8="../NullSpace-c8-m0/Temp/UnityLockfile"
    for (( attempt=1; attempt<=attempts; attempt++ ));do
        [[ ! -e "$path24" ]] || return 1
        while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile || ( "$mode" == timing && -e "$c8" ) ]]; do sleep 3;done
        date
        if [[ "$mode" == timing ]];then
            until mkdir Logs/.verify.lock 2>/dev/null;do sleep 5;done
            reserved=1
            trap 'rmdir Logs/.verify.lock' EXIT
        fi
        head_before="$(git rev-parse HEAD)"
        rc=0
        busy=0
        zsh Tools/Visual12/ns12_tour.sh "$P" "$path24" Level_C6_SnowInn shots -monitor 1 -aa smaa-high \
            -tourShots "$json24" "${extra[@]}" "$@" &
        child=$!
        while kill -0 "$child" 2>/dev/null;do
            if [[ -e Temp/UnityLockfile || ( $reserved == 0 && -e Logs/.verify.lock ) || -e "$c8" ]];then busy=1;fi
            sleep 1
        done
        wait "$child" || rc=$?
        if (( reserved ));then
            trap - EXIT
            rmdir Logs/.verify.lock
            reserved=0
        fi
        [[ -d "$path24" ]] || return 1
        if [[ "$mode" == timing && ( $busy != 0 || "$head_before" != "$(git rev-parse HEAD)" ) ]];then
            echo "timing overlapped another session"
            rc=1
        fi
        if [[ $rc == 0 ]] &&
           grep -Fq "[V24] $desired" "$path24/run.log" &&
           grep -Fq '[Tour] start 1920x1080 vSync=1' "$path24/run.log" &&
           grep -Fq ' fov=75 ' "$path24/run.log"; then
            if [[ "$state24" != ice ]] ||
               grep -Fq '[V24] frost=ArtPart_MechRail_IceF_HALL_1 slot=1 shader=NullSpace/V24Frost' "$path24/run.log"; then
                return 0
            fi
        fi
        if [[ $attempts == 1 ]];then return 1;fi
        bad="$O/rejected/$mode-${path24:h:t}-${path24:t}-try$attempt"
        [[ ! -e "$bad" ]] || return 1
        mkdir -p "$O/rejected"
        mv "$path24" "$bad"
        echo "attempt=$attempt rc=$rc busy=$busy saved=$bad"
        if (( attempt<attempts ));then sleep 4;fi
    done
    return 1
}
case "$mode" in
    ice)
        for key in pan-base pan-ice control-ice control-base; do
            g="$O/$mode/$key"
            mkdir "$g"
            if [[ "$key" == pan-* ]]; then
                python3 -B Tools/BuildTour/detail-motion.py glaze > "$g/glaze.json"
            else
                python3 -B Tools/Visual12/ice_control.py > "$g/glaze.json"
            fi
            take24 "$g/glaze" "$g/glaze.json" "${key#*-}" -recordClean -record "$g/glaze/movie" -recordFps 30 -recordQuality 98
        done
        ;;
    interior|guest|dawn|timing)
        json="$O/$mode/route.json"
        python3 -B "$T/routes.py" "$mode" > "$json"
        if [[ "$mode" == timing ]]; then
            for key in base1 study1 study2 base2 base3 study3; do
                take24 "$O/$mode/$key" "$json" "${key%?}"
            done
        else
            for key in base study; do
                take24 "$O/$mode/$key" "$json" "$key"
            done
        fi
        ;;
    *) echo 'Expected ice, interior or timing' >&2; exit 64;;
esac
date
