#!/usr/bin/env python3
"""Distinguish true action contacts from pose/room-only changes. No listener inference."""
from pathlib import Path
import csv,sys,hashlib
a,b=map(Path,sys.argv[1:3])
def get(root):
    with (root/'p3p-native-sound.tsv').open() as f:return list(csv.DictReader(f,delimiter='\t'))
x,y=get(a),get(b)
def read(rows,cat,k=None,clip=None):
    return [r for r in rows if r['category']==cat and (k is None or r['window']==k) and (clip is None or r['clip']==clip)]
def times(rows):return [float(r['seconds']) for r in rows]
def action(rows,k,clip): return read(rows,'action',k,clip)
def phase(rows,k):return read(rows,'proof',None,k)
def sig(rows):return [(r['window'],r['seconds'],r['clip'],r['cause']) for r in rows]
paper='p3y-fold';transport='p3z-transport';mount='p3z-mount'
old_moves=[r for r in read(y,'action',paper) if r['clip'] in ('paper_fold','paper_unfold')]
new_moves=[r for r in read(x,'action',paper) if r['clip'] in ('paper_fold','paper_unfold')]
assert [r['clip'] for r in old_moves]==[r['clip'] for r in new_moves]==['paper_fold','paper_unfold','paper_fold']
assert times(old_moves)==times(new_moves)
settled=action(x,paper,'wood_seat')
committed=read(x,'proof',paper,'fold-seat')
assert len(settled)==len(committed)==1 and not action(y,paper,'wood_seat') and times(settled)==times(committed)
dt=times(settled)[0]-times(new_moves)[-1]
assert .62<=dt<=.82 and len(phase(x,'fold-seat'))==2,(dt,len(phase(x,'fold-seat')),settled)
print(f'PASS: Q08 ordinary F/flat/E motion timings unchanged; true paper contact only at physical support (+{dt:.3f}s), wrong and interrupted paths stay unconfirmed.')
assert len(action(y,transport,'press_run'))==len(action(x,transport,'press_run'))==1 and times(action(y,transport,'press_run'))==times(action(x,transport,'press_run'))
assert len(action(y,mount,'press_run'))==1 and not action(x,mount,'press_run')
assert len(action(y,mount,'cargo_arrive'))==1 and not action(x,mount,'cargo_arrive')
seat=action(x,mount,'sample_seat')
assert len(seat)==1 and times(seat)==times(action(y,mount,'cargo_arrive'))
assert times(seat)==times(read(x,'proof',mount,'mount')) and len(phase(x,'mount'))==1 and len(phase(x,'receive'))==1
assert len(phase(x,'drive'))==2 and len(phase(x,'slide'))==2
assert len(phase(x,'cut-press'))==len(phase(x,'cut-fold'))==1
assert len(read(x,'stop',clip='press_run'))==len(read(x,'stop',clip='paper_fold'))==1
print(f'PASS: Q09 sole true source drive and receiver commit; hand mount made one real seat at unchanged shutter release {times(seat)[0]:.3f}s, not another press or arrival.')
old_pair=[r for r in read(y,'action',clip='latch_held') if r['cause']=='actual paired return']
new_pair=phase(x,'silent-passage')
assert len(old_pair)==len(new_pair)>=72 and times(old_pair)==times(new_pair)
assert not any(r['cause']=='actual paired return' for r in read(x,'action'))
assert sig([r for r in read(y,'action',clip='latch_held') if r['cause']!='actual paired return'])==sig(read(x,'action',clip='latch_held'))
for k in ('assembly','p4e-return','door'):
    assert sig(action(x,k,'threshold_held')+action(x,k,'threshold_open'))==sig(action(y,k,'threshold_held')+action(y,k,'threshold_open'))
assert len(action(x,'assembly','threshold_held'))==1
whole=[r for r in read(x,'action') if r['cause'].startswith(('true workshop door','physical hinge finished'))]
assert len(whole)>=2 and sig(whole)==sig([r for r in read(y,'action') if r['cause'].startswith(('true workshop door','physical hinge finished'))])
print(f'PASS: Q07–Q10 and outer workroom: {len(old_pair)} synthetic paired-route cues removed across this native suite, all passages retained. True gate, real hinge, original starting latch retained.')
for k in ('opening','pair','p3w-court','p3y-fold','p3z-transport','p3z-mount','p3z-room','assembly','p4h-rhythm'):
    assert sig(read(x,'foot',k))==sig(read(y,'foot',k)),k
assert (a/'p4u-live-mix.csv').read_bytes()==(b/'p4u-live-mix.csv').read_bytes()
assert (a/'p4v-actual-action-proof.txt').read_text().count('PASS:')>=27
print('PASS: exact early Q05/Q06 envelope and real late grounded foot events unchanged; true failed/reopened action guards exercised on the same route.')
