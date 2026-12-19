from pathlib import Path
from PIL import Image,ImageDraw,ImageFont
import sys
old,new,out=map(Path,sys.argv[1:])
def font(n):
    return ImageFont.truetype('/System/Library/Fonts/STHeiti Medium.ttc',n)
im=Image.new('RGB',(1560,1518),(28,29,27));d=ImageDraw.Draw(im)
d.text((35,24),'北馆的工作剖面  /  P3W 与 P3X 同机位',font=font(39),fill='#e5d7b8')
d.text((37,79),'收起近处重复的框。灯、蓝梁和模型台，仍是玩家先前在不同楼层用过的实物。',font=font(25),fill='#b5b3a5')
d.text((35,126),'P3W  北馆的光井',font=font(23),fill='#e7d3a6')
d.text((797,126),'P3X  北馆的工作剖面',font=font(23),fill='#e7d3a6')
for i,(tag,caption) in enumerate([
    ('02','镜框和展架退后，去下一题的路没有改。'),
    ('03','跨过蓝梁再回望，原灯未搬动；正挡在眼前的立框退了出去。'),
    ('05','自然低头，细栏下可见下层模型台和再下一层的装订台。')
]):
    y=163+439*i
    for p,x in [(old,35),(new,797)]:
        f=list(p.glob('p3w-'+tag+'-*.jpg'))
        assert len(f)==1,(p,tag)
        a=Image.open(f[0]).convert('RGB'); a=a.resize((728,409),Image.Resampling.LANCZOS)
        im.paste(a,(x,y))
    d.text((35,y+410),caption,font=font(19),fill='#d7d2c6')
out.parent.mkdir(parents=True,exist_ok=True);im.save(out,quality=93,subsampling=0,optimize=True)

# Explicit, separately reproducible attribution of the double west handrail in the exact native shots.
# Compare the two old caps to the entire new opaque handrail (including all three new stanchions).
from collections import Counter
if (old/'p3x-id-05.png').is_file() and (new/'p3x-id-05.png').is_file():
    records=[]
    for tag in ('03','04','05','06'):
        counts=[]
        for p,old_style in ((old,True),(new,False)):
            w=p/('p3x-id-'+tag)
            rows=[v.split('\t') for v in w.with_suffix('.tsv').read_text().splitlines()]
            if old_style:
                included=[r for r in rows if r[1] in ('Near gallery dark top returns into the original rail','Layered window sill') and r[2].startswith(('(122.285','(122.324'))]
                assert len(included)==2, included
            else:
                included=[r for r in rows if r[1]=='P3X single oak and iron topping on the full original north guard']
                assert len(included)==1, included
            px=Counter(Image.open(w.with_suffix('.png')).convert('RGB').getdata())
            counts.append(sum(px[tuple(map(int,r[0].split(',')))] for r in included))
        a,b=counts
        drop=1-b/a
        assert b>0 and drop>.25,(tag,a,b)
        records.append(f'pose {tag}: {a} -> {b} opaque guard pixels; reduction {drop:.1%}.')
    (out.parent/'p3x-foreground-pixels.txt').write_text('\n'.join(records)+'\n')
    print('\n'.join(records))
