"""V25 C5. setup/check use stdlib. 'report EVIDENCE NEW_FOLDER' also needs cv2/numpy."""
import csv
import hashlib
import json
import re
import statistics
import sys
from pathlib import Path

TOOL = Path(__file__).resolve().parent
sys.path.insert(0,str(TOOL.parents[1]/'Visual23'))
from routes import night, day, skip, poses, routes
from analyze import log, read, write

LABELS = 'base1 newton1 newton2 base2 base3 newton3'.split()
SHOTS = 'entrance bridge island return mirror'.split()
PHASES = ('nightEntry','turn','dayEntry','afterDay')
GROUPS = {'Clock':'Gameplay Notify', 'Gameplay':'Mirrors Wells Anamorph Sync Beams Power',
          'Notify':'Dust BeamTime Silhouette Crown Ambient NightLight HallEvent',
          'Mirrors':'Solid Colliders Upload', 'Anamorph':'Graph', 'Beams':'BeamPower BeamNotify'}


def steps():
    legacy=routes()['bench']
    crank=legacy[legacy.index('feet 2.5 .02 -4.3 0'):legacy.index('feet 0 .02 -5.8 180 -10')]
    def shots(prefix):
        return [s for key in SHOTS for s in ('feet '+poses[key], 'settle', 'expect room Room_H1',
                                              'probe '+prefix+key, 'shot '+prefix+key)]
    # Change the H1 yaw in timed runs, keeping the D and N rooms unchanged.
    # Independent pictures exercise the unchanged H1 angle as well.
    warm=night+skip+['wait 2']
    return {'time': warm+crank+['expect nofall']+day+['frames afterDay 3','expect nofall'],
            'views':warm+shots('')+['expect nofall']+day+skip+['wait 2']+shots('day-')+['expect nofall']}


def setup(root,player):
    for name,value in dict(player=dict(path=str(player),sha256=hashlib.sha256(player.read_bytes()).hexdigest()),
                           **{name:dict(steps=s) for name,s in steps().items()}).items():
        out=root/(name+'.json')
        if out.exists():
            assert json.loads(out.read_text())==value,out
        else:
            with out.open('x') as f:
                json.dump(value,f,indent=2)


def common(d):
    raw=log(d)
    candidate=d.name.startswith('newton')
    timed=d.parent.name=='time'
    assert (d/'profile').is_dir() and (d/'overlap').read_text().strip()=='0', d
    args=(d/'meta.txt').read_text().split(' args=')[1].split()
    for flag,on in [('-v23Study',False),('-v23Plate',False),('-v25Newton',candidate),
                    ('-v25NewtonAudit',candidate and not timed),('-v23Trace',timed)]:
        assert (flag in args)==on, (d,flag)
    assert '[Record]' not in raw and 'to=day via=Socket_H1_S' in raw, d
    assert '[Tour] expect nofall ok' in raw and 'look=night_short' in raw, d
    if candidate or timed:
        assert f'[V25Newton] reuse={candidate} audit={candidate and not timed} trace={timed}' in raw,d
    return raw


def trace(d,raw):
    assert '[Tour] shot ' not in raw and '[Playtest] mirror level=Level_C5_Monument id=M_H yaw=' in raw,d
    rows=read(d/'v23.csv')
    metrics={m[1]:dict(re.findall(r'(\w+)=([\d.]+)',m[2]))
             for m in re.finditer(r'^\[Tour\] frames phase=(\w+) (.*)',raw,re.M)}
    assert set(metrics)==set(PHASES),(d,metrics)
    first=int(rows[0]['frame'])
    assert all(int(r['frame'])==first+i and r['study']=='False' for i,r in enumerate(rows)),d
    assert all(r['focus']=='True' for r in rows if r['phase']),d
    samples,events,windows=[],[],[]
    for phase in PHASES:
        observed=[i for i,r in enumerate(rows) if r['phase']==phase]
        m=metrics[phase]
        assert len(observed)==int(m['n']) and observed[-1]-observed[0]+1==len(observed),(d,phase)
        peak=max(observed,key=lambda i:float(rows[i]['deltaMs']))
        assert abs(float(rows[peak]['deltaMs'])-float(m['maxMs']))<.006,(d,phase)
        sample=dict(run=d.name,phase=phase,frames=len(observed),p95=float(m['p95Ms']),
                    p99=float(m['p99Ms']),peak=float(m['maxMs']),over33=int(m['over33']),peakFrame=peak+first)
        samples.append(sample)
        if phase not in ('dayEntry','nightEntry'):continue
        hits=[i for i in range(observed[0]-2,observed[-1]+1) if int(rows[i]['ClockN'])]
        assert len(hits)==1,(d,phase,hits)
        i=hits[0]
        r=rows[i]
        assert all(r[k+'N']=='1' for k in ('Clock','Gameplay','Notify','Mirrors','Beams','Power')),r
        if not d.name.startswith('newton') or phase=='nightEntry':
            assert r['CellsHitN']=='0',r
        event=dict(sample)
        event.update(offset=peak-i,nextDelta=rows[i+1]['deltaMs'])
        event.update(r)
        for parent,children in GROUPS.items():
            event[parent+'OtherMs']=round(float(r[parent+'Ms'])-sum(float(r[c+'Ms']) for c in children.split()),5)
        events.append(event)
        for j in range(i-3,min(i+12,len(rows)-1)):
            windows.append(dict(run=d.name,action=phase,offset=j-i,nextDelta=rows[j+1]['deltaMs'],**rows[j]))
    return samples,events,windows


