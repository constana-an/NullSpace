"""Compare motor, grounding and the unmodified summit event in isolated native logs."""
import sys,re,math
from pathlib import Path
root=Path(sys.argv[1])
def load(d,mode,climb):
    t=(d/'run.log').read_text()
    got=re.findall(r'^\[Tour\] probe (\S+) room=(\(.+?\)) grounded=(True|False)',t,re.M)
    walk=re.findall(r'^\[Tour\] walk to (\(.+?\)) ok at (\(.+?\))',t,re.M)
    assert len(got)==(13 if climb else 5) and {g[2] for g in got}=={'True'}
    assert len(walk)==(20 if climb else 6)
    assert '\n[Tour] PASS\n' in t and '[Tour] expect nofall ok' in t
    assert '[R7 Facade] '+mode+' actualR6Bell=True westFaceChanged='+('False' if mode=='base' else 'True')+' addedColliders=0' in t
    if climb:
        assert t.count('[Opera] summit bell')==1 and t.count('reason=paused')==1
        assert t.index('[Opera] summit bell')<t.index('reason=paused')
        assert len(re.findall(r'^\[Tour\] step feet ',t,re.M))==1
        assert (d/'actual-summit.png').stat().st_size>30000
    else:
        assert len(re.findall(r'^\[Tour\] step feet ',t,re.M))==2 and '[Opera] summit bell' not in t
    print(d.name,len(walk),'motor targets;',len(got),'grounded probes;', 'one summit bell' if climb else 'offset lanes')
    return got,walk
candidate=sys.argv[2] if len(sys.argv)>2 else 'terrace'
for part in ('walk','flank'):
    B,H=(load(root/f'{part}-{v}',v,part=='walk') for v in ('base',candidate))
    def xyz(coord):return tuple(float(v) for v in coord[1:-1].split(','))
    assert [z[0] for z in B[0]]==[z[0] for z in H[0]]
    assert [z[0] for z in B[1]]==[z[0] for z in H[1]]
    positions=[math.dist(xyz(x[1]),xyz(y[1])) for j in range(2) for x,y in zip(B[j],H[j])]
    drift=max(positions,default=0.)
    assert drift<=.15,(part,drift,B,H)
    print(part,'maximum reported positional delta:',round(drift,3),'m')
print('R7 R6-control and new shell report same validated route and flank targets.')
