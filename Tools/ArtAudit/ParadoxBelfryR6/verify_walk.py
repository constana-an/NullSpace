"""Compare motor, grounding and the unmodified summit event in isolated native logs."""
import sys,re
from pathlib import Path
root=Path(sys.argv[1])
def load(d,mode):
    t=(d/'run.log').read_text()
    got=re.findall(r'^\[Tour\] probe (\S+) room=(\(.+?\)) grounded=(True|False)',t,re.M)
    walk=re.findall(r'^\[Tour\] walk to (\(.+?\)) ok at (\(.+?\))',t,re.M)
    assert len(got)==10 and {g[2] for g in got}=={'True'}
    assert len(walk)==17
    assert '\n[Tour] PASS\n' in t and '[Tour] expect nofall ok' in t
    assert '[R6 Belfry] '+mode+' visualsOnly=True newColliders=0' in t
    assert t.count('[Opera] summit bell')==1 and t.count('reason=paused')==1
    assert t.index('[Opera] summit bell')<t.index('reason=paused')
    assert len(re.findall(r'^\[Tour\] step feet ',t,re.M))==1
    assert (d/'actual-summit.png').stat().st_size>30000
    print(d.name,len(walk),'motor targets;',len(got),'grounded probes; one summit bell and pause')
    return got,walk
B,H=(load(root/f'walk-{v}',v) for v in ('base','high'))
assert B==H,(B,H)
print('R6 baseline and latest candidate report identical route positions.')
