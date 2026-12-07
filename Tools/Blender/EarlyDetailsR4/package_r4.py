"""Pack editable assets and unretouched Unity triptychs for lead review."""
from pathlib import Path
import zipfile
from PIL import Image, ImageDraw
d=Path(__file__).resolve().parent
o=Path('Screenshots/art_shots/early_r4_release_verified')
rows=[('C3_ToyRabbit','C3  /  CLOTH RABBIT'),('C4_SetSquare','C4  /  WOODEN MEASURING SET')]
im=Image.new('RGB',(1560,998),'#171B23')
dr=ImageDraw.Draw(im)
dr.text((26,22),'NULL SPACE  /  EARLY DETAILS R4  /  UNITY',fill='#F0EBDD',font_size=24)
for i,(k,label) in enumerate(rows):
 y=75+i*455
 dr.text((26,y),label,fill='#F0EBDD',font_size=20)
 for j,n in enumerate(('near','far')):
  x=24+j*770
  ph=Image.open(o/'after'/f'{k}_{n}.png').convert('RGB')
  ph.thumbnail((748,380))
  im.paste(ph,(x+(748-ph.width)//2,y+38))
  dr.text((x+12,y+425),'NEAR   /   1-2 m' if j==0 else 'FAR   /   5 m+',fill='#B5BDCA',font_size=15)
im.save(o/'Early_R4_Unity_Preview.jpg',quality=94,optimize=True)
with zipfile.ZipFile(o/'Early_R4_Production_Kit.zip','w',zipfile.ZIP_DEFLATED,compresslevel=5) as z:
 for p in sorted((d/'Production').rglob('*')):
  if p.is_file() and p.suffix in ('.png','.fbx','.blend','.json'):
   z.write(p,'Blender/'+p.relative_to(d/'Production').as_posix())
 for p in sorted(o.glob('*_compare.jpg')):
  z.write(p,'Unity_Triptychs/'+p.name)
 for nm in ('HANDOFF_early_r4.md','LightmapQA.json','AssetQA_C3_ClothRabbit.json','AssetQA_C4_MeasuringSet.json'):
  z.write(d/nm,nm)
 z.write('Logs/early-r4-fp/collision-summary.txt','CollisionChecks.txt')
