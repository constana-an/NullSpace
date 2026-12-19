from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
d,o=map(Path,sys.argv[1:])
rows=[
 ('桌沿那一眼不变','椅子、下层地面和桌沿，均用同站位原画面比对。','first'),
 ('还没有看到真正的门','转到一半，先看原大铅笔和旁边从模型底部伸出来的纸。','m1'),
 ('回头仍是同一个工作间','原屋、旧桌、灯和红门没有挪动，也没有加另一扇入口。','second'),
]
out=Image.new('RGB',(1552,441+len(rows)*463),'#282822'); pen=ImageDraw.Draw(out)
def t(x,y,s,n=20,c='#ead9b4'):
 pen.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
t(32,22,'沿着工作纸回家 / P4I 尾声原站位对照',38)
t(32,73,'同一趟 Mac 自动走查，同一站位和眼睛，非真人试玩。',24)
for i,(title,detail,key) in enumerate(rows):
 y=134+463*i
 for x,tag,phase in ((33,'P4H','before'),(790,'P4I','after')):
  im=Image.open(d/f'p4i-{key}-{phase}.jpg').convert('RGB'); assert im.size==(900,506)
  t(x,y-24,tag,19);out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 t(33,y+413,title,20);t(281,y+415,detail,19)
# Label the identical crop separately; all three preceding pairs remain uncropped.
y=140+len(rows)*463
t(33,y-15,'第二组局部，仍是同一机位；放大只是为了指出原铅笔旁是哪片纸。',20)
for x,phase in ((33,'before'),(790,'after')):
 im=Image.open(d/f'p4i-m1-{phase}.jpg').convert('RGB').crop((0,118,475,284))
 out.paste(im.resize((730,255),Image.Resampling.LANCZOS),(x,y+22))
out.save(o,quality=93,subsampling=0,optimize=True)
