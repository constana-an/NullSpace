"""Check the 113 handoff on identical builds, including both sides of scene activation."""
import csv
from pathlib import Path
import re
import statistics
import sys
from timing import check,check_world


def read(d):
    log=(d/'run.log').read_text()
    meta=(d/'meta.txt').read_text()
    early=d.name.startswith('terracesEarly')
    check(meta.startswith('rc=0 ') and ('-v20Early' in meta)==early,d)
    check_world(d,log)
    for s in ('[Tour] PASS','[Tour] start 1920x1080 vSync=1','Metal device caps: Apple M3',
              'aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High',
              '[Passage] route=straight reduced=False','yaw=0.0 pitch=10.0'):
        check(s in log,(d,s))
    check(not re.search(r'focus=False|focus=lost|reason=paused|\[Tour\] FAIL|\[Record\]|\[Tour\] shot|^Shader error|^ERROR:|^[\w.]+Exception:',log,re.M),d)
    def get(pattern):
        values=re.findall(pattern,log)
        check(len(values)==1,(d,pattern))
        return values[0]
    arrival=int(get(r'\[TerraceArrival\] staged='+str(early)+r' frame=(\d+)'))
    check(('[TerracePrepared]' in log)==early,d)
    frame=int(get(r'\[TerracePrepared\] frame=(\d+) active=False')) if early else arrival
    check(not early or frame<arrival,d)
    def metric(k):return float(get(r'\[Passage\].*? '+k+r'=([\d.]+)'))
    spikes=[(float(ms),int(n)) for ms,n in re.findall(r'\[FrameTimes\] spike ([\d.]+)ms .*? frame=(\d+)',log)]
    first=float(get(r'\[V12Opera\] firstFrame .*?unscaledDtMs=([\d.]+)'))
    peak=float(get(r'\[Tour\] frames phase=crossing .*?maxMs=([\d.]+)'))
    # FrameTimeProbe limits >25 ms messages to the first 20, then reports
    # only >=50 ms. Never infer zero in a window if those logs were capped.
    with (d/'frames.csv').open() as src:
        frames=list(csv.DictReader(src))
    check(all(r['focus']=='True' for r in frames),d)
    check(int(frames[-1]['frame']) >= arrival+301,d)
    before=[float(r['ms']) for r in frames if r['phase']=='crossing' and int(r['frame'])<arrival]
    after=[ms for ms,n in spikes if arrival+1<n<=arrival+301]
    return dict(run=d.name,setupMs=float(get(r'\[V20\].*?setupMs=([\d.]+)')),prepared=frame,arrival=arrival,
                beforePeak=round(max(before),2),beforeOver25=sum(ms>25 for ms in before),
                firstFrame=first,crossingPeak=peak,sceneMs=metric('sceneMs'),inputMs=metric('inputMs'),
                spikeLines=len(spikes),post300maxOver25=max(after,default='') if len(spikes)<20 else 'NA',
                post300countOver25=len(after) if len(spikes)<20 else 'NA')



root=Path(sys.argv[1])
labels=['sunset','terraces','terracesEarly']
rows=[read(root/'early'/(label+str(i))) for label in labels for i in range(1,4)]
with (root/'early.csv').open('x',newline='') as f:
    out=csv.DictWriter(f,fieldnames=list(rows[0]))
    out.writeheader()
    out.writerows(rows)
for i,label in enumerate(labels):
    print(label, {k:statistics.median(r[k] for r in rows[3*i:3*i+3])
                  for k in ('setupMs','firstFrame','crossingPeak','sceneMs','inputMs','beforePeak','beforeOver25')})
