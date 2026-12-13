"""Same 90s window as V19. No captures, missing samples or focus loss allowed."""
from pathlib import Path
import csv, re, statistics as st, sys
from runpy import run_path
m19=run_path(str(Path(__file__).resolve().parents[1]/'Visual19/measure.py'))
rows,window,stats,route=(m19[key] for key in ('rows','window','stats','route'))

def load22(d):
    f,e=rows(d/'trace22.csv'),rows(d/'events22.csv')
    log=(d/'run.log').read_text()
    assert (d/'meta.txt').read_text().startswith('rc=0 ') and (d/'overlap').read_text().strip()=='0',d
    assert '[Tour] PASS' in log and '[Tour] start 1920x1080 vSync=1' in log
    assert 'Metal device caps: Apple M3' in log and 'aa override smaa-high -> SubpixelMorphologicalAntiAliasing/High' in log
    assert not re.search(r'focus=False|focus=lost|reason=paused|\[Tour\] FAIL|\[Record\]|\[Tour\] shot|^Shader error|^ERROR:|^[\w.]+Exception:',log,re.M)
    assert all(a['focus']=='True' for a in f)
    assert all(int(b['frame'])==int(a['frame'])+1 and float(b['t'])>=float(a['t']) for a,b in zip(f,f[1:]))
    return log,f,e

def write(path,values):
    with path.open('x',newline='') as out:
        w=csv.DictWriter(out,fieldnames=values[0])
        w.writeheader()
        w.writerows(values)

def checks(d,short=False):
    log,f,e=load22(d)
    start=next(int(a['frame']) for a in e if a['event']=='window')
    take=[a for a in f if int(a['frame'])>start] if short else window(f,start,90000)
    assert {a['room'] for a in take}=={'Room_H','Room_R'}
    fold=next(int(a['frame']) for a in e if a['event']=='step' and a['detail'].startswith('fold '))
    summary={'run':d.name, **(stats(take) if short else route(log,f,e))}
    summary['foldPeak']=max(float(a['ms']) for a in f if fold<=int(a['frame'])<fold+100)
    summary['frames25']=sum(float(a['ms'])>25 for a in take)
    summary['foldResolution']=' '.join(a['detail'] for a in e if a['event']=='captureBegin' and int(a['frame'])==fold)
    events=[]
    for i,(a,b) in enumerate(zip(take,take[1:])):
        if a['room']==b['room']:continue
        frm=int(b['frame'])
        span=f[frm-int(f[0]['frame']):frm-int(f[0]['frame'])+31]
        assert len(span)==31
        marks=[m for m in e if frm-2<=int(m['frame'])<=frm+30]
        assert len([m for m in marks if m['event']=='traverse'])==1
        jobs=[m['detail'] for m in marks if m['event']=='beginJob']
        swaps=[int(m['frame'])-frm for m in marks if m['event']=='refresh']
        release=[int(m['frame'])-frm for m in e if m['event']=='releaseW' and frm<=int(m['frame'])<=frm+40]
        times=[float(t['ms']) for t in span]
        events.append(dict(run=d.name,room=b['room'],frame=frm,jobs=' '.join(jobs),refresh=' '.join(map(str,swaps)),release=release[0] if release else '',peak=max(times),offset=times.index(max(times)),over33=sum(x>33.3 for x in times)))
    assert len(events)==(2 if short else 6)
    summary['medianDoor']=round(st.median(r['peak'] for r in events),4)
    summary['slowDoors']=sum(r['over33']>0 for r in events)
    print(d.name,summary['foldResolution'],summary['foldPeak'],summary['medianDoor'],summary['slowDoors'],summary['p95'],summary['p99'],summary['peak'],summary['over33'])
    return summary,events

def cuts(d):
    log,f,e=load22(d)
    def marks(label):return [int(m['frame']) for m in e if m['event']==label]
    h1,h2=marks('hold')
    r1,r2=marks('holdEnd')
    confirm,=marks('confirmed')
    gate,=marks('threshold')
    # The cut is an adjacent physical opening. No portal teleport event fires.
    traverse,=[int(b['frame']) for a,b in zip(f,f[1:]) if a['room']=='Room_H' and b['room']=='Room_G']
    assert not marks('traverse')
    edges=marks('edgeEnabled')
    done=marks('animationEnd')
    assert len(edges)==len(done)==2 and done==edges and h1<r1<h2<gate==r2==confirm<min(edges)<traverse
    def peak(a,b):
        return max(float(t['ms']) for t in f if a<=int(t['frame'])<=b)
    def elapsed(a,b):
        return round(sum(float(t['ms']) for t in f if a<int(t['frame'])<=b),3)
    assert 'expect room Room_G' in log
    return dict(run=d.name,hold1=h1,cancel=r1,hold2=h2,confirm=confirm,edge=edges[0],traverse=traverse,
        holdMs=elapsed(h2,confirm),edgeMs=elapsed(confirm,edges[0]),openingPeak=peak(confirm,confirm+30),
        edgePeak=peak(edges[0],edges[0]+30),crossPeak=peak(traverse,traverse+30),
        captures=' '.join(map(str,marks('captureEnd'))),refresh=' '.join(map(str,marks('refresh'))))

if __name__=='__main__':
    o=Path(sys.argv[1]);mode=sys.argv[2]
    assert mode in ['diagnostic','cuts','main']
    quick=mode=='diagnostic'
    keys=['base-short','study-short','late'] if quick else ['base1','study1','study2','base2','base3','study3']
    if mode=='cuts':
        data=[cuts(o/'time'/(k+'-cut')) for k in keys]
        write(o/'cuts.csv',data)
        for group in ['base','study']:
            print(group,{key:st.median(d[key] for d in data if d['run'].startswith(group)) for key in ['holdMs','edgeMs','openingPeak','edgePeak','crossPeak']})
    else:
        results=[checks(o/'time'/k,quick) for k in keys]
        write(o/(mode+'.csv'),[a for a,b in results])
        write(o/(mode+'-doors.csv'),[r for a,b in results for r in b])
