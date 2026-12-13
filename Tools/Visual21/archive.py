"""Recheck the V14 wall seam and V19 station photos. Requires the local evidence archives."""
import csv
import json
from pathlib import Path
import subprocess
import sys

ROOT = Path(__file__).resolve().parents[2]
OLD = ROOT/'Builds/Visual14/Evidence/hall-school-fcc78c11'
BASE = ROOT/'Builds/Visual19/Evidence/baseline-f1121728'


def table(path):
    with path.open() as f:
        return list(csv.DictReader(f))


def save(path, records):
    with path.open('x',newline='') as fp:
        out = csv.DictWriter(fp,list(records[0]))
        out.writeheader()
        out.writerows(records)


def school(out):
    rows=[]
    for run in range(1,4):
        d=BASE/f'time/ch4-{run}'
        frames={int(row['frame']):row for row in table(d/'frames.csv')}
        taps=[int(e['frame']) for e in table(d/'events.csv') if e['event']=='step' and e['detail']=='tap Q']
        assert len(taps)==4
        for n,frame in enumerate(taps,1):
            window=[frames[i] for i in range(frame,frame+8)]
            assert all(r['focus']=='True' and r['room']=='Room_LT' for r in window)
            peak=max(window,key=lambda r:float(r['ms']))
            rows.append(dict(run=run,tap=n,start=frame,peakAt=peak['frame'],ms=peak['ms']))
    save(out/'v19-q.csv',rows)
    print('V19 Q peaks',[r['ms'] for r in rows])


def gallery(out):
    for label,option in [('pan','--check'),('walk','--walk')]:
        dest=out/('v14-'+label+'.csv')
        before=[r for r in table(OLD/(label+'.csv')) if r['capture']=='r1-motion']
        if label=='pan':
            v=[float(r['median_row_peak_8bit']) for r in before]
            deltas=[abs(a-b) for a,b in zip(v,v[1:])]
            assert len(deltas)==49 and deltas==[float(r['abs_delta']) for r in before[1:]]
            print('V14 table: jumps > 60',sum(d>60 for d in deltas),'mean',sum(deltas)/len(deltas))
        else:
            assert len(before)==28
            print('V14 table: max bright pixels',max(int(r['max_bright_in_one_column']) for r in before))
        if (OLD/'r1-motion/movie/frame_000000.jpg').exists():
            with dest.open('x') as fp:
                subprocess.run([sys.executable,'-B',str(ROOT/'Tools/BuildTour/measure-seam.py'),option,str(OLD/'r1-motion')],check=True,stdout=fp)
            assert before==table(dest)
            print('Matched V14',label,len(before))
        else:
            print('V14 raw not present. Historical table only.',label,len(before))
            save(dest,before)


def coverage(out):
    layout=table(ROOT/'Documentation/Handoff/Visual12/Coverage_V19-V26.csv')
    entries=[row for row in layout if row['章节ID']=='ch1']
    assert len(entries)==16
    rows=[]
    shots=[]
    for num,row in enumerate(entries,1):
        d=BASE/('fix' if num in (4,5,7,13) else 'film')/f'{num:02d}'
        log=(d/'run.log').read_text()
        level=row['关卡ID']
        assert '[Tour] PASS' in log and f'scene={level} ' in log and (d/'meta.txt').read_text().startswith('rc=0 ')
        labels={1:'entry approach arrival return',2:'shed corner hall front',3:'corridor preview ready back',
                4:'source linked next back'}.get(num,'entry near result back').split()
        for label in labels:
            p=d/(label+'.png')
            assert p.is_file()
            shots.append(f"file '{p}'")
        rows.append(dict(index=num,level=level,name=row['关名'],archive=str(d.relative_to(ROOT)),photos=' '.join(labels)))
    save(out/'v19-tutorial.csv',rows)
    assert 'source=C_01 target=K_01' in (BASE/'fix/07/run.log').read_text()
    level=json.loads((ROOT/'Assets/_Project/Data/Levels/Level_C1M_07_WayBack.json').read_text())
    room=next(r for r in level['rooms'] if r['roomId']=='Room_C')
    assert room['doors'][0]['socketId']=='Socket_C_03'
    print('V19 tutorial',len(shots),'photos')
    for i in range(2):
        lst=out/f'tutorial{i+1}.list'
        with lst.open('x') as stream:
            stream.write('\n'.join(shots[i*32:i*32+32])+'\n')
        subprocess.run(['ffmpeg','-v','error','-n','-f','concat','-safe','0','-i',str(lst),
                        '-vf','scale=320:180,tile=4x8:padding=2','-frames:v','1','-q:v','2',str(lst.with_suffix('.jpg'))],check=True)


if __name__=='__main__':
    out=Path(sys.argv[1])
    out.mkdir(parents=True)
    school(out)
    coverage(out)
    gallery(out)
