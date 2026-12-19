from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
d,o=map(Path,sys.argv[1:])
rows=[
 ('保留第一眼的尺度','同一台沿位置、同一镜头。先看下层地面和原椅子，别让新叠缝抢走这一拍。','p4h-old-edge-before.jpg','p4h-old-edge-after.jpg','P4G 原图纸','P4H 新叠缝'),
 ('从第一拍走到第二拍','同一趟无剪辑的原地面走法，在真正旧图纸上过叠缝，近几步后回头看原桌灯。','p4h-transition-late-ordinary-step.jpg','p4h-beat-2-the-original-desk-and-lamp.jpg','P4H 中间在走','P4H 第二拍回望'),
]
out=Image.new('RGB',(1552,153+len(rows)*465), '#282822');pen=ImageDraw.Draw(out)
def t(x,y,s,n=20,c='#ead9b4'):
 pen.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
t(32,24,'回头前的几步 / P4H   同一段走法里的两拍',39)
t(32,79,'Mac 实机。第一组是同站位对照，第二组是同一次真实走路中的两个不同位置。',23)
for i,(title,detail,l,r,lt,rt) in enumerate(rows):
 y=145+465*i
 for x,pic,tag in ((33,l,lt),(790,r,rt)):
  im=Image.open(d/pic).convert('RGB');assert im.size==(900,506),(pic,im.size)
  t(x,y-24,tag,19);out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 t(33,y+413,title,21);t(233,y+416,detail,18)
out.save(o,quality=94,subsampling=0,optimize=True)
