from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
old,new,out=map(Path,sys.argv[1:])
def font(n):return ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n)
im=Image.new('RGB',(1560,2322),(30,31,28));d=ImageDraw.Draw(im)
d.text((35,24),'沿着图纸走出去  /  P3Z 与 P4A 实机对照',font=font(38),fill='#ead5a5')
d.text((37,76),'先走旧路，再看同一物理位置的前后变化。R09 特别标出了旧图较近的位置。',font=font(23),fill='#b7b4a3')
d.text((35,122),'P3Z  原版',font=font(23),fill='#dfcdaa');d.text((797,122),'P4A  连贯候选',font=font(23),fill='#dfcdaa')
for k,(a,b,c) in enumerate([
 ('p3r-native-empty','p4a-canyon-without-pencil','峡谷：两边的纸和断面分开，蓝铅笔未落位时仍过不去。'),
 ('p3r-native-far-lookback','p4a-canyon-look-back','跨过去回看：真实铅笔接上了两侧的图纸线。'),
 ('p3z-01-the-real-source-room','p3z-01-the-real-source-room','同一小屋。左图旧版更近，右图是原操作位，红边放大区域来自画面本身。'),
 ('p3v-01-drawing-before-the-edge','p3v-01-drawing-before-the-edge','尾声第一步：视线先落到原图纸与三件拓线，椅子不先从桌沿上探出来。'),
 ('p3v-02-straight-edge-and-chair','p3v-02-straight-edge-and-chair','走到桌沿后再露出原椅和低处地面。回头处仍是同一扇门、同一张工作台。')]):
    y=157+k*431
    for q,x,t in ((old,35,a),(new,797,b)):
        shot=Image.open(q/(t+'.jpg')).convert('RGB')
        im.paste(shot.resize((728,409),Image.Resampling.LANCZOS),(x,y))
        if k==2:
            l=x+496;top=y+235
            d.rectangle((l-5,top-5,l+224,top+146),fill='#31342e',outline='#d9bd8e',width=2)
            im.paste(shot.crop((395,209,555,315)).resize((220,143),Image.Resampling.LANCZOS),(l,top))
    d.text((35,y+410),c,font=font(18),fill='#d7cdb9')
im.save(out,quality=93,subsampling=0,optimize=True)
