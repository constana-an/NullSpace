"""Encode matched, full-frame 30fps native player recordings. The recorder contains no game audio."""
import argparse,subprocess
from pathlib import Path
import numpy as np
from PIL import Image,ImageDraw,ImageFont

cli=argparse.ArgumentParser()
cli.add_argument('before',type=Path)
cli.add_argument('after',type=Path)
cli.add_argument('output',type=Path)
cli.add_argument('--label',default="R5 · 城塔早现")
p=cli.parse_args()
begin,end='01-walk-entry.png','14-walk-look-back.png'

def key(path):
    with Image.open(path) as im:
        x=np.asarray(im.convert("L").resize((80,45),Image.Resampling.BILINEAR),dtype=np.float32)
    return (x-x.mean())/(x.std()+3)

def select(folder):
    frames=sorted((folder/'video').glob('frame_*.jpg'))
    assert len(frames)>550
    first=key(folder/begin); last=key(folder/end)
    def locate(pattern,span):
        def score(i):return np.mean((key(frames[i])-pattern)**2)
        idx=min(span,key=score)
        return idx,float(score(idx))
    i,di=locate(first,range(115,310)); j,dj=locate(last,range(len(frames)-85,len(frames)))
    assert max(di,dj)<.009 and 390<j-i<550,(folder,i,j,di,dj)
    s=max(0,i-2)
    # Keep the whole final settle; start and end are picked by matching each capture to its own native shots.
    print(folder.name,'range',s,len(frames)-1,'markers',i,j,'loss',round(di,6),round(dj,6))
    return frames[s:]
f,g=map(select,(p.before,p.after))
assert abs(len(f)-len(g))<=12,(len(f),len(g))
size=(1320,432); w,h=640,360
font=ImageFont.truetype("/System/Library/Fonts/Supplemental/Songti.ttc",22)
small=ImageFont.truetype("/System/Library/Fonts/Supplemental/Songti.ttc",17)
banner=Image.new("RGB",size,"#141f27"); d=ImageDraw.Draw(banner)
d.text((14,10),'原版 · 玩家视角',font=font,fill="#e7e6e0")
d.text((666,10),p.label,font=font,fill="#dec49c")
d.text((14,408),'同一起点、同一玩家控制器和走位；视线由测试脚本转动。固定帧率无声证据，不用来衡量游戏性能。',font=small,fill="#b4c3cc")
p.output.parent.mkdir(parents=True,exist_ok=True)
params=['ffmpeg','-y','-v','error','-f','rawvideo','-pix_fmt','rgb24','-s',f'{size[0]}x{size[1]}','-r','30','-i','-',
        '-an','-c:v','libx264','-preset','fast','-crf','20','-pix_fmt','yuv420p','-movflags','+faststart',str(p.output)]
with subprocess.Popen(params,stdin=subprocess.PIPE) as enc:
    for i in range(max(len(f),len(g))):
        img=banner.copy()
        for x,seq in zip((14,666),(f,g)):
            with Image.open(seq[min(i,len(seq)-1)]) as frame:
                assert frame.size==(1280,720)
                img.paste(frame.convert('RGB').resize((w,h),Image.Resampling.BILINEAR),(x,38))
        enc.stdin.write(img.tobytes())
    enc.stdin.close(); assert enc.wait()==0
assert p.output.stat().st_size>100000
