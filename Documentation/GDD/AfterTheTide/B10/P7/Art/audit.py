"""Check the camera, waterline, gate, paused/relaunched states and duplicate completion."""
import sys,csv,math
from pathlib import Path
from PIL import Image
import numpy as np
root=Path(sys.argv[1]);qa=root/'QA'
def table(n):
    return list(csv.DictReader((qa/(n+'.csv')).open()))
def img(n):
    im=Image.open(root/'Views'/(n+'.jpg'))
    assert im.size==(1600,900)
    x=np.asarray(im,dtype=np.float32)
    assert x.std()>6 and not ((x[:,:,0]>237)&(x[:,:,1]<27)&(x[:,:,2]>235)).mean()>.002,n
    return x
def fmt(x):return f'{float(x):.3f}'
stills=table('stills')
for r in stills:img(r['frame'])
print('PASS',len(stills),'1600 x 900 views')
def inspect(rows):
    start=rows[0]
    for r in rows:
        t=float(r['seconds'])
        y=-7-12.7*min(1,t/12)-12.3*max(t-12,0)/20
        assert abs(float(r['seaY'])-y)<.012,r
        assert abs(float(r['boatY'])-max(-19.67,y+.03))<.012,r
        if t>=12:assert r['cables']=='True',r
        for k in ['eyeX','eyeY','eyeZ','pitch','yaw','fov']:assert abs(float(r[k])-float(start[k]))<.009,(k,r)
        assert r['street']==str(t==32) and r['gate']==str(t<32),r
    print('PASS stationary platform / height profile / street lock, frames',len(rows))
inspect([r for r in stills if r['frame'].startswith('T') and r['frame'][1:].isdigit()])
film=table('film')
assert len(film)==640
for i,r in enumerate(film):assert abs(float(r['seconds'])-.05*i)<.002,(i,r)
inspect(film)
lens=table('lens')
assert len(lens)==len(film)
assert all(x['seconds']==y['seconds'] and x['seaY']==y['seaY'] for x,y in zip(lens,film))
inspect(lens)
for key in ['T00','T12','T32']:
 r=next(row for row in stills if row['frame']==key)
 print(key,'sea',r['seaY'],'boat',r['boatY'],'dry road',r['street'])
diff=abs(img('Original')-img('Noon'))
print('Cafe RGB mean absolute difference (8-bit)',float(diff.mean()))
assert diff.mean()<4
logs=(qa/'Player.log').read_text()
for mode in 'stills film exit1 exit12 exit31 dry continue return end tour'.split():
 assert 'ATT_P7_PASS '+mode+' ' in logs,mode
assert 'falls=0' in logs and 'falls=1' not in logs
print('PASS resumes at 1/12/31 seconds, dry landing, last door, end, replay and visit')

