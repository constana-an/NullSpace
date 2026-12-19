from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
d,o=map(Path,sys.argv[1:])
rows=[
 ('走过蓝梁','保留真正的横梁和东窗；将重叠的顶板收进一个剖面。','02'),
 ('抬眼到旧灯','前景仍是脚下的蓝梁；旧灯和原来那道阴影在同一真实空间里。','03'),
 ('俯看到桌面','原玻璃和防跌边界不移，细扶手仍看得见，下方工作台露出得更多。','06'),
]
out=Image.new('RGB',(1552,146+len(rows)*467),'#242823');pen=ImageDraw.Draw(out)
def line(x,y,s,n=20,c='#ddd7c0'):
 pen.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
line(33,22,'北馆·梁下的光 / P4J 原站位对照',39)
line(33,76,'Mac 实机自动走查；未动原机位、镜头或玩法。',23)
for i,(name,detail,stage) in enumerate(rows):
 y=140+i*467
 for x,old,tag in [(33,'before','P4I'),(790,'after','P4J')]:
  im=Image.open(d/f'p4j-{stage}-{old}.jpg').convert('RGB');assert im.size==(900,506)
  line(x,y-24,tag,19);out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 line(33,y+412,name,21);line(233,y+414,detail,18)
out.save(o,quality=93,subsampling=0,optimize=True)
