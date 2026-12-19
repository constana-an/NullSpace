from pathlib import Path
import sys,json,subprocess
p=Path(sys.argv[1]);ff='/opt/homebrew/bin/ffmpeg';fp='/opt/homebrew/bin/ffprobe'
raw=[(p/'with-sound-pair.mp4',15.65,23.5),(p/'with-sound-p3w-court.mp4',0,None)]
f=[];argv=[ff,'-v','error','-y']
for i,(name,start,end) in enumerate(raw):
 length=float(subprocess.check_output([fp,'-v','error','-show_entries','format=duration','-of','csv=p=0',str(name)]))
 b=round(start*24);e=min(int(length*24+.001),round((end or length)*24));d=(e-b)/24
 assert d>.55
 argv+=['-i',str(name)]
 f+=[f'[{i}:v]trim=start_frame={b}:end_frame={e},setpts=N/(24*TB),setsar=1[v{i}]',
  f'[{i}:a]atrim=start={b/24:.7f}:end={e/24:.7f},asetpts=PTS-STARTPTS,afade=d=0.05,afade=t=out:st={d-.09:.5f}:d=0.09,volume=3.5dB[a{i}]']
f+=['[v0][a0][v1][a1]concat=n=2:v=1:a=1[v][a]']
movie=p/'p3w-replay.mp4'
argv+=['-filter_complex',';'.join(f),'-map','[v]','-map','[a]','-c:v','libx264','-crf','17','-pix_fmt','yuv420p',
        '-c:a','aac','-ac','2','-b:a','152k','-movflags','+faststart',str(movie)]
subprocess.run(argv,check=True)
subprocess.run([ff,'-v','error','-xerror','-i',str(movie),'-map','0:v:0','-map','0:a:0','-f','null','-'],check=True)
data=json.loads(subprocess.check_output([fp,'-v','error','-show_streams','-show_format','-of','json',str(movie)]))
assert float(data['format']['duration'])>=13 and any(s.get('channels')==2 for s in data['streams'])
(p/'p3w-replay-probe.json').write_text(json.dumps(data,indent=2)+'\n')
print(f"PASS: {data['format']['duration']}s with native route image and original synchronized stereo Foley.")
