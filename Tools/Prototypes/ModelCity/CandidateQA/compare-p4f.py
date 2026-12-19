from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
d,o=map(Path,sys.argv[1:])
rows=[
 ('01-first-turn','第一次从桌沿回头','原红门没搬。压住侧窗里两道远处红框，左侧只留下看得见原桌灯的窄切口。'),
 ('02-ordinary-return-path','原路向门走','新面板不会改脚下的路。右侧折脚贴向已有图纸的边，原模型的夹子仍在左边。'),
 ('03-original-door-eye','到原门前','近处能看到 P4E 的双齿门扣、同一张工作桌和同一扇真门。自由视角保留。'),
]
w,h=1552,142+len(rows)*465
card=Image.new('RGB',(w,h),'#262823');draw=ImageDraw.Draw(card)
def t(x,y,s,size=20,c='#e3d6b7'):
 draw.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',size),fill=c)
t(32,23,'门从纸上折起 / P4F   尾声三个原站位',38)
t(33,79,'Mac 实机。每一行的两张图位置、镜头角度相同；只切换本轮原立面与新立面。',23)
for i,(tag,name,info) in enumerate(rows):
 y=148+465*i
 for x,v,label in ((33,'p4e','P4E 原立面'),(790,'p4f','P4F 本轮立面')):
  t(x,y-24,label,20)
  im=Image.open(d/f'{tag}-{v}-exact-same-eye.jpg').convert('RGB')
  assert im.size==(900,506),(tag,v,im.size)
  card.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 t(33,y+413,name,21);t(243,y+416,info,18)
card.save(o,quality=94,subsampling=0,optimize=True)
