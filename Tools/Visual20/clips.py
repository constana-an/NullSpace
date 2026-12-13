"""Export uncut walking segments from fixed-step Unity captures, without repositioning."""
import csv
import json
import math
from pathlib import Path
import re
import subprocess
import sys

def encode(directory):
    log = (directory/'run.log').read_text()
    assert '[Tour] PASS' in log and 'at 30 fps (fixed step)' in log
    assert (directory/'meta.txt').read_text().startswith('rc=0 ')
    start = int(re.search(r'frame size 1920x1080 firstEngineFrame=(\d+)',log)[1])
    total = int(re.search(r'\[Record\] (\d+) frame',log)[1])
    source = directory/'raw'
    assert total == len(list(source.glob('frame_*.jpg')))
    with (directory/'frames.csv').open() as f:
        data=list(csv.DictReader(f))
    phases=['court','gallery','tower']
    if (directory.parent.parent/'west.json').is_file():phases.append('west')
    for phase in phases:
        rows=[r for r in data if r['phase']==phase]
        first=int(rows[0]['frame'])-start
        n=len(rows)
        assert 0<=first<=total-n and n>180
        assert all(int(r['frame'])==start+first+i and r['focus']=='True' for i,r in enumerate(rows))
        def feet(r):
            return tuple(float(r[k]) for k in 'xyz')
        displacement=max(math.dist(feet(a),feet(b)) for a,b in zip(rows,rows[1:]))
        turn=max(abs((float(a[k])-float(b[k])+180)%360-180) for a,b in zip(rows,rows[1:]) for k in ('yaw','pitch'))
        assert displacement < .5
        print(directory.name,phase,'first',first,'frames',n,'seconds',round(n/30,2),
              'max step (m)',round(displacement,3),'max angle (deg)',round(turn,3),flush=True)
        clip=directory/(phase+'.mp4')
        subprocess.run(['ffmpeg','-hide_banner','-loglevel','error','-n','-xerror','-framerate','30',
                        '-start_number',str(first),'-i',str(source/'frame_%06d.jpg'),'-frames:v',str(n),
                        '-vf','scale=1920:1080:in_range=full:out_range=tv,format=yuv420p',
                        '-c:v','libx264','-threads','3','-preset','veryfast','-crf','16','-movflags','+faststart',clip],check=True)
        stream=json.loads(subprocess.check_output(['ffprobe','-v','error','-count_frames','-select_streams','v',
                           '-show_streams','-of','json',clip]))['streams'][0]
        assert (stream['width'],stream['height'],stream['r_frame_rate'],int(stream['nb_read_frames']))==(1920,1080,'30/1',n)

if __name__=='__main__':
    for name in sys.argv[1:]:
        encode(Path(name))
