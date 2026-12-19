from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
p,out=map(Path,sys.argv[1:])
r=Image.new('RGB',(1550,1070),'#272921');d=ImageDraw.Draw(r)
ft='/System/Library/Fonts/STHeiti Medium.ttc'
def t(x,y,s,n=23):d.text((x,y),s,font=ImageFont.truetype(ft,n),fill='#ead9b6')
t(32,22,'北馆·正走时，在同一扇窗回看原灯',38)
t(32,79,'Mac 实机，两个普通正向站位。新折面只反射真实场景，原下层窗仍反射原模型小梁。',22)
for i,k in enumerate(("mid","late")):
 y=140+461*i
 for x,label,v in ((34,'P4K 原窗','before'),(790,'P4L 折面','after')):
    t(x,y-22,label,18)
    m=Image.open(p/f'p4l-{k}-{v}.jpg').convert('RGB');assert m.size==(900,506)
    r.paste(m.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 t(34,y+415,'由原蓝梁走向落脚点、仍朝前看' if not i else '走到原落脚平台，方向没有变',23)
r.save(out,quality=93,subsampling=0,optimize=True)
