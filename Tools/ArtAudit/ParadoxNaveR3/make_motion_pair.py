from PIL import Image, ImageDraw, ImageFont, ImageOps
import numpy as np, subprocess, sys
from pathlib import Path
o=Path(sys.argv[1])
def key(p):
    with Image.open(p) as img:
        r=np.asarray(img.convert('L').resize((64,36)),dtype=np.float32)/255
    return (r-r.mean())/(r.std()+.01)
def endpoint(files, k, rng):
    i=min(rng,key=lambda i:np.mean((key(files[i])-k)**2))
    loss=float(np.mean((key(files[i])-k)**2))
    assert loss<.006,(i,loss)
    return i,loss
data=[]
for v in ('baseline','sync-m'):
    d=o/'checks'/'native-motion'/v
    files=sorted((d/'video').glob('frame_*.jpg'))
    assert len(files)>190
    start,sd=endpoint(files,key(d/'clip-start.png'),range(20,3*len(files)//4))
    end,ed=endpoint(files,key(d/'motor-sidestep.png'),range(len(files)//2,len(files)))
    print(v,'start frame',start,'distance',round(sd,5),'end frame',end,'distance',round(ed,5))
    assert end-start>90
    data.append(files[start:end+1])
# Both captures use the same input sequence and constant 30 fps engine capture. Align by
# image features to absorb up to 8 capture frames of nondeterministic pauses. Do not interpolate colors.
xa=np.array([key(f)[2:-1,4:-4:2].ravel() for f in data[0]],dtype=np.float32)
xb=np.array([key(f)[2:-1,4:-4:2].ravel() for f in data[1]],dtype=np.float32)
gap=18+abs(len(xa)-len(xb))
# Near-diagonal monotone frame matching. A gap in the source becomes a repeated frame in playback.
dist=np.full((len(xa)+1,len(xb)+1),np.inf)
prev=np.zeros((len(xa)+1,len(xb)+1),dtype=np.uint8)
dist[0,0]=0
for i in range(1,len(xa)+1):
    for j in range(max(1,i-gap),min(len(xb),i+gap)+1):
        opt=(dist[i-1,j-1],dist[i-1,j]+.02,dist[i,j-1]+.02)
        which=int(np.argmin(opt))
        dist[i,j]=opt[which]+float(np.mean((xa[i-1]-xb[j-1])**2))
        prev[i,j]=which
i,j=len(xa),len(xb); pairs=[]
while i*j:
    pairs.append((i-1,j-1))
    c=prev[i,j]
    if c!=2:i-=1
    if c!=1:j-=1
assert i==j==0, (i,j)
pairs.reverse()
n=len(pairs)
print('aligned frames',n,'orig lengths',len(xa),len(xb),'mean square image-feature mismatch',dist[-1,-1]/n)
w,h=1152,374
bg=(18,32,42)
font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',20)
small=ImageFont.truetype('/System/Library/Fonts/STHeiti Light.ttc',16)
out=o/'Sanctuary_R3_Nave_Walk.mp4'
with subprocess.Popen(['ffmpeg','-n','-v','error','-f','rawvideo','-pixel_format','rgb24','-video_size',f'{w}x{h}','-framerate','30','-i','-','-c:v','libx264','-pix_fmt','yuv420p','-crf','21','-preset','fast','-movflags','faststart',str(out)],stdin=subprocess.PIPE) as f:
    for ia,ib in pairs:
        frame=Image.new('RGB',(w,h),bg)
        for x,imagefile in zip([10,580],[data[0][ia],data[1][ib]]):
            with Image.open(imagefile) as image:
                frame.paste(image.convert('RGB').resize((562,316),Image.Resampling.LANCZOS),(x,39))
        d=ImageDraw.Draw(frame)
        d.text((10,10),'改前 · 悖论圣殿 R2',font=font,fill=(226,222,204))
        d.text((580,10),'灰盒 · 侧石与背衬让位',font=font,fill=(127,199,184))
        d.text((10,356),'本机正常走到第一踏步、再侧移 · 原帧按位置对齐（可能重复） · 无调色',font=small,fill=(182,200,206))
        f.stdin.write(frame.tobytes())
    f.stdin.close()
    assert f.wait()==0
assert out.stat().st_size>100000, out
