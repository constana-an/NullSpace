"""Compare native 30fps captures of the same physical walk. No soundtrack or color grades."""
import argparse,subprocess
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFont

a=argparse.ArgumentParser()
a.add_argument('before',type=Path)
a.add_argument('after',type=Path)
a.add_argument('output',type=Path)
p=a.parse_args()
anchors=('01-north-bridge','02-cutting-away-the-wall','03-bridge-from-first-flight',
         '04-still-the-same-bell','05-bridge-from-roof','06-sunset')
def key(path):
    with Image.open(path) as im:
        v=np.asarray(im.convert("L").resize((80,45),Image.Resampling.BILINEAR),dtype=np.float32)
    return (v-v.mean())/(v.std()+3)
def select(folder):
    seq=sorted((folder/'video').glob('frame_*.jpg'));assert len(seq)>770
    X=np.stack([key(path) for path in seq])
    matches=[]
    for name in anchors:
        loss=np.mean((X-key(folder/(name+'.png')))**2,axis=(1,2))
        if matches:loss[:matches[-1]+10]=1.
        idx=int(np.argmin(loss))
        if loss[idx]>.009:raise RuntimeError((name,idx,float(loss[idx])))
        matches.append(idx)
    print(folder.name,'frames',len(seq),'image anchor frames',matches,flush=True)
    return seq,matches
(b,bs),(c,cs)=map(select,(p.before,p.after))
assert min(bs[0],cs[0])>100
# Compare from the same starting camera. The remaining black intro is never used.
# Align the known physical pose markers to keep the two panes in phase without interpolating screenshots.
pair=[]
B=bs+[len(b)-1]; C=cs+[len(c)-1]
for L,R,l,r in zip(B,B[1:],C,C[1:]):
    frames=max(1,round(((R-L)+(r-l))/2))
    for i in range(frames):
        h=i/frames
        pair.append((b[round(L+h*(R-L))],c[round(l+h*(r-l))]))
pair.append((b[-1],c[-1]))
assert len(pair)>650

big=ImageFont.truetype("/System/Library/Fonts/Supplemental/Songti.ttc",24)
small=ImageFont.truetype("/System/Library/Fonts/Supplemental/Songti.ttc",17)
S=(1320,436); W,H=640,360
board=Image.new("RGB",S,"#141f27");d=ImageDraw.Draw(board)
d.text((14,9),"R6 · 原有立面",font=big,fill="#e9e9e4")
d.text((666,9),"R7 · 里面还能找回那座桥",font=big,fill="#dec49c")
d.text((14,411),"同一路线、真实角色移动；取景由测试脚本转向。按对应站位同步；无声、未调色，不用于衡量帧时间。",font=small,fill="#b5c6d0")
p.output.parent.mkdir(parents=True,exist_ok=True)
cmd=['ffmpeg','-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{S[0]}x{S[1]}',
     '-r','30','-i','-','-an','-c:v','libx264','-preset','fast','-crf','20','-pix_fmt','yuv420p','-movflags','+faststart',str(p.output)]
with subprocess.Popen(cmd,stdin=subprocess.PIPE) as enc:
    for pair_frames in pair:
        frame=board.copy()
        for x,path in zip((14,666),pair_frames):
            with Image.open(path) as im:
                assert im.size==(1280,720)
                frame.paste(im.convert("RGB").resize((W,H),Image.Resampling.BILINEAR),(x,39))
        enc.stdin.write(frame.tobytes())
    enc.stdin.close();assert enc.wait()==0
assert p.output.stat().st_size>100000
