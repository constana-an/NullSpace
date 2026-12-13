#!/bin/zsh
# Same night route as timing, with a fixed 30 fps clock. Never use for timings.
set -eu
set -C
cd "${0:a:h}/../.."
exe="${1:A}"
out="${2:A}/walk"
[[ -x "$exe" && ! -e "$out" ]]
mkdir "$out"
python3 -B Tools/Visual24/routes.py timing | python3 -c '
import sys,json
s=json.load(sys.stdin)["steps"]
start=s.index("act24 1")
end=s.index("meter guest")
take=s[start:end]+s[end+1:]
steps=[a for a in take if a!="endmeter"]
assert sum(a.startswith("feet ") for a in steps)==1
assert sum(a.startswith("walkdoor ") for a in steps)==2
print(json.dumps(dict(steps=steps)))' > "$out/route.json"
for mode in base study;do
    opts=()
    if [[ "$mode" == study ]]; then opts+=(-v24Study);fi
    d="$out/$mode"
    for attempt in 1 2 3;do
        while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile ]];do sleep 5;done
        if zsh Tools/Visual12/ns12_tour.sh "$exe" "$d" Level_C6_SnowInn shots -monitor 1 -aa smaa-high \
            -tourShots "$out/route.json" -record "$d/movie" -recordFps 30 -recordQuality 95 "${opts[@]}" &&
            grep -q '^rc=0 ' "$d/meta.txt";then break;fi
        mv "$d" "$out/$mode-invalid-$attempt"
    done
    grep -q 'expect room Room_GUESTC' "$d/run.log"
    grep -q 'ice=False' "$d/run.log"
done
for mode in base study;do
    d="$out/$mode"
    ffmpeg -nostdin -v error -n -framerate 30 -i "$d/movie/frame_%06d.jpg" \
        -vf scale=1920:1080:in_range=full:out_range=tv,format=yuv420p -c:v libx264 -crf 17 -preset veryfast -movflags +faststart "$d/play.mp4"
    total="$(ffprobe -v error -count_frames -select_streams v:0 -show_entries stream=nb_read_frames -of csv=p=0 "$d/play.mp4")"
    grep -F "[Record] $total frame(s) written" "$d/run.log"
    [[ $(ls "$d"/movie/frame_*.jpg | wc -l) == *"$total" ]]
done
