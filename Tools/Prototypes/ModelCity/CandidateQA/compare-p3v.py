from pathlib import Path
import sys
from PIL import Image,ImageDraw,ImageFont,ImageChops
old,new,p=map(Path,sys.argv[1:])
names=[
 ('p3l-shadow-bridge-on-actual-walking-plane.jpg','人造太阳：同一座桥、同一只灯'),
 ('p3s-north-direct-offset.jpg','北馆高处：同一灯头与桥面'),
 ('movie-p3n-outside/0168.jpg','外层桌沿：椅背、下方走道与窗后空间'),
 ('p3t-native-look-back-into-the-real-room.jpg','回望：同一红门、同一张开场图纸')
]
out=Image.new('RGB',(1400,1737),(27,29,30)); d=ImageDraw.Draw(out)
font='/System/Library/Fonts/STHeiti Medium.ttc'
h=ImageFont.truetype(font,34);label=ImageFont.truetype(font,22);blurb=ImageFont.truetype(font,23)
d.text((46,30),'方寸之间 · 桌下的椅子',fill=(236,223,197),font=h)
d.text((46,82),'Mac 同一玩家机位 · 原视角、同位置 · 不调后期曝光',fill=(181,193,192),font=blurb)
start=143
for i,(file,title) in enumerate(names):
 y=start+i*390
 d.text((46,y),title,fill=(237,217,174),font=label)
 for x,k,key in [(46,old,'P3U 原版'),(713,new,'P3V 本轮')]:
  im=Image.open(k/file).convert('RGB')
  assert im.width>700
  im.thumbnail((640,340))
  out.paste(im,(x,y+43))
  d.text((x+10,y+48),key,fill=(242,238,218),font=label,stroke_width=2,stroke_fill=(15,16,17))
out.save(p,quality=94,subsampling=0)
