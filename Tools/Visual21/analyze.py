"""Read V21 run.zsh's completed outputs. Never substitute recording samples for timing."""
import argparse
import csv
from pathlib import Path
import re
import statistics as st
import subprocess
import sys

from archive import ROOT, save, table


def validate(d, kind):
    m=(d/'meta.txt').read_text()
    s=(d/'run.log').read_text()
    assert m.startswith('rc=0') and 'invalid' not in m and (d/'profile').is_dir(), d
    assert not re.search(r'^Shader error|\[Tour\] FAIL|Exception:|focus=False|focus=lost|reason=paused|\[Autoplay\] FAIL',s,re.M),d
    if kind=='solve':
        assert '[Autoplay] PASS all' in s and 'level_complete' in s, d
    else:
        assert '[Tour] PASS' in s and '[Tour] start 1920x1080 vSync=1' in s,d
    if kind=='time':
        assert '-v22Trace' in m and '-v21Trace' in m and '[Record]' not in s and '[Tour] shot' not in s,d
        assert not list(d.glob('*.png')) and 'fov=75 ' in s, d
    if kind=='film' or kind=='solve':
        assert 'at 30 fps (fixed step)' in s, d
    if d.name.startswith('study'):
        assert '-v21Study' in m and re.search(r'\[V21School\] gallery=4 plateLines=[1-9]\d*',s),d
    if d.name.startswith('base'):
        assert '-v21Study' not in m and '[V21School]' not in s,d
    return s


def stats(ms):
    ordered=sorted(ms)
    return dict(n=len(ms),seconds=round(sum(ms)*.001,4),p95=ordered[int(.95*len(ms))],p99=ordered[int(.99*len(ms))],
                peak=max(ms),over25=sum(v>25 for v in ms),over33=sum(v>33.3 for v in ms))


def measure_run(d):
    rot=d.name.startswith('rot')
    s=validate(d,'time')
    events=table(d/'events22.csv')
    frames={int(r['frame']):r for r in table(d/'trace22.csv')}
    taps=[e for e in events if e['event']=='step' and e['detail'].startswith('tap ')]
    expected='Q Q Q R' if rot else 'Q Q Q V A R Q R'
    assert ' '.join(e['detail'][-1] for e in taps)==expected,d
    notes=[dict(field.split('=',1) for field in line.split()) for line in re.findall(r'^\[V21\] (.+)$',s,re.M)]
    expected='Open Cancel Open Confirm Landed' if rot else 'Open Cancel Open Axis Direction Confirm Landed Open Confirm Landed'
    assert ' '.join(note['action'] for note in notes)==expected,(d,notes)
    assert not re.search(r'overlapping actions',s)
    keypoints=[]
    marks=iter(taps)
    for seq,note in enumerate(notes,1):
        frame=int(note['frame'])
        is_landing=note['action']=='Landed'
        onset=frame if is_landing else int(next(marks)['frame'])
        assert 0<=frame-onset<5 and int(note['mainFrame'])>=frame and float(note['cameraMs'])>=0, (d,note,onset)
        assert note['room']==('Room_R' if rot else 'Room_LT'),note
        # Match V19's eight-frame window, including the frame enqueuing the input.
        ids=range(onset,onset+8)
        # FrameTimeProbe.Segment prioritises an active room transaction over the room id.
        segments={note['room']}
        if note['action'] in ('Confirm','Landed'):
            segments.add('Rotating')
        assert all(frames[i]['focus']=='True' and frames[i]['room'] in segments for i in ids),d
        ms=[float(frames[i]['ms']) for i in ids]
        # The action-based eight intervals begin one update AFTER the controller received the key.
        intervals=[float(n) for n in note.pop('intervals').split(',')]
        assert len(intervals)==8 and max(abs(v-float(frames[frame+1+i]['ms'])) for i,v in enumerate(intervals))<.005
        keypoints.append(dict(run=d.name,seq=seq,**note,inputFrame=onset,inputPeak=max(ms),
                              peakOffset=ms.index(max(ms)),afterPeak=max(intervals),
                              x=frames[frame]['x'],y=frames[frame]['y'],z=frames[frame]['z']))
    observed=[int(note['pose']) for note in notes if note['action']=='Landed']
    assert observed==([1] if rot else [11,0]), (d,observed)
    assert re.search(r'\[Tour\] probe afterX .*?grounded=True rotate=Idle',s)
    if rot:
        assert '[Tour] expect room Room_X ok' in s
        return keypoints,None
    assert re.search(r'\[Tour\] probe afterZ .*?grounded=True rotate=Idle',s)
    start,=[int(e['frame']) for e in events if e['event']=='window']
    stop,=[int(e['frame']) for e in events if e['detail']=='probe galleryEnd']
    motion=[frames[i] for i in range(start,stop)]
    assert len(motion)>320 and all(m['room']=='Room_G4' and m['focus']=='True' for m in motion),d
    travel=float(motion[-1]['x'])-float(motion[0]['x'])
    assert 24<travel<26,d
    return keypoints,dict(run=d.name,metres=round(travel,3),**stats([float(m['ms']) for m in motion]))


def timings(src,dst):
    all_actions=[]
    movement=[]
    for group in ['base','study','rot']:
        runs=[]
        for i in range(1,4):
            samples,motion=measure_run(src/'time'/(group+str(i)))
            all_actions.extend(samples)
            if motion:
                movement.append(motion)
            runs.append(samples)
        print(group)
        for seq,triplet in enumerate(zip(*runs),1):
            print(seq,triplet[0]['action'],{k:round(st.median(float(r[k]) for r in triplet),3)
                  for k in ['checkMs','buildMs','logicMs','cameraMs','toEndMs','inputPeak']})
    # Match the school preview direction, resting pose and world position across all six starts.
    for seq in range(1,11):
        states={tuple(a[k] for k in ('axis','direction','plus','minus','pose','x','y','z'))
                for a in all_actions if a['seq']==seq and not a['run'].startswith('rot')}
        assert len(states)==1,(seq,states)
    save(dst/'actions.csv',all_actions)
    save(dst/'walk.csv',movement)
    print('walk',movement)