def pictures(d,raw):
    assert not (d/'v23.csv').exists(),d
    for prefix in ('','day-'):
        for key in SHOTS:
            tag=prefix+key
            with (d/(tag+'.png')).open('rb') as f:
                assert f.read(24)[16:24]==b'\0\0\x07\x80\0\0\x04\x38',(d,tag)
            assert re.search(r'^\[Tour\] probe '+tag+r' room=.*grounded=True',raw,re.M),(d,tag)
    audited=re.findall(r'^\[V25Newton\] audit (\w+) cells=(\d+) rects=(\d+)',raw,re.M)
    if d.name=='newton':
        assert audited, d
    return audited


def check(d):
    raw=common(d)
    if d.parent.name=='time':
        return trace(d,raw)
    return pictures(d,raw)


def report(root,out):
    import numpy as np
    import cv2
    cv2.setNumThreads(0)
    out.mkdir(parents=True,exist_ok=True)
    samples,events,windows=[],[],[]
    for label in LABELS:
        s,e,w=check(root/'time'/label)
        samples+=s
        events+=e
        windows+=w
    write(out/'phases.csv',samples)
    write(out/'events.csv',events)
    write(out/'windows.csv',windows)
    costs=[]
    for phase in ('nightEntry','dayEntry'):
        for k in events[0]:
            if not (k.endswith('Ms') or k in ('peak','nextDelta','CellsHitN','p95','p99','over33')):continue
            item=dict(phase=phase,metric=k)
            for prefix in ('base','newton'):
                group=[float(r[k]) for r in events if r['run'].startswith(prefix) and r['phase']==phase]
                assert len(group)==3
                item[prefix]=statistics.median(group)
                item[prefix+'All']=' '.join(map(str,group))
            item['change']=round(item['newton']-item['base'],5)
            costs.append(item)
            if k in ('ClockMs','GameplayMs','SolidMs','NotifyMs','peak','nextDelta','CellsHitN'):print(item)
    write(out/'medians.csv',costs)
    base,new=(root/'views'/k for k in ('base','newton'))
    check(base)
    audits=check(new)
    write(out/'audit.csv',[dict(surface=k,cells=n,rects=m) for k,n,m in audits])
    diffs=[]
    for path in sorted(base.glob('*.png')):
        a,b=(cv2.imread(str(d/path.name)) for d in (base,new))
        assert a.shape==b.shape==(1080,1920,3)
        diff=cv2.absdiff(a,b)
        diffs.append(dict(shot=path.stem,mean=round(float(diff.mean()),6),p99=float(np.percentile(diff,99)),
                          peak=int(diff.max()),pixelsOver5=int((diff.max(axis=2)>5).sum())))
    assert len(diffs)==len(SHOTS)*2
    write(out/'images.csv',diffs)


