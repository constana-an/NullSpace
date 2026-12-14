"""Offline readout for matched lecture-theatre runs. No game or editor launched here."""
from pathlib import Path
import argparse
import csv
import re
import statistics as st
import sys

ROOT = Path(__file__).resolve().parents[3]
sys.path.insert(0, str(ROOT/'Tools/Visual21'))
from archive import save, table
from analyze import stats, validate
from routes import steps

ORDER = ['time/control1', 'time/study1', 'time/study2', 'time/control2',
         'time/control3', 'time/study3', 'shots/control', 'shots/study']
POSES = ['before', 'first', 'cancel', 'again', 'axis', 'reverse', 'afterZ', 'returnX', 'afterX']
LOOK_DOWN = {'first', 'axis', 'reverse', 'returnX'}
SHOTS = [view for name in POSES for view in ([name, name+'Floor'] if name in LOOK_DOWN else [name])]


def route(kind):
    old = next(steps())[1]
    old = old[:old.index('feet -2.5 12.05 6 90')] + ['expect nofall']
    if kind == 'time':
        return old
    # Fixed camera, same initial pose and controls, no trace or timing from captures.
    start = old[:3] + ['look 270 15', 'wait .5', 'shot before']
    targets = iter(POSES[1:])
    for command in old[4:]:
        start.append(command)
        if command.startswith('wait '):
            name = next(targets)
            start.extend(['probe hud'+name, 'shot '+name])
            if name in LOOK_DOWN:
                start.extend(['look 270 -52','wait .15','shot '+name+'Floor','look 270 15','wait .15'])
    assert next(targets, None) is None
    return start


def check(d):
    kind = d.parent.name
    run = d.name
    study = run.startswith('study')
    log = validate(d, kind)
    args = (d/'meta.txt').read_text().split()
    assert '-v21Study' in args and ('-v25School' in args) == study
    assert '[V21School] gallery=4 plateLines=' in log
    assert 'scene=Level_C4_School' in log and 'fov=75 ' in log
    assert '-record' not in args and '[Record]' not in log
    assert not re.search(r'(^ERROR:|overlapping actions)', log, re.M)
    for i in ('afterZ','afterX'):
        assert re.search(r'\[Tour\] probe '+i+r' .*grounded=True rotate=Idle',log)
    assert re.findall(r'^\[Playtest\] rotate .*?dir=([+-]90).*?result=ok axis=([XZ]) pose=(\d+)', log, re.M) == [
        ('-90','Z','11'), ('+90','X','0')]
    if kind == 'shots':
        assert '-v21Trace' not in args and '-v22Trace' not in args and '[V21] ' not in log
        for name in SHOTS:
            f = d/(name+'.png')
            assert f.stat().st_size > 10000 and f.read_bytes()[:8] == b'\x89PNG\r\n\x1a\n', f
        return
    frames = {int(row['frame']):row for row in table(d/'trace22.csv')}
    events = table(d/'events22.csv')
    controls = [e for e in events if e['event'] == 'step']
    assert [e['detail'] for e in controls] == route('time')
    taps = [int(e['frame']) for e in controls if e['detail'].startswith('tap ')]
    begin, pan, end = [int(controls[i]['frame']) for i in (0,3,-1)]
    assert all(frames[i]['focus'] == 'True' for i in range(begin, end))
    assert all(frames[i]['room'] in ('Room_LT','Rotating') for i in range(begin+2,end))
    notes = [dict(pair.split('=',1) for pair in line.split())
             for line in re.findall(r'^\[V21\] (.+)$',log,re.M)]
    assert [r['action'] for r in notes] == 'Open Cancel Open Axis Direction Confirm Landed Open Confirm Landed'.split()
    assert [r['axis'] for r in notes] == list('XXXZZZZXXX')
    assert [r['direction'] for r in notes] == '1 1 1 1 -1 -1 -1 1 1 1'.split()
    assert [r['pose'] for r in notes if r['action']=='Landed'] == ['11','0']
    actions = []
    keys = iter(taps)
    for seq, note in enumerate(notes,1):
        frame = int(note['frame'])
        onset = frame if note['action']=='Landed' else next(keys)
        assert note['room']=='Room_LT' and 0<=frame-onset<5
        assert int(note['mainFrame']) >= frame and float(note['cameraMs'])>=0
        if note['action'] in ('Open','Axis'):
            assert note['plus']==note['minus']=='True'
        intervals = [float(v) for v in note.pop('intervals').split(',')]
        assert len(intervals)==8 and all(abs(ms-float(frames[frame+j+1]['ms'])) < .005
                                         for j,ms in enumerate(intervals))
        xyz = [float(frames[frame][key]) for key in 'xyz']
        assert max(abs(a-b) for a,b in zip(xyz,[25.75,-.09,0])) < .01
        peak = max(float(frames[i]['ms']) for i in range(onset,onset+8))
        actions.append(dict(run=run,seq=seq,**note,onset=onset,inputPeak=peak,afterPeak=max(intervals),
                            x=xyz[0],y=xyz[1],z=xyz[2]))
    sections = []
    for name,left,right in [('arrival',begin+1,pan+1), ('pan',pan+1,taps[0]+1),
                            ('beforeQ',begin+1,taps[0]+1), ('throughQ',begin+1,taps[0]+8),
                            ('entire',begin+1,end)]:
        ms = [float(frames[i]['ms']) for i in range(left,right)]
        captures = [e for e in events if e['event']=='renderBegin' and left-1<=int(e['frame'])<right-1]
        sections.append(dict(run=run,segment=name,start=left,last=right-1,**stats(ms),
                             peakFrame=left+ms.index(max(ms)),portalRenders=len(captures)))
    stages = []
    for idx,frame,elapsed in re.findall(r'^\[V25School\] stage=(\d+) frame=(\d+) ms=([\d.]+)',log,re.M):
        idx, frame = int(idx), int(frame)
        stages.append(dict(run=run,stage=idx,frame=frame,ms=float(elapsed),
                           nextInterval=float(frames[frame+1]['ms'])))
    assert [s['stage'] for s in stages] == (list(range(6)) if study else [5]), stages
    assert stages[-1]['frame'] == int(actions[0]['frame'])
    if study:
        assert begin <= stages[0]['frame'] < stages[4]['frame'] < taps[0]
        assert all(a['frame']<b['frame'] for a,b in zip(stages,stages[1:]))
    return actions,sections,stages


