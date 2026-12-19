from PIL import Image,ImageDraw,ImageFont
from pathlib import Path
import sys
old,new,out=map(Path,sys.argv[1:])
font='/System/Library/Fonts/STHeiti Medium.ttc'
h=ImageFont.truetype(font,39);label=ImageFont.truetype(font,24);rowfont=ImageFont.truetype(font,21)
im=Image.new('RGB',(1380,1735),(25,31,30));d=ImageDraw.Draw(im)
d.text((48,29),'方寸之间 · 北馆的光井',font=h,fill=(239,223,189))
d.text((50,84),'同一个游戏镜头，真实落脚点 · 未调后期曝光',font=label,fill=(187,202,195))
for i,(file,title) in enumerate((('p3s-north-direct-first.jpg','原上层站位，回望人造太阳'),('p3s-north-direct-offset.jpg','偏一侧站位，同一座桥和同一灯头'))):
 y=145+i*404
 d.text((50,y),title,font=label,fill=(229,210,166))
 for x,base,cap in ((50,old,'P3V 原版'),(704,new,'P3W 本轮')):
  p=Image.open(base/file).convert('RGB');p.thumbnail((625,350))
  im.paste(p,(x,y+41));d.text((x+15,y+55),cap,font=rowfont,fill=(255,250,230),stroke_width=2,stroke_fill=(21,27,27))
d.text((50,960),'本轮镜头顺序：先走出上层旧蓝梁，再看向实际工作台',font=label,fill=(229,210,166))
for x,file,cap in ((50,'p3w-02-forward-from-unchanged-far-landing.jpg','真实蓝梁后，正常看向前方'),(704,'p3w-05-same-model-in-the-lower-room.jpg','沿新光井方向自然转头')):
 p=Image.open(new/file).convert('RGB');p.thumbnail((625,349))
 im.paste(p,(x,1000));d.text((x+15,1013),cap,font=rowfont,fill=(255,250,230),stroke_width=2,stroke_fill=(21,27,27))
d.text((50,1383),'保留原灯、原模型和原桥。新增的是空间和光线，没有换掉谜题，也没有接管玩家视角。',font=label,fill=(185,197,186))
im.crop((0,0,1380,1450)).save(out,quality=94,subsampling=0)
