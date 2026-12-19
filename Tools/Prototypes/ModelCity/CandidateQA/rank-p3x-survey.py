from PIL import Image, ImageDraw
from pathlib import Path
from collections import Counter
import sys
p=Path(sys.argv[1])
for tag in sys.argv[2:] or ['02','03','04','05','06']:
    t=p/f'p3x-id-{tag}'
    d={tuple(map(int,v[0].split(','))):v[1:] for v in (l.split('\t') for l in t.with_suffix('.tsv').read_text().splitlines())}
    im=Image.open(t.with_suffix('.png')).convert('RGB')
    src=Image.open(next(p.glob(f'p3w-{tag}-*.jpg'))).convert('RGB')
    pix=im.load()
    f=Counter(im.getdata())
    print('\n',tag,'palette match',sum(n for c,n in f.items() if c in d),'of',sum(f.values()))
    chosen=[(d[c],n,c) for c,n in f.most_common() if c in d][:40]
    for i,(he,n,c) in enumerate(chosen):
      print(i,str(n).rjust(6),c,*he,sep='\t')
    o=src.copy()
    draw=ImageDraw.Draw(o)
    top=[(100,200),(185,135),(291,235),(334,362),(432,182),(490,180),(516,240),(550,338),(595,200),(627,251),(648,383),(691,314),(698,101),(729,320),(787,262),(839,244),
         (846,143),(750,410),(687,430),(655,482),(610,481),(530,451),(487,406),(441,433),(367,465),(80,480),(95,370),(40,220),(890,440),(540,492),(491,267),(634,330)]
    print('samples')
    for x,y in top:
      c=pix[x,y]
      near=next((i for i,(he,n,col) in enumerate(chosen) if col==c),None)
      if near is not None:
        print(x,y,near,chosen[near][0][0])
        draw.ellipse((x-3,y-3,x+3,y+3),fill='magenta');draw.text((x+2,y+5),str(near), fill='white',stroke_width=2,stroke_fill='black')
    o.save(p/f'map-{tag}.jpg')
