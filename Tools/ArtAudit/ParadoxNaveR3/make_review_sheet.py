import sys
from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
r=Path(sys.argv[1])
base=r/'checks/native-readable'
warm=r/'checks/native-rim/sync-m/opener-reference.png'
out=r/'Sanctuary_R3_Nave_Aperture_Study.jpg'
W,H=1440,1542
img=Image.new("RGB",(W,H),(18,30,40))
d=ImageDraw.Draw(img)
paper=(232,235,221); soft=(179,199,203); teal=(138,205,187); gold=(235,184,138)
def f(n,weight='Light'):
    return ImageFont.truetype(f'/System/Library/Fonts/STHeiti {weight}.ttc',n)
def line(x,y,t,n,col=paper,weight='Light'):
    font=f(n,weight)
    assert d.textlength(t,font=font)<W-x-30,(t,x)
    d.text((x,y),t,font=font,fill=col)
def photo(path,x,y,w,h,box=None):
    with Image.open(path) as p:
        assert p.size==(1280,720),p.size
        p=p.convert('RGB')
        if box:p=p.crop(box)
        p.thumbnail((w,h),Image.Resampling.LANCZOS) if p.width>w and p.height>h else None
        p=p.resize((w,h),Image.Resampling.LANCZOS)
        img.paste(p,(x,y))
def rule(y):d.line((54,y,1386,y),width=1,fill=(59,84,96))
line(54,37,"NULL SPACE   /   C7    悖论圣殿",24,teal,'Medium')
line(54,79,"R3 中殿灰盒：下窗重新见到峡谷",54,paper,'Medium')
line(54,151,"只斜削一对旧窗中下窗的后石口和砂浆背衬，不加窗框，不改上窗、台阶或碰撞。",28)
line(54,224,"01   进中殿，正常视角",32,paper,'Medium')
line(445,231,"楼梯仍是第一地标；低窗的变化在这距离还不够明显。",24,soft)
for i,(v,tag) in enumerate([('baseline','R2  /  原石口'),('sync-m','R3  /  后口斜削')]):
    x=54+i*672
    photo(base/v/'pair-entry.png',x,269,654,368)
    line(x,649,tag,23,gold if i==0 else teal)
rule(698)
line(54,727,"02   第一踏步侧看，同机位裁切",32,paper,'Medium')
line(590,736,"窗后从近处石面变成真实岩崖，前口大小没变。",24,soft)
for i,(v,tag) in enumerate([('baseline','改前：石口把峡谷截断'),('sync-m','候选：侧石与背衬一起让开')]):
    x=54+i*672
    photo(base/v/'window-pair.png',x,772,654,335,(547,350,751,455))
    line(x,1122,tag,23,gold if i==0 else teal)
rule(1168)
photo(warm,53,1195,444,250)
line(525,1204,"质量参照  /  同包开场走廊",30,paper,'Medium')
line(525,1258,"走廊不靠放大就能看出近石、门套、拱后层次。",25,soft)
line(525,1305,"中殿下窗要停下辨认，上下窗还没在行走中读成一对。",25,soft)
line(525,1383,"结论：保留作通视灰盒，不进正式关卡。",27,teal,'Medium')
rule(1482)
line(54,1494,"Mac 实机  ·  1280 × 720  ·  SMAA High  ·  同机位无调色  ·  仅 02 回放局部裁切",22,soft)
img.save(out,quality=94,optimize=True)
