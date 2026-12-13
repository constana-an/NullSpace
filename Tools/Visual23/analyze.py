"""C5 acceptance. No camera or player playback, no files overwritten. Run with Python -B."""
import csv
import re
from pathlib import Path
import statistics
import sys

STAGES = 'Arrival Clock Hall Preview PreviewSubmit Probe Mirror Link Lookup'.split()
PHASES = 'nightEntry dome idle mirror turn back link dayEntry'.split()
ROOT = Path(__file__).resolve().parents[2]
V16 = ROOT/'Builds/Visual16/Evidence/dome-fb42d44b'
V19 = ROOT/'Builds/Visual19/Evidence/baseline-f1121728'


def read(path):
    with path.open(encoding='utf-8-sig') as f:
        return list(csv.DictReader(f))


def write(path,rows):
    if not rows:
        raise ValueError(path)
    with path.open('x',newline='') as f:
        w=csv.DictWriter(f,fieldnames=list(rows[0]))
        w.writeheader()
        w.writerows(rows)


def log(d):
    text=(d/'run.log').read_text()
    assert (d/'meta.txt').read_text().startswith('rc=0 '),d
    for anchor in ('[Tour] PASS','[Tour] start 1920x1080 vSync=1','fov=75 ',
                   'scene=Level_C5_Monument','to=night via=Socket_H1_D'):
        assert anchor in text, (anchor,d)
    assert not re.search(r'focus=lost|focus=False|reason=paused|^Shader error|^ERROR:|^[A-Za-z.]+Exception:', text,re.M),d
    return text


def timing(d):
    text=log(d)
    for marker in ('to=day via=Socket_H1_S','[Tour] connect Socket_E3_R Socket_E4_R ok',
                   'look=night_short','dome_reveal_done level=Level_C5_Monument after=9.8',
                   'scale=Idle:Double','[Tour] expect room Room_S4 ok','gpu=Apple M3'):
        assert marker in text,(d,marker)
    assert '[Record]' not in text and '[Tour] shot ' not in text,d
    def parse(kind):
        return {m[1]:dict(re.findall(r'(\w+)=([\d.]+)',m[2])) for m in
                re.finditer(r'^\[Tour\] '+kind+r'(\w+) (.*)',text,re.M)}
    data,meters=parse('frames phase='),parse('meter ')
    assert set(data)==set(PHASES) and set(meters)==set(PHASES)-{'idle','back'},d
    return [dict(run=d.name,phase=p,frames=int(r['n']),p95=float(r['p95Ms']),p99=float(r['p99Ms']),
                 peak=float(r['maxMs']),over33=int(r['over33']),mirrors=meters[p]['renders'] if p in meters else '',
                 mirrorMax=meters[p]['maxSubmitMs'] if p in meters else '') for p,r in data.items()]


def trace(d):
    samples=timing(d)
    trace=read(d/'v23.csv')
    first=int(trace[0]['frame'])
    expected = str(d.name.startswith('study'))
    assert all(int(r['frame'])==first+i and r['study']==expected for i,r in enumerate(trace)),d
    windows=[]
    for s in samples:
        phase=s['phase']
        observed=[i for i,r in enumerate(trace) if r['phase']==phase]
        assert len(observed)==s['frames'] and observed[-1]-observed[0]+1==len(observed), (d,phase)
        assert all(trace[i]['focus']=='True' for i in observed),d
        peak=max(observed,key=lambda i:float(trace[i]['deltaMs']))
        assert abs(float(trace[peak]['deltaMs'])-s['peak'])<.006,(d,phase)
        s['overlap']=int((d/'overlap').read_text())
        section=range(observed[0]-1,observed[-1])  # work interval ending at Update i
        s['peakFrame']=first+peak
        for k in STAGES:
            s[k+'N']=sum(int(trace[i][k+'N']) for i in section)
            s[k+'MaxMs']=max(float(trace[i][k+'Ms']) for i in section)
        event={'link':'LinkN','nightEntry':'ClockN','dayEntry':'ClockN'}.get(phase)
        s['eventFrame']=s['peakOffset']=''
        if event:
            hits=[i for i in range(observed[0]-3,observed[-1]+1) if int(trace[i][event])>0]
            assert len(hits)==1,(d,phase,hits)
            anchor=hits[0]
            s['eventFrame']=first+anchor
            s['peakOffset']=peak-anchor
            # Delay samples come from Update. Render queuing and display sync can extend beyond N+1.
            for i in sorted(set(range(anchor-2,anchor+9))|set(range(peak-3,peak+2))):
                if 0<=i<len(trace)-1:
                    windows.append(dict(run=d.name,action=phase,offset=i-anchor,
                                        nextDelta=trace[i+1]['deltaMs'],**trace[i]))
    return samples,windows


