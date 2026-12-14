"""Offline analysis. Run: python3 -B analyze.py <run root> <new report directory>."""
from pathlib import Path
import csv
import re
import statistics
import sys

TAGS = ('dusk','duskSide','turn90','turn142','turn149','turn180','turn270')
RUNS = ('base1','study1','study2','base2','base3','study3')

def read(path):
    with path.open(newline='') as f:
        return list(csv.DictReader(f))

def write(path, rows):
    if not rows:
        return
    with path.open('x', newline='') as f:
        w = csv.DictWriter(f, fieldnames=rows[0])
        w.writeheader()
        w.writerows(rows)

def load(folder):
    log = (folder/'run.log').read_text()
    for expected in ('[Tour] PASS','[Tour] expect nofall ok','[V24] interior=True ice=False',
                     '[Inn25] study='+str(folder.name.startswith('study')),
                     'source=UP_03 target=GUESTC_02','source=GUESTC_02 target=UP_03'):
        if expected not in log:
            raise ValueError((folder,expected))
    if folder.parent.name == 'shots':
        probes = {}
        for tag in TAGS:
            probe = re.search(r'\[Tour\] probe '+tag+r' room=(\([^)]+\)) grounded=True',log)
            if not probe or not (folder/(tag+'.png')).stat().st_size:
                raise ValueError((folder,tag))
            probes[tag] = probe[1]
        return probes
    events = read(folder/'events22.csv')
    steps = [(int(e['frame']), e['detail']) for e in events if e['event']=='step']
    start = next(i for i,s in steps if s=='meter guest')
    end = next(i for i,s in steps if s=='endmeter' and i>start)
    door = next(i for i,s in steps if s.startswith('walkdoor -45') and i>start)
    turns = [i for i,s in steps if start<i<door and s.startswith('look ')]
    if len(turns)!=180:
        raise ValueError((folder,len(turns)))
    trace = {int(r['frame']):r for r in read(folder/'trace22.csv')}
    extra = {int(r['frame']):r for r in read(folder/'inn25.csv')}
    phase = next(line for line in log.splitlines() if line.startswith('[Tour] frames phase=guest '))
    official = dict(re.findall(r'(\w+)=([\d.]+)',phase))
    if any(i not in trace or i not in extra or trace[i]['focus']!='True' for i in range(start,end)):
        raise ValueError((folder,'guest trace missing or unfocused'))
    if folder.name.startswith('base') and any(int(x['skipped']) for x in extra.values()):
        raise ValueError('study active on control')
    return trace, extra, events, start, end, turns, official

def quant(values, p):
    return sorted(values)[int(len(values)*p)]

def analyze(folder):
    trace, extra, events, start, end, turns, official = load(folder)
    # A step runs after Update. Its rendered image belongs to f; unscaledDeltaTime
    # observed on f+1 is the elapsed frame interval. FrameTiming samples can lag.
    active = list(range(start, end))
    if len(active) != int(official['n']):
        raise ValueError((folder,len(active),official))
    marks = {}
    for e in events:
        if e['event']!='step':
            marks.setdefault(int(e['frame']),[]).append(e['event']+'='+e['detail'])
    rows = []
    for i in active:
        r = trace[i+1]
        row = dict(run=folder.name,workFrame=i,nextMs=r['ms'],time=r['t'],room=r['room'],
                   x=r['x'],z=r['z'],yaw=r['yaw'],pitch=r['pitch'],turn=int(i in turns),
                   events='|'.join(marks.get(i,[])))
        row.update({k:v for k,v in extra[i].items() if k!='frame'})
        rows.append(row)
    if abs(float(official['maxMs']) - max(float(r['nextMs']) for r in rows))>.006:
        raise ValueError((folder,'meter misalignment'))
    stats = []
    for tag, part in [('guest',rows),('turn',[r for r in rows if r['turn']])]:
        ms = [float(r['nextMs']) for r in part]
        peak = part[ms.index(max(ms))]
        s = dict(run=folder.name,segment=tag,n=len(ms),med=quant(ms,.50),p95=quant(ms,.95),
                 p99=quant(ms,.99),peak=max(ms),above25=sum(x>25 for x in ms),
                 over33=official['over33'] if tag=='guest' else sum(x>1000/30 for x in ms),
                 peakWorkFrame=peak['workFrame'],peakYaw=peak['yaw'],peakRoom=peak['room'],
                 shadowCalls=sum(int(r['runs']) for r in part),skips=sum(int(r['skipped']) for r in part),
                 renders=sum(r['events'].count('renderBegin=') for r in part),
                 gpuSamples=sum(float(r['gpu'])>0 for r in part))
        for k in ('gpu','cpu','main','render','present','Camera','Shadow','Shoji','Act','Snow',
                  'Steam','Vapour','Paper','Music','Feet','Door','Films','Rooms'):
            vals = [float(r[k]) for r in part]
            if k in ('gpu','cpu','main','render','present'):
                vals = [v for v in vals if v>0]
            for suffix,q in [('Med',.5),('P95',.95),('Max',None)]:
                s[k+suffix] = (quant(vals,q) if q else max(vals)) if vals else ''
        stats.append(s)
    return stats,rows

def images(root,out):
    import numpy as np
    from PIL import Image
    folders = [root/'shots'/s for s in ('base','study')]
    poses = list(map(load,folders))
    if poses[0]!=poses[1]:
        raise ValueError(('shot poses differ',poses))
    results = []
    for tag in TAGS:
        a,b = [Image.open(p/(tag+'.png')).convert('RGB') for p in folders]
        if a.size!=b.size or a.size!=(1920,1080):
            raise ValueError(tag)
        d = np.abs(np.asarray(a,dtype=np.int16) - np.asarray(b,dtype=np.int16))
        changed = d.max(axis=2)
        results.append(dict(tag=tag,pose=poses[0][tag],mae=round(float(d.mean()),6),
                            pixelChanged=int((changed>0).sum()),over4=int((changed>4).sum()),
                            maximum=int(changed.max())))
    write(out/'images.csv',results)

def report(root,out):
    out.mkdir(exist_ok=False)
    summary,frames,windows=[],[],[]
    for name in RUNS:
        stats,rows=analyze(root/'timing'/name)
        summary+=stats
        frames+=rows
        for i,r in enumerate(rows):
            if float(r['nextMs'])>25 or r['workFrame']==stats[1]['peakWorkFrame']:
                for j in range(max(0,i-4),min(i+9,len(rows))):
                    windows.append(dict(offset=j-i,center=r['workFrame'],**rows[j]))
    write(out/'summary.csv',summary)
    write(out/'guest.csv',frames)
    write(out/'windows.csv',windows)
    medians=[]
    for segment in ('guest','turn'):
        for arm in ('base','study'):
            data=[s for s in summary if s['segment']==segment and s['run'].startswith(arm)]
            row=dict(segment=segment,arm=arm)
            for key in ('n','above25','over33','shadowCalls','skips','renders','gpuSamples'):
                row[key]=sum(int(d[key]) for d in data)
            for key in ('med','p95','p99','peak','CameraMed','CameraP95','ShadowMed','ShadowP95','gpuMed','gpuP95'):
                row[key]=statistics.median(d[key] for d in data) if all(d[key]!='' for d in data) else ''
            medians.append(row)
    write(out/'medians.csv',medians)
    images(root,out)

if __name__=='__main__':
    if sys.argv[1]=='check':
        load(Path(sys.argv[2]))
    else:
        report(Path(sys.argv[1]),Path(sys.argv[2]))
