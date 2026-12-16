"""Put full-frame native test A/Bs onto a readable layout; never grade the captures."""
import argparse
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont

a=argparse.ArgumentParser()
a.add_argument("baseline",type=Path)
a.add_argument("candidate",type=Path)
a.add_argument("output",type=Path)
a.add_argument("--variant",default="R6 · 一口悬钟")
p=a.parse_args()
font=Path("/System/Library/Fonts/Supplemental/Songti.ttc")
latin=Path("/System/Library/Fonts/Supplemental/Arial.ttf")
def F(n):return ImageFont.truetype(str(font),n)
def E(n):return ImageFont.truetype(str(latin),n)
w,h=698,392
margin=65; gap=32; W=2*w+gap+2*margin
image=Image.new("RGB",(W,2030),"#131b22")
d=ImageDraw.Draw(image)
ice="#ebeff0"; gold="#dec49c"; gray="#a9bbc5"; line="#4e5960"
d.text((margin,31),"NULL SPACE  /  SANCTUARY  /  R6",font=E(16),fill=gold)
d.text((margin,60),"先见塔，再见钟",font=F(47),fill=ice)
d.text((margin,123),"同一可玩路线、同一第一人称机位。无构图裁切，无调色，正式玩法不锁镜。",font=F(22),fill=gray)
d.line((margin,169,W-margin,169),fill=line,width=2)
d.text((margin,185),"原版",font=F(23),fill=ice)
d.text((margin+w+gap,185),p.variant,font=F(23),fill=gold)
strips=[
("03-bridge-aim","01  过北廊 | 先见钟楼轮廓，走过双灯才从原上窗窥见钟身"),
("04-late-bridge","02  贴近塔门 | 屋檐重新藏起大钟，只留下通往楼梯的门"),
("16-bell-approach","03  转上第二跑，抬眼 | 开拱让出天空，一整口钟、横梁和脚下的石梯同时入画"),
("15-portal","04  到落日门 | 不重做日落，也不抢在这里加别的亮点；保留原登顶钟声"),
]
for i,(shot,title) in enumerate(strips):
    top=224+i*442
    d.text((margin,top),title,font=F(21),fill=gray)
    for j,b in enumerate((p.baseline,p.candidate)):
        stem=b/(shot+".png")
        x=margin+j*(w+gap); y=top+33
        im=Image.open(stem).convert("RGB")
        assert im.size==(1280,720),(stem,im.size)
        image.paste(im.resize((w,h),Image.Resampling.LANCZOS),(x,y))
        d.rectangle((x-1,y-1,x+w,y+h),outline=line,width=1)
d.text((margin,1997),"macOS 原生评审包 · 75° FOV · 取景位置一致 · 这是单段导演验证，不是整章验收",font=F(18),fill=gray)
p.output.parent.mkdir(parents=True,exist_ok=True)
image.save(p.output,quality=91,optimize=True)
