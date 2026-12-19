from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
q,old,o=map(Path,sys.argv[1:])
out=Image.new('RGB',(1552,147+3*464),'#282822');pen=ImageDraw.Draw(out)
def t(x,y,s,n=21,c='#eee0bf'):
 pen.text((x,y),s,font=ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n),fill=c)
t(32,21,'方寸之间 / 台上还没收拾',41)
t(32,78,'P4M 开场。同一房间、同一束日光、同一第一人称进入顺序。',23)
pairs=[
 (q/'p4m-entry-default-before.jpg',q/'p4m-entry-default-after.jpg','出生的第一眼','老工作台和灯都在原处。减弱灯后的局部亮窗，原窗上段和院子保留。'),
 (q/'p4m-approach-before.jpg',q/'p4m-approach-after.jpg','走到工作台边','看到实际覆在桌沿的旧画与未完工裁样；同一把绿木尺没有被换或挡。'),
 (old/'p3h-reveal-native.jpg',q/'p3h-reveal-native.jpg','穿过真正的旧红门','经过原门扣才见同一件工具的 50 倍实物。这一拍不改机位或街城。'),
]
for i,(a,b,title,note) in enumerate(pairs):
 y=139+i*464
 for x,p,caption in ((33,a,'P4L'),(790,b,'P4M')):
  im=Image.open(p).convert('RGB');assert im.size==(900,506)
  t(x,y-25,caption,18);out.paste(im.resize((730,410),Image.Resampling.LANCZOS),(x,y))
 t(33,y+411,title,22);t(224,y+413,note,19)
out.save(o,quality=93,subsampling=0,optimize=True)
