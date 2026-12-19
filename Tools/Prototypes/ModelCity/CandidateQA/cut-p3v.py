import sys,subprocess,json
from pathlib import Path
q=Path(sys.argv[1]); ff='/opt/homebrew/bin/ffmpeg';fp='/opt/homebrew/bin/ffprobe'
# The earlier case is deliberately kept chronological: the two moving shadows, the existing upper lookout,
# and then the uncut exit rehearsal around the same opening worktable.
vids=[
 ('pair',15.9,24.05),
 ('p3v-window',.25,None),
 ('door',0,None),
 ('p3v-depth',0,None)
]
cmd=[ff,'-hide_banner','-loglevel','error','-y'];f=[];seconds=[]
for i,(key,start,end) in enumerate(vids):
 p=q/f'with-sound-{key}.mp4'
 run=float(subprocess.check_output([fp,'-v','error','-show_entries','format=duration','-of','csv=p=0',str(p)]))
 cut=min(end or run,run);b=round(start*24);e=min(int(run*24+.001),round(cut*24));d=(e-b)/24
 assert d>.5,(p,d,run,cut)
 cmd+=['-i',str(p)];seconds.append(d)
 f.append(f'[{i}:v]trim=start_frame={b}:end_frame={e},setpts=N/(24*TB),setsar=1[v{i}]')
 f.append(f'[{i}:a]atrim=start={b/24:.8f}:end={e/24:.8f},asetpts=PTS-STARTPTS,afade=d=0.045,afade=t=out:st={max(0,d-.075):.5f}:d=0.075,volume=3.5dB[a{i}]')
f.append(''.join(f'[v{i}][a{i}]' for i in range(len(vids)))+f'concat=n={len(vids)}:v=1:a=1[v][a]')
output=q/'p3v-replay.mp4'
cmd+=['-filter_complex',';'.join(f),'-map','[v]','-map','[a]','-c:v','libx264','-preset','medium','-crf','17',
      '-pix_fmt','yuv420p','-c:a','aac','-ar','48000','-b:a','150k','-movflags','+faststart',str(output)]
subprocess.run(cmd,check=True)
subprocess.run([ff,'-hide_banner','-v','error','-xerror','-i',str(output),'-map','0:v:0','-map','0:a:0','-f','null','-'],check=True)
probe=json.loads(subprocess.check_output([fp,'-v','error','-show_streams','-show_format','-of','json',str(output)]))
assert float(probe['format']['duration'])>20 and any(x.get('channels')==2 for x in probe['streams'])
(q/'p3v-replay-probe.json').write_text(json.dumps(probe,indent=2)+'\n')
print(f"PASS: {probe['format']['duration']}s native editable route with causal original stereo game Foley, full decode.")
