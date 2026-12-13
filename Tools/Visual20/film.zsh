#!/bin/zsh
# Requires a study build with film_passage.py installed and both meshes.
set -eu
T="${0:a:h}"
cd "$T/../.."
P="${1:A}"
O="${2:A}"
models=(terraces sunset)
if [[ "${3:-}" == ridge ]];then models=(ridge terraces);fi
[[ -x "$P" && ! -e "$O/long" && -s "$O/$models[1].bin" && -s "$O/$models[2].bin" ]]
for key in "${models[@]}";do
  dir="$O/long/$key"
  while [[ -e Logs/.verify.lock || -e Temp/UnityLockfile ]];do sleep 4;done
  caffeinate -dimsu zsh Tools/Visual12/ns12_tour.sh "$P" "$dir" Level_C7_Opera opera \
    -aa smaa-high -monitor 1 -v20Landscape "$O/$key.bin" -tourInput trailer \
    -tourLookBack -v20WalkBack -record "$dir/raw" -recordFps 30 -recordClean
  (cd "$dir"
  python3 -B - <<'PY'
import csv,re,subprocess
from pathlib import Path
s=Path('run.log').read_text()
origin=int(re.search(r'firstEngineFrame=(\d+)',s)[1])
end=int(re.search(r'\[Record\] (\d+) frame',s)[1])
r=list(csv.DictReader(open('frames.csv')))
start=next(int(f['frame']) for f in r if f['phase']=='crossing')-origin+2
assert '[Passage] route=trailer' in s and end-start>=900
assert re.search(r'probe returnUp room=.*?grounded=True',s)
assert r[-1]['phase']=='returnUp' and abs(float(r[-1]['x'])-3.23)<.36
assert ('[Terrace] returnLight=5.00' in s)==(Path.cwd().name in ('terraces','ridge'))
print('113 start',start,'end',end,'duration',(end-start)/30)
subprocess.run(['ffmpeg','-n','-loglevel','error','-xerror','-framerate','30','-start_number',str(start),'-i','raw/frame_%06d.jpg','-vf','scale=1920:1080:in_range=full:out_range=tv,format=yuv420p','-c:v','libx264','-preset','veryfast','-crf','16','-movflags','+faststart','walk.mp4'],check=True)
actual=int(subprocess.check_output(['ffprobe','-v','error','-count_frames','-select_streams','v:0','-show_entries','stream=nb_read_frames','-of','csv=p=0','walk.mp4']))
assert actual==end-start
PY
  ffmpeg -n -loglevel error -i walk.mp4 -vf 'fps=1,scale=256:144,tile=6x8:padding=1' -frames:v 1 -q:v 2 frames.jpg)
done
