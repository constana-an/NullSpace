from pathlib import Path
import json,subprocess
D=Path(__file__).resolve().parent/'review'
def montage(names,cols,out,w=480,h=282):
    files=[D/(n+'.png') for n in names]
    assert all(x.is_file() for x in files),[str(x) for x in files if not x.is_file()]
    cmd=['/opt/homebrew/bin/ffmpeg','-hide_banner','-loglevel','error','-y','-filter_complex_threads','1']
    for f in files: cmd+=['-threads','1','-i',str(f)]
    parts=[f'[{i}:v]scale={w}:{h},pad={w+8}:{h+8}:4:4:0x18212D[v{i}]' for i in range(len(names))]
    stack=''.join(f'[v{i}]' for i in range(len(names)))+f'xstack=inputs={len(names)}:layout='+'|'.join(f'{(i%cols)*(w+8)}_{(i//cols)*(h+8)}' for i in range(len(names)))
    subprocess.run(cmd+['-filter_complex',';'.join(parts+[stack]),'-frames:v','1','-q:v','2',str(D/out)],check=True)
rooms=['cloak','wing','fly','circle','store','pit']
names=['tag','programme','score','mask','sword','ticket','gel','baton']
montage([f'c7p_{s}_{side}' for s in rooms for side in ('before','after')],2,'C7_场景前后.jpg',540,318)
montage([f'c7p_hand_{s}_{side}_after' for s in names for side in ('held','inspect')],4,'C7_手持与查看.jpg',430,253)
# Merge camera entries from local corrected views into the single primary reference record.
p=D/'Cameras.json'; entries=json.loads(p.read_text())
for f in sorted(D.glob('Cameras_Revision*.json'),key=lambda p:p.stat().st_mtime): entries.update(json.loads(f.read_text()))
p.write_text(json.dumps(entries,ensure_ascii=False,indent=2)+'\n')