def image_checks(evidence):
    import cv2
    import numpy as np
    cv2.setNumThreads(1)
    rows = []
    labels = {}
    for mode in ('control', 'study'):
        log = (evidence/'shots'/mode/'run.log').read_text()
        labels[mode] = dict(re.findall(r"\[Tour\] probe hud(\w+) room=[^\n]*? hint='(.*?)' toast=", log, re.S))
    assert list(labels['control']) == POSES[1:] and labels['control'] == labels['study'], labels
    for name in SHOTS:
        left,right = [cv2.imread(str(evidence/'shots'/mode/(name+'.png'))) for mode in ('control','study')]
        assert left.shape == right.shape == (1080,1920,3)
        diff = cv2.absdiff(left,right).max(axis=2)
        for region,data in [('full',diff),('hud',diff[740:1080,:])]:
            rows.append(dict(shot=name, region=region, sameHints=True, meanAbs=float(np.mean(data)),
                             over8=int((data>8).sum()), peak=int(data.max())))
    return rows


def analyze(src,dst,pictures):
    records = [check(src/name) for name in ORDER if pictures or name.startswith('time/')]
    actions = sum((r[0] for r in records if r),[])
    sections = sum((r[1] for r in records if r),[])
    stages = sum((r[2] for r in records if r),[])
    dst.mkdir(parents=True)
    save(dst/'actions.csv',actions)
    save(dst/'sections.csv',sections)
    save(dst/'stages.csv',stages)
    if pictures:
        save(dst/'images.csv', image_checks(src))
    for mode in ('control','study'):
        def report(records,col):
            values = [round(float(row[col]),4)
                      for row in records if row['run'].startswith(mode)]
            print(mode,col,values,'median',st.median(values))
        for seq in [1,2,3,4,5,6,9]:
            print('step',seq)
            items=[r for r in actions if r['seq']==seq]
            for col in (['inputPeak','afterPeak','logicMs','checkMs','buildMs','cameraMs','toEndMs'] if seq==1 else ['inputPeak']):
                report(items,col)
        for segment in ['beforeQ','throughQ','entire']:
            print(segment)
            for col in ['peak','over25','over33','p95','seconds']:
                report([r for r in sections if r['segment']==segment],col)
        for i in range(0 if mode=='study' else 5,6):
            print('stage',i)
            report([r for r in stages if r['stage']==i],'ms')


if __name__ == '__main__':
    ap=argparse.ArgumentParser()
    ap.add_argument('evidence',type=Path)
    ap.add_argument('out',type=Path)
    ap.add_argument('--time-only',action='store_true')
    args=ap.parse_args()
    analyze(args.evidence,args.out,not args.time_only)
