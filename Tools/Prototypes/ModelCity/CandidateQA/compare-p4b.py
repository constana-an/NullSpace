from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys

old,new,out=map(Path,sys.argv[1:])
font_path='/System/Library/Fonts/STHeiti Medium.ttc'
def font(n): return ImageFont.truetype(font_path,n)
def title(at,label,size=22,colour='#d9cfbb'): d.text(at,label,font=font(size),fill=colour)
def picture(bucket,name,x,y):
    f=Image.open(bucket/(name+'.jpg')).convert('RGB')
    assert f.size==(900,506)
    im.paste(f.resize((730,410),Image.Resampling.LANCZOS),(x,y))

im=Image.new('RGB',(1552,1882),'#212421');d=ImageDraw.Draw(im)
title((31,22),'修到一半  /  P4B  Mac 实机',39,'#f0dbae')
title((33,76),'统一为游戏相机 64°。第一、第二排是前后同机位；最后一排是本轮实走的两个视角。',22)
title((32,122),'P4A  上一版')
title((790,122),'P4B  本轮')
rows=[
 ('p4a-canyon-on-pencil','p4a-canyon-on-pencil','铅笔和红门没搬动。以前像孤立架子的高塔，现在是夹住纸角的实体工装。'),
 ('p3z-01-the-real-source-room','p3z-01-the-real-source-room','同一个可带走的小屋：从原操作位，上抬的纸露出了斜补痕和红边。'),
 ('p3z-04-recognize-the-paper-in-the-lived-room','p3z-04-recognize-the-paper-in-the-lived-room','原门进去仍是同一处地方。右图纸上的红边连续地绕过真实的折角。'),
 ('p4b-workbench-eye','p4b-red-threshold','本轮两个自然视角：从桥上偏头看远桌两半断纸；走近会重新被红门框住。'),
]
for i,(a,b,caption) in enumerate(rows):
    y=151+430*i
    picture(new if i==3 else old,a,32,y)
    picture(new,b,790,y)
    title((33,y+409),caption,18)
im.save(out,quality=93,subsampling=0,optimize=True)
