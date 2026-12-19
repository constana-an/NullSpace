from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
p,out=map(Path,sys.argv[1:])
spec=[
 ('开场：先认识工坊，再落进 1:50','红门、原灯和尺度交接能核验。空地和整排亮窗偏像展厅，没建立“刚有人在这工作”的感觉。',
  [('p3h-p4c-start-window.jpg','同一个工坊'),('p3h-p4e-latch-in-the-original-stroke.jpg','实际门扣'),('p3h-reveal-native.jpg','真灯与模型尺度')]),
 ('中段：先装玻璃，再看影子成为一条路','玻璃台阶、影子的实际承载和同一盏灯都有实机证据；灰影远看仍像板，空间因果还不够强。',
  [('p3l-actual-installed-glass-stair.jpg','真正拼上并走过'),('p3l-two-shadows-move-before-support.jpg','原来两片影子'),('p4l-late-after.jpg','正向北馆的反射窗')]),
 ('尾声：先看到桌子之外，再认出原工作间','桌沿、椅子和下层地面组成最有力的一拍。原工坊要再转身才看清，尚未证实人会这么做。',
  [('p4i-first-after.jpg','先见桌沿外'),('p4i-m1-after.jpg','同一张桌走几步'),('p4i-second-after.jpg','再见原工作间')]),
]
w=1690;h=204+3*390
img=Image.new('RGB',(w,h),'#272921'); draw=ImageDraw.Draw(img)
font='/System/Library/Fonts/STHeiti Medium.ttc'
def txt(x,y,s,k=24,c='#eadaae'):
 draw.text((x,y),s,font=ImageFont.truetype(font,k),fill=c)
txt(35,24,'《方寸之间》三个样板：同一份原型的严格复看',45)
txt(35,86,'Mac 自动走查画面。能完成、能看到、是否有电影级感染力，分别判断。',25)
for row,(title,judgement,parts) in enumerate(spec):
 y=151+row*390
 txt(35,y,title,31)
 for j,(file,label) in enumerate(parts):
  x=35+j*548;im=Image.open(p/file).convert('RGB')
  assert im.size==(900,506),(file,im.size)
  img.paste(im.resize((525,295),Image.Resampling.LANCZOS),(x,y+43));txt(x,y+341,label,20,'#a6b5a6')
 txt(35,y+365,judgement,22)
txt(35,h-39,'结论：三段有可复验证据，尚不批准按“电影级样板”把这一套做法铺到十题。未做真人试玩。',23)
img.save(out,quality=92,subsampling=0,optimize=True)
