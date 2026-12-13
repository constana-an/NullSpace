"""只从本轮图制作同机位审图页。"""
from pathlib import Path
from PIL import Image, ImageDraw
import json, zipfile
D=Path.cwd()
names=['c7m_stalls','c7m_stalls_stage','c7m_stalls_rear_close','c7m_cloak','c7m_cloak_hem','c7m_foyer','c7m_landing_rail','c7m_court_steps']
rows=json.loads((D/'.03c/RailRuns_03c.json').read_text())
for n,row in rows.items():
    for k in ['start','end']+(['turn'] if len(row['路径米'])>2 else []):
        names.append(n.removeprefix('SM_C7_BalustradeRun_')+'_'+k)
boxes=[(n,[D/'review'/f'{n}_{phase}_03c.jpg' for phase in ('before','after')]) for n in names]
def sheet(j, entries):
    size=(1200,426*len(entries))
    im=Image.new('RGB',size,(30,28,27)); pen=ImageDraw.Draw(im)
    for i,(n,files) in enumerate(entries):
        for t,f in enumerate(files):
            with Image.open(f) as sh:
                sh.thumbnail((590,392))
                x=5+t*600
                y=i*426
                im.paste(sh,(x+(590-sh.width)//2,y+25))
                pen.text((x,y+4),n+(' | AFTER' if t else ' | BEFORE'),fill='white')
    im.save(D/'.03c'/f'review_{j:02d}_03c.jpg',quality=92)
ready=[(n,fs) for n,fs in boxes if all(f.is_file() for f in fs)]
if len(ready)==len(boxes):
    for j in range(0,len(boxes),5):sheet(j//5+1,boxes[j:j+5])
else:
    print('未齐',len(ready),'/',len(boxes))
    raise SystemExit(1)
if (D/'.03c/delivered').exists():
    with zipfile.ZipFile(D/'review'/'C7_03c_Review.zip','w',zipfile.ZIP_DEFLATED) as z:
        for n,fs in boxes:
            for f in fs:z.write(f,f.relative_to(D))
        for n in ('HANDOFF_c7_03c.md','AssetQA_03c.json','FBX_RoundTrip_03c.json','Interfaces_UV2_AO_03c.json','SHA256_03c.json','CoatDiagnosis_03c.json'):
            z.write(D/n,n)
print('审图成对',len(ready))
