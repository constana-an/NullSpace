#!/usr/bin/env python3
"""Check audible event order and native envelope independent of any listener or speaker."""
import csv,sys,math
from pathlib import Path
from statistics import median
q,old=map(Path,sys.argv[1:3])
def read(p,delim=','):
    with p.open() as f:return list(csv.DictReader(f,delimiter=delim))
a=read(q/'p3p-native-sound.tsv','\t');b=read(old/'p3p-native-sound.tsv','\t')
envelope=read(q/'p4u-live-mix.csv')
def f(a,k):
    return float(a[k])
def events(rows,key,c):
    return [r for r in rows if r['window']==key and r['clip']==c and r['category']=='action']
def stamp(rows,key,c):
    return [f(x,'seconds') for x in events(rows,key,c)]
k='pair'
before=stamp(b,k,'glass_lock');after=stamp(a,k,'glass_lock')
fits0=stamp(b,k,'glass_fit');fits1=stamp(a,k,'glass_fit')
assert len(before)==len(after)==1 and len(fits0)==len(fits1)==3 and fits0==fits1
gap=after[0]-fits1[-1]
assert abs(before[0]-fits0[-1])<.00001 and .108<=gap<=.190,(before,after,fits1)
print(f'PASS: original three actual insertions same timestamps; final physical seat +{gap:.3f}s vs previously simultaneous. No second joint.')
oldpins=stamp(b,k,'pin_drop');pins=stamp(a,k,'pin_drop');oldturn=stamp(b,k,'dial_travel')
turn=stamp(a,k,'dial_travel')
assert oldpins==pins and oldturn==turn and len(pins)==len(turn)==2 and pins[0]==pins[1] and min(pins)>max(turn)
assert all(f(x,'pitch')>1.20 and f(x,'gain')<.60 for x in events(a,k,'dial_travel'))
print(f'PASS: both true pin clicks on unchanged support tick {pins[0]:.3f}s; only the older dial tail is shorter and lower.')
pair=[v for v in envelope if v['window']==k]
def region(rows,cond,za,zb):
    return [r for r in rows if r['condition']==cond and za<=f(r,'z')<=zb]
ramp=region(pair,'ramp',44.48,45.81)
assert len(ramp)>10 and any(.38<f(r,'aperture')<.62 and f(r,'glass')>.032 and f(r,'optical')>.035 for r in ramp),len(ramp)
old_phase=[v for v in pair if 41.65<=f(v,'z')<=42.4]
new_phase=[v for v in pair if 46.4<=f(v,'z')<=48.18]
assert max(f(r,'glass') for r in old_phase)>.073 and max(f(r,'optical') for r in new_phase)>.079
depth=min(f(r,'depth') for r in ramp)
print(f'PASS: actual same-body ramp naturally carries overlapping glass/court beds; center total scale {depth:.3f}, no discrete switch at the old trigger.')
span=region(pair,'supported-shadow',54.2,57.3)
assert len(span)>10 and min(f(r,'depth') for r in span)<.40 and median(f(r,'optical') for r in span)<.055
assert max(f(r,'optical') for r in pair if f(r,'z')>61.9)>.094
assert not any(r['condition']=='supported-shadow' and f(r,'frame_time')<min(pins) for r in pair)
def feet(rows):
    # The separate guard run performs many extra genuine steps before entering
    # the pair film. Round-robin sample index then changes; support and timing don't.
    mask_variant='--guard' in sys.argv[3:]
    return [(r['clip'].rstrip('1234') if mask_variant else r['clip'],r['seconds'],r['cause'])
             for r in rows if r['window']==k and r['category']=='foot']
assert feet(a)==feet(b)
print(f'PASS: live actual bridge bed valley median {median(f(r,"optical") for r in span):.4f}, room returned on far bank. All actual Q05–Q06 foot cue identities and timings unchanged.')
if '--guard' in sys.argv[3:]:
    assert len(events(a,'p4u-guard','glass_lock'))==1
    assert (q/'p4u-guard-proof.txt').read_text().count('PASS:')==3 and (q/'p4u-reverse-proof.txt').read_text().startswith('PASS:')
    rows=[r for r in envelope if r['window']=='p4u-reverse']
    mid=region(rows,'ramp',44.52,45.70)
    assert len(mid)>22 and any((f(v,'z')-f(u,'z'))>.025 for u,v in zip(mid,mid[1:])) and any((f(v,'z')-f(u,'z'))<-.025 for u,v in zip(mid,mid[1:]))
    assert min(f(x,'depth') for x in region(rows,'supported-shadow',54.2,57.3))<.40
    assert not any(r['category']=='action' for r in a if r['window']=='p4u-reverse')
    print('PASS: wrong withdrawal and safe reload canceled the pending sound; reverse and re-cross used the actual same mix geometry and emitted no extra action cue.')
