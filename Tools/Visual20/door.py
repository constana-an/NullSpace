"""Use the complete BuildTour crossing counter across scene reload, not the sparse player track."""
import csv
from pathlib import Path
import re
import statistics
import sys
from timing import check_world

def sample(path):
    log=(path/'run.log').read_text()
    assert (path/'meta.txt').read_text().startswith('rc=0 ')
    for text in ('[Tour] PASS','[Tour] start 1920x1080 vSync=1','Metal device caps: Apple M3',
                 'aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High','route=straight reduced=False'):
        assert text in log,(path,text)
    assert not re.search(r'focus=False|focus=lost|reason=paused|\[Record\]|\[Tour\] shot|Exception:|^Shader error',log,re.M)
    def number(pattern):
        values=re.findall(pattern,log)
        assert len(values)==1,(path,pattern)
        return float(values[0])
    check_world(path,log)
    on=not path.name.startswith('off')
    extra={}
    if (path.parent/'ridge1').is_dir():
        for name in ('prepareMs','activationToLoadMs','movementReadyMs','firstFrameMs'):
            extra[name]=number(r'\[FrameTimes\] handoff scene=Level_ParadoxSanctuary .*?'+name+r'=([\d.]+)')
        for name in ('teleportMs','audioMs','applyMs'):
            extra[name]=number(r'\[V12Opera\] start frame=.*? '+name+r'=([\d.]+)')
        extra['mainEndMs']=number(r'\[V12Opera\] firstFrame .*? startToMainEndMs=([\d.]+)')
        assert 'yaw=0.0 pitch=10.0' in log and '[TerraceArrival] staged=False' in log
    return dict(run=path.name,**extra,setupMs=number(r'\[V20\] vertices=\d+ triangles=\d+ setupMs=([\d.]+) colliders=0') if on else '',
                crossingPeak=number(r'\[Tour\] frames phase=crossing .*?maxMs=([\d.]+)'),
                sceneMs=number(r'\[Passage\] route=straight reduced=False sceneMs=([\d.]+)'),
                inputMs=number(r'\[Passage\] inputMs=([\d.]+)'),
                allocatedMiB=number(r'\[Passage\] take=1 .*? allocatedMiB=([\d.]+)'))

root=Path(sys.argv[1])
a,b=('sunset','terraces') if (root/'door/sunset1').is_dir() else ('off','land')
if (root/'door/ridge1').is_dir():a,b='terraces','ridge'
rows=[sample(root/'door'/key) for key in (a+'1',b+'1',b+'2',a+'2',a+'3',b+'3')]
with (root/'door.csv').open('x',newline='') as f:
    out=csv.DictWriter(f,fieldnames=list(rows[0]))
    out.writeheader()
    out.writerows(rows)
for label in (a,b):
    group=[r for r in rows if r['run'].startswith(label)]
    print(label,{k:statistics.median(r[k] for r in group) for k in group[0] if k!='run' and group[0][k]!=''})
