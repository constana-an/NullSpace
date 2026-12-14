"""Full frame count and fixed-colour obstruction test identical to V22, plus a contact sheet."""
import sys,runpy,json,csv,re
from pathlib import Path
import numpy as np
import cv2
root=Path(sys.argv[1]).resolve()
sys.argv=['preview.py',str(root)]
encode=runpy.run_path(str(Path(__file__).parents[1]/'Visual22/preview.py'))['encode']
sheet=[]
for side in ('base','study'):
    d=root/side
    assert (d/'result').read_text()=='0 True'
    encode(d,'raw')
    log=(d/'run.log').read_text()
    event=re.search(r'\[Playtest\] level_complete level=Level_C3_F3_Origami (.*)',log)[1]
    print(side,event)
    if side=='base':ref=event
    else:assert event==ref
    data=[]
    for i,f in enumerate(sorted((d/'raw').glob('frame_*.jpg'))):
        pix=cv2.imread(str(f))
        assert pix.shape==(1080,1920,3)
        area=pix[130:-130]
        tan=cv2.countNonZero(cv2.inRange(area,(152,192,210),(166,206,224)))/np.prod(area.shape[:2])
        data.append((i,round(i/30,4),round(float(tan),6),round(float(cv2.meanStdDev(area)[1].mean()),3)))
    with (d/'coverage.csv').open('x',newline='') as wr:
        csv.writer(wr).writerows([['frame','seconds','tanRatio','stdDevBGR']]+data)
    print('over 90%', [a for a in data if a[2]>=.90], 'max',max(data,key=lambda a:a[2]))
    if side=='base':
        idx=[i for i,t,v,std in data if v>=.90]
        assert idx
        picks=[min(idx)-14,min(idx),sum(idx)//len(idx),max(idx),max(idx)+10,max(idx)+30]
    sheet.append([cv2.resize(cv2.imread(str(d/'raw'/f'frame_{i:06d}.jpg')),(480,270),interpolation=cv2.INTER_AREA) for i in picks])
    print('compare',picks)
with (root/'compare.jpg').open('xb') as wr:
    wr.write(cv2.imencode('.jpg',np.vstack([np.hstack(pair) for pair in zip(*sheet)]),[cv2.IMWRITE_JPEG_QUALITY,95])[1].tobytes())
