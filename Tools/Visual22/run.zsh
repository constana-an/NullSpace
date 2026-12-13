#!/bin/zsh
# Independent -operaCandidateProfile per process. One timing job at a time.
set -eu
cd "${0:a:h}/../.."
P="${1:A}"; O="${2:A}"; mode="$3"
H="$PWD/Builds/Visual19/Evidence/baseline-f1121728"
F="$PWD/Builds/Visual15/Evidence/paper-75775e1c"
# A queued study may promote a newer, signed V22 build for the four matching sample sets.
if [[ -f "$O/second-build" && "$mode" == (levels|film|cuts|main) ]];then
    [[ "$(cat "$O/second-build")" == v22.0-parallel2 ]]
    P="$PWD/Builds/Visual22/v22.0-parallel2/NullSpace.app/Contents/MacOS/NULL SPACE"
    codesign --verify --deep --strict "$P:h:h:h"
fi
echo "player $P"
[[ -x "$P" && -d "$O" ]]
mkdir -p "$O/routes" "$O/rejected"
python3 -B Tools/Visual22/routes.py "$O" "$H" "$F"
function paper_take {
    local group="$1" label="$2" id="$3" route="$4"
    shift 4
    local level="$(awk -F, -v n="$id" 'NR==n+1{print $3}' Documentation/Handoff/Visual12/Coverage_V19-V26.csv)"
    local dest="$O/$group/$label"
    [[ "$level" == Level_C3_* && ! -e "$dest" && -s "$O/routes/$route.json" ]]
    local other=../NullSpace-c8-m0/Temp/UnityLockfile child attempt overlap code before
    local -a args
    args=(-monitor 1 -aa smaa-high -tourShots "$O/routes/$route.json" -v22Trace)
    if [[ "$label" == study* || "$group" == levels ]];then
        if [[ "$P" == */v22.0-parallel1/* ]];then args+=(-v22Study);else args+=(-v22Sight);fi
    fi
    if [[ "$route" == film ]];then args+=(-record "$dest/movie" -recordFps 30 -recordQuality 95);fi
    for attempt in {1..4};do
        while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile || ( "$group" == time && -e "$other" ) ]];do sleep 4;done
        echo "$(date) $group/$label"
        overlap=0;code=0;before="$(git rev-parse HEAD)"
        if [[ "$group" == narrow ]];then
            mkdir -p "$dest/profile"
            caffeinate -dimsu perl -e 'alarm shift; exec @ARGV' 120 "$P" -operaCandidateProfile "$dest/profile" -level "$level" \
                -tour shots -tourOut "$dest" -screen-fullscreen 0 -screen-width 1280 -screen-height 960 -frametimes \
                -logFile "$dest/run.log" "${args[@]}" "$@" > "$dest/console.txt" 2>&1 </dev/null &
        else
            caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$P" "$dest" "$level" shots "${args[@]}" "$@" &
        fi
        child=$!
        while kill -0 "$child" 2>/dev/null;do
            if [[ -e "$other" || -e Logs/.verify.lock || -e Temp/UnityLockfile ]];then overlap=1;fi
            sleep 1
        done
        wait "$child" || code=$?
        if [[ "$group" == narrow ]];then
            echo "rc=$code args=$*" > "$dest/meta.txt"
            grep -qF '[Tour] start 1280x960' "$dest/run.log" || code=1
            grep -qF '[Tour] PASS' "$dest/run.log" || code=1
            if grep -Eq 'focus=False|focus=lost|reason=paused|Exception:|^Shader error' "$dest/run.log";then code=1;fi
        fi
        if [[ "$before" != "$(git rev-parse HEAD)" ]];then overlap=1;fi
        echo "$overlap" > "$dest/overlap"
        if [[ "$group" == time && "$overlap" != 0 ]] || [[ "$code" != 0 ]];then
            mv "$dest" "$O/rejected/$group-$label-$(date +%s)"
            echo "rejected $label attempt $attempt rc=$code overlap=$overlap"
            sleep 3
            continue
        fi
        grep -q '^rc=0 ' "$dest/meta.txt"
        [[ -s "$dest/trace22.csv" && -s "$dest/events22.csv" ]]
        return 0
    done
    return 1
}
case "$mode" in
  pilot)
    paper_take views study-hatch 24 hatch
    paper_take views base-hatch 24 hatch
    paper_take views study-edge 27 edge
    paper_take views base-edge 27 edge
    for label in base study;do
        paper_take views "$label-en" 24 hatch -tourLanguage en -tourContrast -tourReduced
        paper_take views "$label-zh" 24 hatch -tourLanguage zh
        paper_take views "$label-tickets" 19 ticket
    done;;
  narrow)
    for label in base study;do
        paper_take narrow "$label-en" 24 hatch -tourLanguage en -tourContrast -tourReduced
        paper_take narrow "$label-zh" 24 hatch -tourLanguage zh
    done;;
  diagnostic)
    paper_take time base-short 19 short
    paper_take time study-short 19 short
    paper_take time late 19 short -v22LateRelease;;
  main)
    for label in base1 study1 study2 base2 base3 study3;do paper_take time "$label" 19 walk;done;;
  cuts)
    for label in base1 study1 study2 base2 base3 study3;do paper_take time "$label-cut" 27 cut;done;;
  levels)
    for n in {17..28};do paper_take levels "$n" "$n" "$n";done;;
  film)
    for label in base study;do paper_take video "$label-film" 19 film;done;;
  single) shift 3;paper_take "$@";;
  *) exit 64;;
esac
