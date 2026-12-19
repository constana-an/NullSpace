from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
old,new,out=map(Path,sys.argv[1:])
def font(n): return ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n)
im=Image.new('RGB',(1560,1512),(32,34,32))
d=ImageDraw.Draw(im)
d.text((35,26),'纸上的窗  /  P3X 与 P3Y 实机同机位',font=font(40),fill='#e9d6b1')
d.text((36,82),'同一张纸、同一条红折线、同一条路。新切口随纸折起，不是贴在相机前的窗。',font=font(25),fill='#b8b7aa')
d.text((35,126),'P3X  旧折纸房',font=font(24),fill='#e5d2a7')
d.text((797,126),'P3Y  纸上的窗',font=font(24),fill='#e5d2a7')
for i,(idx,cap) in enumerate([
    ('01','平纸先露出切口，原有红折线仍在同一张卡纸上。'),
    ('04','跨上折纸地板后侧身回看，切口正好框住外面那张晾起的纸。'),
    ('05','不换镜头，从同一条路偏一步，近纸边、晾纸和后院有真实视差。')
]):
    y=161+438*i
    for base,x in ((old,35),(new,797)):
        f=list(base.glob('p3y-'+idx+'-*.jpg'));assert len(f)==1,(idx,f)
        a=Image.open(f[0]).convert('RGB').resize((728,409),Image.Resampling.LANCZOS)
        im.paste(a,(x,y))
    d.text((35,y+411),cap,font=font(18),fill='#d6d0c1')
im.save(out,quality=93,subsampling=0,optimize=True)
