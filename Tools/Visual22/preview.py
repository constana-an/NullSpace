"""Generate local previews from player frames only. No title cards, generated frames or audio."""
from pathlib import Path
import subprocess,sys,re,os
import cv2
import numpy as np
root=Path(sys.argv[1])
def encode(d,source):
    log=(d/'run.log').read_text()
    count=int(re.search(r'\[Record\] (\d+) frame\(s\) written',log)[1])
    assert ('[Autoplay] PASS all' in log or '[Tour] PASS' in log) and 'focus=lost' not in log
    assert 'frame size 1920x1080' in log and 'at 30 fps' in log
    frames=sorted((d/source).glob('frame_*.jpg'))
    assert len(frames)==count and all(f.name==f'frame_{i:06d}.jpg' for i,f in enumerate(frames))
    movie=d/'play.mp4'
    if not movie.exists():
        subprocess.run(['ffmpeg','-n','-nostdin','-v','error','-threads','2','-framerate','30','-i',str(d/source/'frame_%06d.jpg'),
                        '-vf','scale=1920:1080:in_range=full:out_range=tv,format=yuv420p','-threads','2','-c:v','libx264','-crf','17','-preset','veryfast','-movflags','+faststart',str(movie)],check=True)
    actual=int(subprocess.check_output(['ffprobe','-v','error','-count_frames','-select_streams','v:0','-show_entries','stream=nb_read_frames','-of','csv=p=0',str(movie)]))
    assert actual==count
    def grid(target,idx):
        if target.exists():return
        sheet=np.zeros((144*((len(idx)+4)//5),1280,3),np.uint8)
        for j,k in enumerate(idx):
            im=cv2.imread(str(frames[k]),cv2.IMREAD_REDUCED_COLOR_4)
            y,x=144*(j//5),256*(j%5)
            sheet[y:y+144,x:x+256]=cv2.resize(im,(256,144),interpolation=cv2.INTER_AREA)
        with target.open('xb') as wr:wr.write(cv2.imencode('.jpg',sheet,[cv2.IMWRITE_JPEG_QUALITY,95])[1].tobytes())
    grid(d/'sequence.jpg',list(range(15,count,60))+[count-1])
    if d.name=='28':grid(d/'end.jpg',list(range(count-204,count,6))+[count-1])
    print(d.name,count,round(count/30,2),flush=True)
cv2.setNumThreads(1)
for key in sys.argv[2:]:
    if key.isdigit():encode(root/'solved'/key,'raw')
    else:encode(root/'video'/(key+'-film'),'movie')
