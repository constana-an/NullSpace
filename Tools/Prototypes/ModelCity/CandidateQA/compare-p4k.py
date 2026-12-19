from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
d,o=map(Path,sys.argv[1:])
rows=[
('隔着原蓝梁看旧灯','同一原过桥回看的位置。动的是外壳，不是灯、桥或相机。','03'),
('从偏侧再看一次','右窗仍留天光，过亮范围收小；原灯、原阴影和下层纸都不换。','04'),
('抬眼与俯看属于同一间屋','真实工作纸、原门、桥与远处开口仍在同一个连续空间。','06'),
]
out=Image.new('RGB',(1552,146+len(rows)*467),'#282824');pen=ImageDraw.Draw(out)
def label(x,y,s,n=20,c='#ddd7be'):
 pen.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
label(33,22,'北馆·看见灯后还有一间 / P4K 原站位对照',38)
label(33,76,'Mac 实机自动走查。两侧图像未经调色或移动相机。',23)
for i,(name,detail,stage) in enumerate(rows):
 y=140+i*467
 for x,old,tag in [(33,'before','P4J'),(790,'after','P4K')]:
  im=Image.open(d/f'p4k-{stage}-{old}.jpg').convert('RGB');assert im.size==(900,506)
  label(x,y-24,tag,19);out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 label(33,y+414,name,21);label(300,y+416,detail,18)
out.save(o,quality=93,subsampling=0,optimize=True)
