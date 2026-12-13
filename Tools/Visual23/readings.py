"""V16 r2 reference masks, H1 signs and per-frame reveal checks. Never play old clips."""
from pathlib import Path
import re
import sys

import cv2
import numpy as np

from analyze import V16, read, write, log


def rgb(p):
    a=cv2.imread(str(p),cv2.IMREAD_COLOR)
    assert a is not None and a.shape==(1080,1920,3),p
    return a[:,:,::-1].astype('f')


def codes(im,gain):
    a=im/255.
    a=np.where(a<=.04045,a/12.92,((a+.055)/1.055)**2.4)*gain
    l=a@np.array([.2126,.7152,.0722],dtype='f')
    return 255.*np.where(l<=.0031308,12.92*l,1.055*l**(1/2.4)-.055)


def masks():
    # Original V16 brass mask stays anchored to the pre-r2 still, even for this pair.
    ref=rgb(V16/'base-clear/return.png')
    y,x=np.ogrid[:1080,:1920]
    def box(l,t,r,b):return (x>=l)&(y>=t)&(x<r)&(y<b)
    d=np.minimum(x,1919-x)-(733-.889*(y-670))
    band=(y>=700)&(y<1000)
    brass=(ref[:,:,0]-ref[:,:,2]>9)&(ref[:,:,0]>65)&(d>8)&(d<165)&band
    return {
        'return':dict(edge=band&(d>=4)&(d<14),brass=brass,pit=band&(d<-60)&(d>-160),
                      seam=box(933,700,950,984),paving=box(814,736,868,876),
                      jamb=box(844,384,889,518)|box(1031,384,1076,518),
                      crypt=box(64,370,100,515)|box(252,370,291,515),wall=box(1200,405,1500,506),
                      southPlate=box(931,297,989,328),moonPlate=box(136,297,190,328)),
        'vault':dict(sky=box(540,64,1380,336)),
        'bridge':dict(island=box(740,436,1180,480),side=box(208,600,400,800))
    }


def fixed(base,candidate,out,legacy=False):
    regions=masks()
    samples=[]
    compare=[]
    if not legacy:
        for d in [base,candidate]:
            raw=log(d)
            assert 'to=day via=Socket_H1_S' in raw and '[Record]' not in raw
            assert 'probe return room=(0.00, 0.91, -5.80) grounded=True' in raw
            assert 'probe day-return room=(0.00, 0.91, -5.80) grounded=True' in raw
            assert len(list(d.glob('*.png')))==19
        if candidate.name=='plate':
            line=re.search(r'\[V23\] H1 plaque renderers=(\d+)',raw)
            assert line and int(line[1])>=2, 'No active H1 plaque sample'
    for p in sorted(base.glob('*.png')):
        a,b=rgb(p),rgb(candidate/p.name)
        diff=np.abs(a-b)
        compare.append(dict(shot=p.stem,meanRGB=round(float(diff.mean()),5),p99=round(float(np.percentile(diff,99)),2),
                            max=int(diff.max()),above5=int((diff.max(axis=2)>5).sum())))
        for region,mask in regions.get(p.stem.removeprefix('day-'),{}).items():
            for gain in (1.,.35):
                v,w=(codes(im[mask],gain) for im in [a,b])
                def spread(x):return round(float(np.ptp(np.percentile(x,[5,95]))),2)
                samples.append(dict(view=p.stem,region=region,gain=gain,n=v.size,
                                    before=round(float(np.median(v)),2),after=round(float(np.median(w)),2),
                                    beforeSpan=spread(v),afterSpan=spread(w),meanAbs=round(float(np.mean(abs(w-v))),4)))
    write(out/'regions.csv',samples)
    write(out/'frames.csv',compare)
    for s in samples:
        if s['region'].endswith('Plate'):
            print(s['view'],s['region'],s['gain'],s['before'],s['after'],s['beforeSpan'],s['afterSpan'])
    if legacy:
        mapped={(s['view'],s['region'],s['gain']):s for s in samples}
        old=read(V16/'regions.csv')
        for r in old:
            s=mapped[(r['view'],r['region'],float(r['gain']))]
            assert s['n']==int(r['n']) and all(s[k]==float(r[k]) for k in ['before','after']),r
        print('matched V16 regions',len(old))


def check_flash(rows,start):
    assert start>=28 and len(rows)>=start+294
    series=np.array([float(r['topMean']) for r in rows])
    result=[]
    for phase,l,h in [('approach',start-28,start),('reveal',start,start+294)]:
        y=series[l:h]
        result.append(dict(phase=phase,n=len(y),start=l,end=h-1,peak=round(float(y.max()),3),
                           maxJump=round(float(abs(np.diff(y)).max()),2),bright=int((y>135).sum())))
    return result


def inspect_film(d,out):
    raw=log(d)
    assert 'dome_reveal_done level=Level_C5_Monument after=9.8' in raw and 'to=day via=' not in raw
    assert 'at 30 fps (fixed step), quality 95' in raw
    t=float(re.search(r'input force move=0 reason=cinematic_dome.*? t=([\d.]+)',raw)[1])
    start=round(t*30)
    paths=sorted((d/'movie').glob('frame_*.jpg'))
    assert len(paths)==int(re.search(r'\[Record\] (\d+) frame',raw)[1])
    rows=[]
    for i,p in enumerate(paths):
        assert p.name==f'frame_{i:06d}.jpg'
        image=cv2.imread(str(p),cv2.IMREAD_REDUCED_GRAYSCALE_8)
        assert image.shape==(135,240),p
        h=image[6:88,12:228]
        rows.append(dict(frame=i,fromLock=round((i-start)/30,3),topMean=round(float(h.mean()),3),
                         fractionOver160=round(float((h>160).mean()),5),reveal=int(start<=i<start+294)))
    write(out/(d.name+'-luma.csv'),rows)
    return [dict(run=d.name,**r) for r in check_flash(rows,start)]


if __name__=='__main__':
    cv2.setNumThreads(1)
    d,out=map(Path,sys.argv[1:3])
    out.mkdir(parents=True,exist_ok=True)
    mode=sys.argv[3]
    if mode=='legacy':
        fixed(V16/'base-clear',V16/'r2-clear',out,legacy=True)
        rows=read(V16/'r2-luma.csv')
        lock=next(int(r['frame']) for r in rows if r['reveal']=='1')
        vals=check_flash(rows,lock)
        assert vals[1]['maxJump']==5.90 and all(not r['bright'] for r in vals)
        write(out/'r2-flash.csv',vals)
        print(vals)
    elif mode in ('plate','study'):
        fixed(d/'views/base',d/'views'/mode,out)
    elif mode=='film':
        rows=[r for k in ('base','plate') for r in inspect_film(d/'film'/k,out)]
        write(out/'flash.csv',rows)
        print(rows)
        if any(r['bright'] for r in rows):sys.exit('Flash check failed. Do not publish playback.')
    else:raise ValueError(mode)
