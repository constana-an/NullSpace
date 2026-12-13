"""Only encode the current pair after both pass the approach/reveal screen."""
from pathlib import Path
import subprocess
import sys
from analyze import read
root,out=map(Path,sys.argv[1:3])
report=read(out/'flash.csv')
pairs=('base','plate')
assert [(r['run'],r['phase']) for r in report]==[(k,p) for k in pairs for p in ('approach','reveal')]
for label in pairs:
    start=int(next(r['start'] for r in report if r['run']==label and r['phase']=='approach'))
    luma=read(out/(label+'-luma.csv'))
    raw=root/'film'/label/'movie'
    assert len(luma)==len(list(raw.glob('frame_*.jpg')))
    assert len(luma)>start+322 and all(int(r['frame'])==i for i,r in enumerate(luma))
    vals=[float(r['topMean']) for r in luma[start:]]
    if max(vals)>135 or max(abs(a-b) for a,b in zip(vals,vals[1:]))>35:
        raise ValueError(label+' failed the playback screen')
for label in pairs:
    start=int(next(r['start'] for r in report if r['run']==label and r['phase']=='approach'))
    raw=root/'film'/label/'movie'
    movie=out/(label+'.mp4')
    subprocess.run(['ffmpeg','-n','-loglevel','error','-xerror','-framerate','30','-start_number',str(start),
                    '-i',str(raw/'frame_%06d.jpg'),'-vf','scale=1920:1080:in_range=full:out_range=tv,format=yuv420p',
                    '-c:v','libx264','-threads','2','-preset','veryfast','-crf','16','-movflags','+faststart',str(movie)],check=True)
    n=int(subprocess.check_output(['ffprobe','-v','error','-count_frames','-select_streams','v:0',
             '-show_entries','stream=nb_read_frames','-of','csv=p=0',str(movie)]))
    assert n==len(list(raw.glob('frame_*.jpg')))-start
    print(movie,n,'frames',round(n/30,2),'s')
