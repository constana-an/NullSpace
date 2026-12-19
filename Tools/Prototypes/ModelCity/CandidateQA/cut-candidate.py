from pathlib import Path
from fractions import Fraction
import sys,subprocess,json
q=Path(sys.argv[1]); ff='/opt/homebrew/bin/ffmpeg'; probe='/opt/homebrew/bin/ffprobe'
# Assembly begins with the actually absent bridge, then sees the last fitted frame.
bridge,frame=map(int,(q/'p3t-assembly-frames.txt').read_text().split())
tracks=[
 ('opening',0,10.75,'I. The first desk'),
 ('p3u-wood',0,None,None),
 ('p3u-stair',0,None,None),
 ('p3r-roof',0,None,None),
 ('p3r-desk',0,None,None),
 ('p3r-crossing',0,None,None),
 ('pair',.70,6.85,'II. The workshops'),
 ('pair',15.72,27.50,None),
 ('p3u-north-cross',.30,3.75,None),
 ('p3s-north',.12,None,None),
 ('paper',.42,7.15,None),
 ('p3t-carry',0,None,'III. The way back'),
 ('p3t-r09',0,None,None),
 ('assembly',max(0,bridge-39)/25,min(frame+22,254)/25,None),
 ('door',0,None,None),
 ('outside',0,2.42,None),
 ('p3t-desk',0,None,None)
]
command=[ff,'-hide_banner','-loglevel','error','-y']
layers=[]; stamps=[]; when=0
for i,(key,start,end,chapter) in enumerate(tracks):
 p=q/f'with-sound-{key}.mp4'
 length=float(subprocess.check_output([probe,'-v','error','-show_entries','format=duration','-of','csv=p=0',str(p)]))
 end=min(length,end if end else length)
 # All source clips are 24fps. Compose on exact frame boundaries.
 b=max(0,round(start*24));t=min(int(length*24+0.001),round(end*24))
 assert t-b>=10,(key,b,t,length)
 d=(t-b)/24.
 if chapter:stamps.append((round(when*1000),chapter))
 when+=d
 command+=['-i',str(p)]
 layers += [f'[{i}:v]trim=start_frame={b}:end_frame={t},setpts=N/(24*TB),setsar=1[v{i}]',
            f'[{i}:a]atrim=start={b/24:.9f}:end={t/24:.9f},asetpts=PTS-STARTPTS,'
            f'afade=t=in:st=0:d=0.055,afade=t=out:st={max(0,d-.075):.6f}:d=0.075,volume=3.5dB[a{i}]']
meta=q/'candidate-film-chapters.ffmeta'; lines=[';FFMETADATA1','title=The Model City / First-play candidate route','comment=Edited native automated route with synchronized original in-game foley. Contains the ending.']
for i,(ms,title) in enumerate(stamps):
 next_ms=stamps[i+1][0] if i+1<len(stamps) else round(when*1000)
 lines+=['[CHAPTER]','TIMEBASE=1/1000',f'START={ms}',f'END={next_ms}',f'title={title}']
meta.write_text('\n'.join(lines)+'\n')
command+=['-i',str(meta)]
layers.append(''.join(f'[v{i}][a{i}]' for i in range(len(tracks)))+f'concat=n={len(tracks)}:v=1:a=1[V][A]')
out=q/'candidate-walkthrough.mp4'
command+=['-filter_complex',';'.join(layers),'-map','[V]','-map','[A]','-map_metadata',str(len(tracks)),
          '-map_chapters',str(len(tracks)),'-pix_fmt','yuv420p','-c:v','libx264','-preset','medium','-crf','17',
          '-c:a','aac','-ar','48000','-b:a','160k','-movflags','+faststart',str(out)]
subprocess.run(command,check=True)
subprocess.run([ff,'-hide_banner','-v','error','-xerror','-i',str(out),'-map','0:v:0','-map','0:a:0','-f','null','-'],check=True)
i=json.loads(subprocess.check_output([probe,'-v','error','-show_streams','-show_chapters','-show_format','-of','json',str(out)]))
assert 59<float(i['format']['duration'])<98 and len(i['chapters'])==3
assert any(s.get('channels')==2 for s in i['streams'])
(q/'candidate-film-probe.json').write_text(json.dumps(i,indent=2)+'\n')
print(f"PASS: {i['format']['duration']} seconds, edited real route, 3 indexed acts and stereo in-game foley.")