def images(src,dst):
    import cv2
    cv2.setNumThreads(1)
    import numpy as np
    def luma(path):
        bgr=cv2.imread(str(path))
        assert bgr.shape==(1080,1920,3),path
        return cv2.cvtColor(bgr,cv2.COLOR_BGR2GRAY)
    for label in ['base','study']:
        s=validate(src/'shots'/label,'shots')
        assert 'expect room Room_402 ok' in s and 'expect room Room_401 ok' in s
    names=('lobby','passage','plaque','from402','corridor','cabinet','plate','rows','back','seats','axis','x','z')
    records=[]
    for name in names:
        a,b=[luma(src/'shots'/label/(name+'.png')) for label in ['base','study']]
        delta=cv2.absdiff(a,b)
        records.append(dict(view=name,roi='full',base=np.mean(a),study=np.mean(b),
                            meanAbs=np.mean(delta),changed8=int((delta>8).sum())))
    save(dst/'images.csv',records)
    print('images',[(r['view'],round(r['meanAbs'],3)) for r in records])
    s=validate(src/'shots/wayback','shots')
    assert 'source=C_01 target=K_01' in s and '[Tour] expect room Room_K ok' in s
    hall=src/'film/hall'
    validate(hall,'film')
    for label,option in [('east','--check'),('east-walk','--walk')]:
        with (dst/(label+'.csv')).open('x') as fp:
            subprocess.run([sys.executable,'-B',str(ROOT/'Tools/BuildTour/measure-seam.py'),option,str(hall)],check=True,stdout=fp)
    # Align the independent west sweep on fixed coordinates mirrored about x=960.
    # Keep both contact regions in the data even when the old east wall is brighter.
    def anchor(f):
        return f[58:326,680:870]
    def gray(path):
        return cv2.imread(str(path),cv2.IMREAD_GRAYSCALE)
    refs=[anchor(gray(hall/(title+'.png'))) for title in ('westStart','westFinish')]
    hits=[[],[]]
    values=[]
    for i,f in enumerate(sorted((hall/'movie').glob('frame_*.jpg'))):
        frame=gray(f)
        assert f.name==f'frame_{i:06d}.jpg' and frame.shape==(1080,1920)
        for ref,indices in zip(refs,hits):
            if cv2.mean(cv2.absdiff(anchor(frame),ref))[0]<2:
                indices.append(i)
        values.append(float(np.median(frame[478:560,450:550].max(axis=1))))
    assert min(len(h) for h in hits)>=3
    left,right=max(hits[0])+1,min(hits[1])
    assert right-left==50,(left,right,hits)
    rows=[dict(frame=i,peak=values[i],delta=abs(values[i]-values[i-1]) if i>left else '') for i in range(left,right)]
    save(dst/'west.csv',rows)
    for direction,key in [('east','abs_delta'),('west','delta')]:
        dx=[float(r[key]) for r in table(dst/(direction+'.csv'))[1:]]
        print(direction,len(dx),'jumps',sum(v>60 for v in dx),'meanAbs',st.mean(dx))


def movies(src,dst):
    rows=[]
    for kind,name in [('film','base'),('film','study'),('solve','wayback'),('solve','gravity')]:
        d=src/kind/name
        log=validate(d,kind)
        folder=d/('movie' if kind=='film' else 'raw')
        if name=='gravity':
            for alert in ['plate pressed under the boxed tray','R_02 powered and traversable','box settled at the tray target']:
                assert alert in log, alert
        if name=='wayback':
            assert "box on C's spawn side" in log
        movie=dst/(name+'.mp4')
        frames=sorted(folder.glob('frame_*.jpg'))
        assert frames and all(f.name==f'frame_{i:06d}.jpg' for i,f in enumerate(frames))
        subprocess.run(['ffmpeg','-n','-v','error','-threads','1','-filter_threads','1','-xerror','-framerate','30','-i',str(folder/'frame_%06d.jpg'),
                        '-vf','scale=1920:1080:in_range=full:out_range=tv,format=yuv420p','-c:v','libx264','-threads','1','-preset','veryfast',
                        '-crf','16','-movflags','+faststart',str(movie)],check=True)
        total=int(subprocess.check_output(['ffprobe','-v','error','-threads','1','-count_frames','-select_streams','v:0',
                                           '-show_entries','stream=nb_read_frames','-of','csv=p=0',str(movie)]))
        assert total==len(frames)
        rows.append(dict(clip=movie.name,frames=total,seconds=round(total/30,3)))
        subprocess.run(['ffmpeg','-n','-v','error','-threads','1','-filter_threads','1','-i',str(movie),'-vf','fps=1,scale=256:144,tile=5x10:padding=2',
                        '-frames:v','1','-q:v','2',str(dst/(name+'.jpg'))],check=True)
    save(dst/'movies.csv',rows)
    print(rows)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('evidence',type=Path)
    parser.add_argument('out',type=Path)
    parser.add_argument('mode',choices=['timings','images','movies','all'],default='all',nargs='?')
    args=parser.parse_args()
    args.out.mkdir(parents=True)
    for fn in (timings,images,movies):
        if args.mode in ('all',fn.__name__):
            fn(args.evidence,args.out)
