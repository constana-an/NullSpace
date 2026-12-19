from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
old,new,out=map(Path,sys.argv[1:])
def font(n): return ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n)
im=Image.new('RGB',(1550,1512),(30,32,30));d=ImageDraw.Draw(im)
d.text((35,25),'还挂着的纸  /  P3Y 与 P3Z 实机同机位',font=font(38),fill='#e8d7b0')
d.text((35,82),'红边、卷起的一角和一长一短的夹子，在原模型和进入后的房间里是同一套形状。',font=font(24),fill='#b8b4a5')
d.text((35,124),'P3Y  旧 R09',font=font(23),fill='#e9d4ac')
d.text((797,124),'P3Z  还挂着的纸',font=font(23),fill='#e9d4ac')
for i,(tag,label) in enumerate([
    ('01','0.60 米：工作台上同一只小房间，新增纸页挂在模型壳里面，不在编号外面。'),
    ('04','进门后，窗边先能看到同样的红边和偏斜折角。'),
    ('05','走到另一侧，不需换镜头，能看到夹子和翻起的纸角之间的深度。')
]):
    y=159+438*i
    for p,x in ((old,35),(new,797)):
        f=list(p.glob('p3z-'+tag+'-*.jpg'));assert len(f)==1,(p,tag,f)
        shot=Image.open(f[0]).convert('RGB')
        im.paste(shot.resize((720,405),Image.Resampling.LANCZOS),(x,y))
        if i==0:
            left=x+457;top=y+210
            d.rectangle((left-6,top-6,left+249,top+183),fill='#282924',outline='#d0b991',width=2)
            crop=shot.crop((395,215,527,305)).resize((243,166),Image.Resampling.LANCZOS)
            im.paste(crop,(left,top))
            d.text((left+3,top+166),'同区域局部',font=font(15),fill='#e6dac6')
    d.text((35,y+408),label,font=font(19),fill='#d7d2c3')
im.save(out,quality=94,subsampling=0,optimize=True)
