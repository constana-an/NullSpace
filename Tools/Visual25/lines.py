"""Measure the same two angular strips as V15, keeping the centre of the lens fixed.
Native pixels for motion and contrast, and a common 1080-high presentation for comparison."""
from pathlib import Path
import sys,csv,json,importlib.util
import cv2
import numpy as np
spec=importlib.util.spec_from_file_location('m',Path(__file__).parents[1]/'BuildTour/measure-detail.py')
m=importlib.util.module_from_spec(spec)
spec.loader.exec_module(m)
cv2.setNumThreads(1)
root=Path(sys.argv[1])
rows=[]
for arg in sys.argv[2:]:
    d=root/arg
    cfg=json.loads((d/'validated.json').read_text())
    w,h=map(int,cfg['screen'].split('x'))
    ratio=h/1080
    def raw(p):
        im=cv2.imread(str(p),cv2.IMREAD_GRAYSCALE)
        assert im.shape==(h,w),im.shape
        return im
    seq=sorted((d/'raw').glob('frame_*.jpg'))
    assert len(seq)==cfg['frames']
    def pos(x,y):return (x-959.5)*ratio+(w-1)/2,(y-539.5)*ratio+(h-1)/2
    def rect(box):return tuple(round(x) for x in (*pos(*box[:2]),*pos(*box[2:])))
    m.read=raw
    a,b=m.locate(d,seq,rect((742,350,1220,747)))
    for mode in ['pixels','common']:
        def get(i):
            img=raw(seq[i])
            if mode=='pixels' or h==1080:return img
            shrunk=cv2.resize(img,(round(w/ratio),1080),interpolation=cv2.INTER_AREA)
            margin=(1920-shrunk.shape[1])//2
            return cv2.copyMakeBorder(shrunk,0,0,margin,margin,cv2.BORDER_CONSTANT)
        def warp(x,y,ang):
            if mode=='common':return m.warp(x,y,0,ang)
            return pos(*m.warp((x-(w-1)/2)/ratio+959.5,(y-(h-1)/2)/ratio+539.5,0,ang))
        regions=[(855,499,868,563),(1128,639,1141,703)]
        if mode=='pixels':regions=list(map(rect,regions))
        prev,cur=get(a),get(a+1)
        sums=[]
        for i in range(a+1,b):
            nex=get(i+1)
            parts=[]
            for l,t,r,u in regions:
                x0,y0=map(round,warp(l,t,.06*(2+i-a)))
                y,x=np.mgrid[y0:y0+u-t,x0:x0+r-l].astype('f')
                center=cur[y0:y0+u-t,x0:x0+r-l].astype(np.int16)
                def diff(im,angle):return center-cv2.remap(im,*warp(x,y,angle),cv2.INTER_LINEAR)
                parts.append(np.stack([diff(prev,-.06),diff(nex,.06),center]))
            j,k,c=np.concatenate([p.reshape(3,-1) for p in parts],axis=1)
            v=[np.abs(k).mean(),(np.abs(k)>30).mean(),(((j>20)&(k>20))|((j< -20)&(k< -20))).mean(),(c<115).mean(),c.std()]
            sums.append(v)
            rows.append([arg,mode,i,*v])
            prev,cur=cur,nex
        print(arg,mode,a,b,len(sums),np.mean(sums,axis=0),flush=True)
with (root/'pan.csv').open('x',newline='') as wr:
    csv.writer(wr).writerows([['profile','mode','frame','mean_abs_delta','over_30_rate','isolated_20_rate','ink','contrast']]+rows)
