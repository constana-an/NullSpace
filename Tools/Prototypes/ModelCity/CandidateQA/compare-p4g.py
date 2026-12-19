from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
d,o=map(Path,sys.argv[1:])
pairs=[
 ('开场：原工作台和灯','左是从出生位置进入房间时，右是沿原路线走到桌前。是同一桌灯，不是为尾声复制的道具。','p3h-p4c-start-window.jpg','p3h-hand-native.jpg','P4G 开场远处','P4G 开场走近'),
 ('桌沿第一次回头','台面、桌脚和灯仍是原物；只调整了遮住它们的外壳切口。','p4g-01-first-turn-p4f-exact.jpg','p4g-01-first-turn-p4g-exact.jpg','P4F 原切口','P4G 新切口'),
 ('沿原路线走回工坊','从纸板切口瞥见工作台，再走原来的红门。透明护面原碰撞未改。','p4g-02-ordinary-return-path-p4f-exact.jpg','p4g-02-ordinary-return-path-p4g-exact.jpg','P4F 原切口','P4G 新切口'),
 ('原红门前','原开场桌和灯的正面仍在门后；原来的门扣、台阶、镜头都没改。','p4g-03-original-door-eye-p4f-exact.jpg','p4g-03-original-door-eye-p4g-exact.jpg','P4F 原切口','P4G 新切口'),
]
w,h=1552,142+len(pairs)*465
out=Image.new('RGB',(w,h),'#252724');dr=ImageDraw.Draw(out)
def t(x,y,s,n=20,c='#e3d5b8'):
 dr.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
t(32,23,'灯还在原处 / P4G   出门再回头',39)
t(33,80,'Mac 实机。第一组是开场从远到近；后三组分别在同一实机机位比新旧切口。未裁画面。',23)
for i,(title,detail,l,r,lt,rt) in enumerate(pairs):
 y=147+465*i
 for x,pic,tag in ((33,l,lt),(790,r,rt)):
  im=Image.open(d/pic).convert('RGB');assert im.size==(900,506),(pic,im.size)
  t(x,y-24,tag,19);out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 t(33,y+413,title,21);t(243,y+416,detail,18)
out.save(o,quality=94,subsampling=0,optimize=True)