def review(root,out):
    """Keep full-frame differences in report(). Also isolate the tutorial text box."""
    import cv2
    cv2.setNumThreads(0)
    out.mkdir(parents=True,exist_ok=True)
    base,new=(root/'views'/k for k in ('base','newton'))
    logs=[common(d) for d in (base,new)]
    assert all(pictures(d,raw) is not None for d,raw in zip((base,new),logs))
    assert re.findall(r'^\[Tour\] probe .+',logs[0],re.M)==re.findall(r'^\[Tour\] probe .+',logs[1],re.M)
    audit=[]
    before,daytime=logs[1].split('to=day via=Socket_H1_S')
    for phase,raw in [('initial',before),('return',daytime)]:
        for surface,cells,rects in re.findall(r'^\[V25Newton\] audit (\w+) cells=(\d+) rects=(\d+)',raw,re.M):
            audit.append(dict(phase=phase,surface=surface,cells=cells,rects=rects))
    write(out/'audit-by-stage.csv',audit)
    diffs=[]
    for path in sorted(base.glob('*.png')):
        a,b=(cv2.imread(str(d/path.name)) for d in (base,new))
        assert a.shape==b.shape==(1080,1920,3)
        diff=cv2.absdiff(a,b).max(axis=2)
        n=int((diff>5).sum())
        # Union of the two prompt rectangles seen on the unmodified PNGs.
        diff[912:958,643:1275]=0
        count=int((diff>5).sum())
        diffs.append(dict(shot=path.stem,fullOver5=n,promptOver5=n-count,restOver5=count,restPeak=int(diff.max())))
    write(out/'regions.csv',diffs)
    work=[]
    for label in LABELS:
        folder=root/'time'/label
        rows=read(folder/'v23.csv')
        for phase in PHASES:
            ids=[i for i,r in enumerate(rows) if r['phase']==phase]
            top=max(ids,key=lambda i:float(rows[i]['deltaMs']))
            work.append(dict(run=label,phase=phase,total=len(ids),peakFrame=rows[top]['frame'],
                             peakMs=rows[top]['deltaMs'],over25=sum(float(rows[i]['deltaMs'])>25 for i in ids),
                             over50=sum(float(rows[i]['deltaMs'])>50 for i in ids),
                             **{stage+'N':sum(int(rows[i-1][stage+'N']) for i in ids)
                                for stage in ('Clock','Solid','CellsHit','Upload','Colliders','HallEvent')}))
    write(out/'stalls.csv',work)


def compare(first,repeat,out):
    """Cross-check two same-build passes. No wall-clock frame trace in V23 data."""
    import cv2
    cv2.setNumThreads(0)
    for filename in ('player.json','time.json','views.json'):
        assert (first/filename).read_bytes()==(repeat/filename).read_bytes(),filename
    out.mkdir(parents=True,exist_ok=True)
    clocks=[]
    for root in (first,repeat):
        for label in LABELS:
            folder=root/'time'/label
            raw=common(folder)
            rows=read(folder/'v23.csv')
            seconds={int(t):int(n) for t,n in re.findall(r'^\[FrameTimes\] sec=(\d+) frames=(\d+)',raw,re.M)}
            assert not (folder/'trace22.csv').exists(), 'Prefer the monotonic trace for this capture'
            for phase,target in [('dayEntry',1800),('afterDay',3000)]:
                # The route uses two real-time waits (1 + .8 s) for dayEntry,
                # plus step/settle overhead. Sum of dt can diverge from wall time.
                ms=[float(r['deltaMs']) for r in rows if r['phase']==phase]
                clocks.append(dict(batch=root.name,run=label,phase=phase,n=len(ms),minMs=min(ms),maxMs=max(ms),
                                   sumMs=round(sum(ms),4),scheduledWaitMs=target,uniqueDeltas=len(set(ms)),
                                   **{'sec'+str(t)+'Frames':seconds.get(t,'') for t in range(14,20)}))
    write(out/'clocks.csv',clocks)
    prompts=[]
    for path in sorted((first/'views/base').glob('*.png')):
        images=[cv2.imread(str(root/'views'/mode/path.name))[912:958,643:1275]
                for root in (first,repeat) for mode in ('base','newton')]
        for a,b,label in [(0,1,'first'),(2,3,'repeat'),(0,2,'base-base'),(1,3,'newton-newton')]:
            d=cv2.absdiff(images[a],images[b]).max(axis=2)
            prompts.append(dict(shot=path.stem,pair=label,peak=int(d.max()),
                                changed=int((d>0).sum()),over5=int((d>5).sum())))
    write(out/'prompts.csv',prompts)


if __name__=='__main__':
    mode=sys.argv[1]
    root=Path(sys.argv[2])
    if mode=='setup':setup(root,Path(sys.argv[3]))
    elif mode=='check':check(root)
    elif mode=='report':report(root,Path(sys.argv[3]))
    elif mode=='review':review(root,Path(sys.argv[3]))
    elif mode=='compare':compare(root,Path(sys.argv[3]),Path(sys.argv[4]))
    else:raise SystemExit('expected setup/check/report/review/compare')
