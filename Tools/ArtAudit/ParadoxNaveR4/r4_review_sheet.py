from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
r=Path(sys.argv[1])
N=r/'checks/native';C=r/'checks/contour'
W,H=1500,1542
im=Image.new('RGB',(W,H),(17,30,40));d=ImageDraw.Draw(im)
cream=(236,236,219);muted=(185,201,203);sea=(130,202,186);amber=(235,188,139)
def font(n,typ="Light"):
    return ImageFont.truetype(f"/System/Library/Fonts/STHeiti {typ}.ttc",n)
def line(x,y,s,n,c=cream,t="Light"):
    f=font(n,t); assert d.textlength(s,font=f)<W-x-44,(s,x);d.text((x,y),s,font=f,fill=c)
def shot(path,x,y,w,h,box=None):
    p=Image.open(path).convert('RGB')
    assert p.size==(1280,720)
    if box:p=p.crop(box)
    im.paste(p.resize((w,h),Image.Resampling.LANCZOS),(x,y))
def rule(y): d.line((56,y,1444,y),fill=(62,86,100),width=1)
line(56,38,'NULL SPACE   /   C7    悖论圣殿',24,sea,'Medium')
line(56,82,'R4 中殿：同一石作断面，还不等于读成一对窗',48,cream,'Medium')
line(56,151,'不用新灯或符号。试去铜边、斜口、石锁键、重复节奏和两种内凹拱形。',27)
line(56,220,'01   按玩家正常视野复拍',33,cream,'Medium')
line(510,229,'上排读成天窗，脚边仍像另一套开口；靠近前未解决。',25,muted)
shot(N/'r3/approach.png',56,267,684,385)
shot(N/'section/approach.png',760,267,684,385)
line(56,665,'改前  /  R3 通视灰盒',23,amber)
line(760,665,'候选  /  同断面斜口',23,sea)
rule(713)
line(56,741,'02   同一机位，放大窗角',33,cream,'Medium')
line(510,750,'斜口更像有厚度的石窗；尖拱加重轮廓，反而抢走一点天光。',25,muted)
for i,(p,caption) in enumerate([
    (N/'r3/stairfoot.png','R3  /  直铜边容易读成检修盖'),
    (N/'section/stairfoot.png','斜口  /  石缝与后壁有厚度'),
    (C/'arch/stairfoot.png','尖拱  /  这处可读，但远处不够')]):
    x=56+i*468
    shot(p,x,788,452,300,(535,394,786,562))
    line(x,1101,caption,22,amber if i==0 else sea if i==1 else muted)
rule(1150)
shot(N/'r3/opener-reference.png',56,1174,418,235)
line(505,1183,'质量参照  /  同包开场走廊',30,cream,'Medium')
line(505,1235,'走廊的近石、门套和拱后远景在同一视线内前后排开。',25,muted)
line(505,1277,'中殿近景能改精致，但光靠窗边细节，追不上空间的读法。',25,muted)
line(505,1342,'结论：斜口作灰盒候选，不进正式关卡。',28,sea,'Medium')
rule(1476)
line(57,1490,'Mac 实机原图  ·  1280 × 720  ·  SMAA High  ·  同机位 / 同光照  ·  仅 02 裁切',22,muted)
im.save(r/'Sanctuary_R4_Nave_Cinematic_Review.jpg',quality=94,optimize=True)
