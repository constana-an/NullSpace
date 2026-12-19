from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import re,sys
a,b,o=map(Path,sys.argv[1:])
mid=re.search(r'Frame (\d{4})', (b/'p4e-entry-register.txt').read_text()).group(1)
rows=[
 ('开场红门：不改变脚的位置和镜头，真实缺口在两支不等长的叉齿之间。','启用杆的动作前，原 E 的站位与上一版相同。',a/'movie-p3h'/f'{mid}.jpg',b/'p3h-p4e-latch-before-the-original-e.jpg'),
 ('按下第一次 E：同一把手向下拨开，不新增交互按钮。','这两张是同一场的不同瞬间，不是版本对照。',b/'p3h-p4e-latch-before-the-original-e.jpg',b/'p3h-p4e-latch-in-the-original-stroke.jpg'),
 ('出去后的第一次远处回望：真实旧门没动位置。','这里优先读桌面和整间小工坊，不把远处小轮廓当成已经认出了形状。',a/'p3v-04-turn-onto-the-same-model.jpg',b/'p3v-04-turn-onto-the-same-model.jpg'),
 ('走回原红门：同一形状留在真实可动门扇上，原工作桌仍在门后。','门是原先的尾声出口，不是开场那扇。两处使用同一尺寸几何。',a/'p3v-05-the-opening-desk-through-the-original-door.jpg',b/'p3v-05-the-opening-desk-through-the-original-door.jpg'),
]
img=Image.new('RGB',(1552,136+484*len(rows)), '#262824');p=ImageDraw.Draw(img)
def write(x,y,s,n=24,c='#e6d4b4'):p.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
write(32,24,'门扣的缺口 / P4E   开门和回望',39)
write(33,78,'Mac 实机同站位；第二组单独比较第一次 E 前后。开场和尾声恢复 P4C 的原窗光。',22)
for i,(n,m,left,right) in enumerate(rows):
 y=136+484*i
 write(33,y-22,'P4D  上一版' if i!=1 else 'P4E  触发前',19)
 write(790,y-22,'P4E  本轮' if i!=1 else 'P4E  正在拨动',19)
 for x,f in ((32,left),(790,right)):
  picture=Image.open(f).convert('RGB');assert picture.size==(900,506),(f,picture.size)
  img.paste(picture.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 write(33,y+410,n,18);write(33,y+430,m,16,'#bfb5a5')
img.save(o,quality=94,subsampling=0,optimize=True)