def collect(d,out,which):
    if which=='cache': labels=['base1','study1','study2','base2','base3','study3']
    elif which=='plate': labels=['base5','plate5','plate6','base6','base7','plate7']
    elif which=='extra': labels=['base4','study4']
    else: raise ValueError(which)
    samples,windows=[],[]
    for label in labels:
        a,b=trace(d/'time'/label)
        samples.extend(a)
        windows.extend(b)
    write(out/'timing.csv',samples)
    write(out/'windows.csv',windows)
    for p in ('nightEntry','link','dayEntry'):
        for mode in ('base',re.sub('[0-9]','',labels[1])):
            rows=[r for r in samples if r['phase']==p and r['run'].startswith(mode) and not r['overlap']]
            if not rows:
                print(p,mode,'no uncontested samples')
                continue
            print(p,mode,len(rows),'peaks',[r['peak'] for r in rows],
                  'median max CPU per frame', {k: round(statistics.median(r[k+'MaxMs'] for r in rows),4) for k in STAGES})


def legacy(out):
    stats=[]
    for i in range(1,7):stats.extend(timing(V16/f'r2-{i:02d}'))
    archive=[r for r in read(V16/'timing.csv') if r['版本']=='r2']
    assert len(stats)==len(archive)==48
    for a,b in zip(stats,archive):
        assert int(b['nframes'])==a['frames'] and float(b['peak'])==a['peak'] and float(b['p95'])==a['p95']
    write(out/'v16-recheck.csv',stats)
    for phase in ('nightEntry','link','dayEntry'):
        peaks=[r['peak'] for r in stats if r['phase']==phase]
        print('V16',phase,peaks,'rerun median',statistics.median(peaks[1:]))
    data=[]
    for r in read(V19/'timing.csv'):
        if not r['run'].startswith('ch5-'):continue
        frames=[f for f in read(V19/'time'/r['run']/'frames.csv') if int(r['start'])<int(f['frame'])<=int(r['last'])]
        assert len(frames)==int(r['n']) and all(f['focus']=='True' and f['room']=='Room_H1' for f in frames)
        ms=sorted(float(f['ms']) for f in frames)
        assert abs(round(sum(ms),3)-float(r['ms']))<.001
        for k,q in [('p95',.95),('p99',.99),('peak',1)]:
            assert abs(ms[min(len(ms)-1,int(len(ms)*q))]-float(r[k]))<.001,(k,r['run'])
        hot=next(f for f in frames if f['ms'] and float(f['ms'])==ms[-1])
        data.append(dict(run=r['run'],n=len(ms),ms=round(sum(ms),3),p95=r['p95'],p99=r['p99'],peak=ms[-1],
                         frame=hot['frame'],x=hot['x'],z=hot['z'],yaw=hot['yaw'],pitch=hot['pitch']))
    assert len(data)==3
    write(out/'v19-recheck.csv',data)
    print('V19 verified',sum(r['n'] for r in data),'frames')


if __name__=='__main__':
    root=Path(sys.argv[1])
    out=Path(sys.argv[2])
    out.mkdir(parents=True,exist_ok=True)
    if sys.argv[3]=='legacy':legacy(out)
    else:collect(root,out,sys.argv[3])
