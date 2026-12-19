from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
old,new,dest=map(Path,sys.argv[1:])
font=lambda n:ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n)
rows=[
 ('p3h-p4c-start-window.jpg','开场：门后是原窗和同一张工作桌。旧日光经过实际开着的窗格，落到原工作桌。'),
 ('p3h-hand-native.jpg','靠近桌面：折尺仍在。手边卷起的纸上，未完成的图线留下一个缺口。'),
 (('movie-p3l-pair/0271.jpg','p3l-p4d-from-the-actual-dial-before-walking.jpg'),'原转盘位置：不前移。近处的影子从栏底的一角变成看得见的一段，玻璃仍在。'),
 ('p3l-two-shadows-at-the-real-middle-detent.jpg','光井栏边：这里是原玻璃栏前，没拿掉栏杆。两片低处的阴影还不能踩。'),
 ('p3w-03-original-light-direct.jpg','北馆：前方是走过的桥，低处是旧工作台，更远仍是实际拱窗。'),
 ('p3v-05-the-opening-desk-through-the-original-door.jpg','尾声：从原来的门洞回望。起点那张纸仍在原位；没有改椅子的出现顺序。'),
]
out=Image.new('RGB',(1552,154+430*len(rows)),'#252724');d=ImageDraw.Draw(out)
def put(x,y,s,n=22,color='#ddd2b9'):d.text((x,y),s,font=font(n),fill=color)
put(32,24,'还没画完 / P4D   相同站位 Mac 实机对照',39,'#efdcb3')
put(34,80,'六组同一实机走法，不是自由摆机。转盘与栏边是两个不同的站位。',23)
put(33,123,'P4C  上一版',23);put(790,123,'P4D  本轮候选',23)
for i,(file,caption) in enumerate(rows):
 y=152+i*430
 left,right=(file,file) if isinstance(file,str) else file
 for x,f in ((32,old/left),(790,new/right)):
  im=Image.open(f).convert('RGB');assert im.size==(900,506),(f,im.size)
  out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 put(33,y+410,caption,18)
out.save(dest,quality=94,subsampling=0,optimize=True)
