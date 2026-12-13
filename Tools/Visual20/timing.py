"""Summarise study pairs. Reject contaminated or incomplete measurements."""
import csv, math, re, statistics, sys
from pathlib import Path

def check(ok,msg):
    if not ok:raise ValueError(msg)

def check_world(d,log):
    """Match the player log to the requested profile, including the study3 control."""
    terrain=d.name.startswith(('terraces','ridge'))
    present=d.name.startswith(('land','terraces','ridge','sunset'))
    check(present==('[V20] vertices=' in log),d)
    check(terrain==('[Terrace] returnLight=' in log),d)
    if present:check('colliders=0' in log,d)
    if d.name.startswith(('terraces','ridge','sunset')):
        name='ridge' if d.name.startswith('ridge') else 'terraces' if terrain else 'sunset'
        check('/'+name+'.bin' in (d/'meta.txt').read_text(),d)
        with (d.parent.parent/(name+'.bin')).open('rb') as f:
            import struct
            version,n=struct.unpack('<ii',f.read(8))
        check(version==(202013 if terrain else 202012),d)
        check(f'[V20] vertices={n} triangles={n//2} ' in log,d)

def summary(d):
    log=(d/'run.log').read_text()
    check((d/'meta.txt').read_text().startswith('rc=0 '),d)
    for s in ('[Tour] PASS','[Tour] start 1920x1080 vSync=1','Metal device caps: Apple M3',
              'aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High'):
        check(s in log,(d,s))
    check(not re.search(r'focus=False|focus=lost|reason=paused|\[Tour\] FAIL|\[Record\]|\[Tour\] shot|^Shader error|^ERROR:|^[\w.]+Exception:', log,re.M),d)
    check_world(d,log)
    groups={}
    with (d/'frames.csv').open() as src:
        for row in csv.DictReader(src):
            check(row['focus']=='True',d)
            groups.setdefault(row['phase'],[]).append(row)
    expected={'court','gallery','tower'}
    if (d.parent.parent/'west.json').is_file():expected.add('west')
    check(set(groups)==expected,d)
    for name,frames in groups.items():
        ms=[float(r['ms']) for r in frames]
        check(all(t>0 and math.isfinite(t) for t in ms),d)
        check(all(int(b['frame'])==int(a['frame'])+1 for a,b in zip(frames,frames[1:])),d)
        check(15<statistics.median(ms)<18 and sum(ms)>10000,d)
        xyz=lambda f:tuple(float(f[k]) for k in 'xyz')
        distance=sum(math.dist(xyz(a),xyz(b)) for a,b in zip(frames,frames[1:]))
        check(all(math.dist(xyz(a),xyz(b))<.65 for a,b in zip(frames,frames[1:])),d)
        check(distance>dict(court=28,gallery=7,tower=-1,west=30)[name],d)
        rank=sorted(ms)
        yield dict(run=d.name,phase=name,n=len(ms),seconds=round(sum(ms)/1000,3),metres=round(distance,2),
                   p95=rank[int(len(ms)*.95)],p99=rank[int(len(ms)*.99)],peak=max(ms),
                   over25=sum(t>25 for t in ms),over33=sum(t>33.3 for t in ms),over50=sum(t>50 for t in ms),
                   endpoint=' '.join(f'{v:.3f}' for v in xyz(frames[-1])))

if __name__=='__main__':
    samples=[row for path in sys.argv[2:] for row in summary(Path(path))]
    check(len({r['run'] for r in samples})==len(sys.argv)-2,'duplicate run')
    with Path(sys.argv[1]).open('x',newline='') as file:
        out=csv.DictWriter(file,fieldnames=list(samples[0]))
        out.writeheader()
        out.writerows(samples)
    for phase in ('court','gallery','tower','west'):
        for mode in ('off','land','sunset','terraces','ridge'):
            rows=[r for r in samples if r['phase']==phase and r['run'].startswith(mode)]
            if not rows:continue
            print(phase,mode,len(rows),'p95, p99 medians',*[round(statistics.median(r[k] for r in rows),3) for k in ('p95','p99')],
                  'max',*[round(max(r[k] for r in rows),3) for k in ('p95','p99','peak')],
                  'counts',*[sum(r[k] for r in rows) for k in ('over25','over33','over50')])
