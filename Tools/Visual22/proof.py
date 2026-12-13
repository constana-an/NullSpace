"""Validate V22 sightline equivalence, frame timing and shot coverage offline."""
from pathlib import Path
import csv, re, sys, statistics as st
import measure

def event_times(d):
    f=measure.rows(d/'trace22.csv')
    e=measure.rows(d/'events22.csv')
    sample=f
    if not d.name.endswith('-cut'):
        start=next(int(a['frame']) for a in e if a['event']=='window')
        sample=measure.window(f,start,90000)
    cross=[int(b['frame']) for a,b in zip(sample,sample[1:]) if a['room']!=b['room']]
    out=[]
    for i,event in enumerate(e):
        if event['event']!='worldBegin':continue
        result=next(k for k in range(i+1,len(e)) if e[k]['event']=='solveEnd')
        span=e[i:result+1]
        assert len({m['frame'] for m in span})==1
        frame=int(event['frame'])
        rays=next((m['detail'] for m in span if m['event']=='rays'),'0-0')
        count,diff=map(int,rays.split('-'))
        assert diff==0
        end=next(m for m in span if m['event']=='worldEnd')
        def duration(a,b):return float(b['t'])-float(a['t'])
        delay=next((frame-c for c in cross if 0<=frame-c<=30),None)
        following=[r for r in f if frame<int(r['frame'])<=frame+4]
        pairs=[duration(a,b) for a,b in zip(span,span[1:]) if a['event']=='windowBegin' and b['event']=='windowEnd']
        out.append(dict(run=d.name,frame=frame,afterRoom=delay,worldMs=round(duration(event,end),4),
                        sightMs=round(sum(pairs),4),solveMs=round(duration(end,span[-1]),4),rays=count,
                        decision=span[-1]['detail'],peakNext4=max((float(t['ms']) for t in following),default=0)))
    return out

def result_table(o):
    data=[]
    for suffix in ('','-cut'):
        for label in ['base','study']:
            subset=[v for j in range(1,4) for v in event_times(o/'time'/(label+str(j)+suffix))]
            data.extend(subset)
            door=[v for v in subset if v['afterRoom'] is not None]
            assert len(door)==(3 if suffix else 18)
            print(label,suffix or 'tickets',len(door),{key:round(st.median(r[key] for r in door),4)
                for key in ('worldMs','sightMs','solveMs','rays','peakNext4')},set(r['decision'] for r in door))
    measure.write(o/'world.csv',data)

def completion(o):
    table=[]
    for i in range(17,29):
        d=o/'solved'/str(i)
        log=(d/'run.log').read_text()
        assert (d/'result').read_text()=='0 True',d
        assert '[Autoplay] PASS all' in log and '[V22] different' not in log
        checks=[(int(a),int(b)) for a,b in re.findall(r'\[V22\] rays=(\d+) mismatches=(\d+)',log)]
        assert not any(b for a,b in checks)
        record=int(re.search(r'\[Record\] (\d+) frame\(s\) written',log)[1])
        jpgs=sorted((d/'raw').glob('frame_*.jpg'))
        assert len(jpgs)==record and all(p.name==f'frame_{j:06d}.jpg' for j,p in enumerate(jpgs))
        summary=next(line for line in log.splitlines() if '[Playtest] level_complete level=Level_C3_' in line)
        counters=dict(re.findall(r'(\w+)=([^ ]+)',summary))
        table.append(dict(id=i,level=counters['level'],frames=record,rays=sum(a for a,b in checks),
                         disagreements=sum(b for a,b in checks),**{k:counters[k] for k in ['rotations','connects','folds','cuts','traversals','resets']}))
    print('completed',len(table),'rays',sum(int(x['rays']) for x in table))
    measure.write(o/'solutions.csv',table)

def outro(o):
    # Count the flat tan roof, excluding the letterbox bars. Keep the full frames.
    import cv2,numpy as np
    data=[]
    for i in range(1170,1248):
        p=o/'solved/28/raw'/f'frame_{i:06d}.jpg'
        frame=cv2.imread(str(p))
        assert frame.shape==(1080,1920,3)
        area=frame[130:-130,:,::-1].astype(np.int16)
        match=(np.abs(area-[217,199,159])<=7).all(axis=2)
        data.append(dict(frame=i,sec=round(i/30,4),tanRatio=round(float(match.mean()),6)))
    measure.write(o/'roof.csv',data)
    print([row for row in data if row['tanRatio']>=.90])

def inspect(o):
    from PIL import Image
    paths=list(Path('Builds/Visual19/Evidence').glob('baseline-f1121728'))
    assert len(paths)==1
    h=paths[0]
    table=[]
    for i in range(17,29):
        old=h/('extra' if i in [24,25,27] else 'film')/str(i)
        d=o/'levels'/str(i)
        assert '[Tour] PASS' in (d/'run.log').read_text()
        grid=Image.new('RGB',(1600,450))
        for k,name in enumerate(['entry','near','result','back']):
            import numpy as np
            pair=[]
            for j,p in enumerate([old,d]):
                with Image.open(p/(name+'.png')) as im:
                    assert im.size==(1920,1080)
                    pair.append(np.asarray(im.convert('RGB'),dtype=np.int16))
                    grid.paste(im.resize((400,225)),(k*400,j*225))
            table.append(dict(id=i,view=name,baseline=str(old),new=str(d.relative_to(o)),rgbMae=round(float(np.abs(pair[0]-pair[1]).mean()),4)))
        with (o/'check'/f'{i}.jpg').open('xb') as file:grid.save(file,'JPEG',quality=95)
    measure.write(o/'poses.csv',table)
    print(len(table),'paired views')

if __name__=='__main__':
    {'levels':inspect,'world':result_table,'outro':outro,'solutions':completion}[sys.argv[2]](Path(sys.argv[1]))
