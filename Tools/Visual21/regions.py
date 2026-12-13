"""Fixed 1080p samples of the school floor, label and cabinet. Encoded RGB, no HDR claim."""
from pathlib import Path
import sys

import cv2
import numpy as np

from archive import save

cv2.setNumThreads(1)
REGIONS = [
    ('passage','floor',780,810,920,915),
    ('passage','dado',1240,565,1380,620),
    ('corridor','401',866,230,1053,342),
    ('corridor','foot',545,820,690,835),
    ('corridor','cabinet',1460,887,1710,920)
]


def read(src, dst):
    rows=[]
    for key in ['base','study']:
        for name,label,x,y,right,bottom in REGIONS:
            full=cv2.imread(str(src/'shots'/key/(name+'.png')))
            assert full.shape==(1080,1920,3), name
            roi=full[y:bottom,x:right]
            luma=np.sum(roi*np.array([.0722,.7152,.2126]),axis=2)
            low,high=np.percentile(luma,[5,90])
            rows.append(dict(version=key,shot=name,region=label,x=x,y=y,rightExclusive=right,bottomExclusive=bottom,
                             mean=round(luma.mean(),3),p05=round(low,3),p90=round(high,3),span=round(high-low,3)))
    save(dst,rows)


if __name__=='__main__':
    read(Path(sys.argv[1]),Path(sys.argv[2]))
