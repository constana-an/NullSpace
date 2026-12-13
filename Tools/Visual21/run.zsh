#!/bin/zsh
# Run after all other player/editor work has stopped. No evidence folder is reused.
set -eu
T="${0:a:h}"
cd "$T/../.."
P="${1:A}"
O="${2:A}"
[[ -x "$P" && ! -e "$O/routes" ]]
python3 -B "$T/routes.py" "$O/routes"
mkdir "$O/time" "$O/shots" "$O/film" "$O/solve" "$O/invalid"
flags=(-monitor 1 -aa smaa-high)
function guard21 {
    local space
    space="$(df -k "$O" | awk 'NR==2{print $4}')"
    (( space > 3145728 )) || { echo "V21 stopped, less than 3 GiB free";exit 3; }
    while [[ -e Temp/UnityLockfile || -e Logs/.verify.lock || -e ../NullSpace-c8-m0/Temp/UnityLockfile ]]; do sleep 3; done
}
function run21 {
    local dir="$O/$1" lv="$2" route="$3" rc=0
    shift 3
    guard21
    [[ ! -e "$dir" ]]
    date
    echo "V21 $dir"
    zsh Tools/Visual12/ns12_tour.sh "$P" "$dir" "$lv" shots "${flags[@]}" -tourShots "$O/routes/$route.json" "$@" || rc=$?
    if [[ "$rc" != 0 ]] || ! grep -q '^rc=0 ' "$dir/meta.txt";then
        echo "V21 invalid $dir"
        print -r -- "$dir" >> "$O/invalid/dirs.txt"
    fi
}
function solve21 {
    local dir="$O/solve/$1" lv="$2" rc=0
    guard21
    [[ ! -e "$dir" ]]
    mkdir -p "$dir/profile"
    local -a args
    args=(-operaCandidateProfile "$dir/profile" -level "$lv" -autoplay -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 "${flags[@]}" -record "$dir/raw" -recordFps 30 -recordQuality 95 -logFile "$dir/run.log")
    printf '%s\n' "$P" "${args[@]}" > "$dir/cmd.txt"
    date
    caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 360 "$P" "${args[@]}" >"$dir/console.txt" 2>&1 </dev/null || rc=$?
    echo "rc=$rc" > "$dir/meta.txt"
    if [[ "$rc" != 0 ]] || ! grep -Fq '[Autoplay] PASS all' "$dir/run.log" || grep -Eq 'focus=False|focus=lost|reason=paused|^Shader error|Exception:|\[Autoplay\] FAIL' "$dir/run.log";then
        echo "V21 invalid $dir"
        print -r -- "$dir" >> "$O/invalid/dirs.txt"
    fi
}

# Pair by fresh startup. Tutorial rotation is an independent reference; the material patch is school-only.
for key in base1 study1 rot1 study2 base2 rot2 base3 study3 rot3;do
    case "$key" in
        base*) run21 "time/$key" Level_C4_School school -v21Trace -v22Trace ;;
        study*) run21 "time/$key" Level_C4_School school -v21Trace -v22Trace -v21Study ;;
        rot*) run21 "time/$key" Level_02_Rotation rotation -v21Trace -v22Trace ;;
    esac
done
for key in base study;do
    opts=()
    if [[ "$key" == study ]];then opts=(-v21Study);fi
    run21 "shots/$key" Level_C4_School plates "${opts[@]}"
    run21 "film/$key" Level_C4_School gallery "${opts[@]}" -record "$O/film/$key/movie" -recordFps 30 -recordQuality 95
done
run21 film/hall Level_C1M_02_ShedHall hall -record "$O/film/hall/movie" -recordFps 30 -recordQuality 95
run21 shots/wayback Level_C1M_07_WayBack wayback
solve21 wayback Level_C1M_07_WayBack
solve21 gravity Level_04_Gravity
date
if [[ -s "$O/invalid/dirs.txt" ]];then cat "$O/invalid/dirs.txt";fi
