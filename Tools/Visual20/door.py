"""Use the complete BuildTour crossing counter across scene reload, not the sparse player track."""
import csv
from pathlib import Path
import re
import statistics
import sys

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
    on=path.name.startswith('land')
    assert on==('[V20] vertices=' in log)
    return dict(run=path.name,setupMs=number(r'\[V20\] vertices=153840 triangles=76920 setupMs=([\d.]+) colliders=0') if on else '',
                crossingPeak=number(r'\[Tour\] frames phase=crossing .*?maxMs=([\d.]+)'),
                sceneMs=number(r'\[Passage\] route=straight reduced=False sceneMs=([\d.]+)'),
                inputMs=number(r'\[Passage\] inputMs=([\d.]+)'),
                allocatedMiB=number(r'\[Passage\] take=1 .*? allocatedMiB=([\d.]+)'))

root=Path(sys.argv[1])
rows=[sample(root/'door'/key) for key in ('off1','land1','land2','off2','off3','land3')]
with (root/'door.csv').open('x',newline='') as f:
    out=csv.DictWriter(f,fieldnames=list(rows[0]))
    out.writeheader()
    out.writerows(rows)
for label in ('off','land'):
    group=[r for r in rows if r['run'].startswith(label)]
    print(label,{k:statistics.median(r[k] for r in group) for k in group[0] if k!='run' and group[0][k]!=''})
