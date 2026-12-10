"""Material swatch atlas from export_paradox.py -> Unity sRGB albedos."""
from pathlib import Path
import json
import sys
from PIL import Image

stage=Path(sys.argv[1]).resolve()
atlas=json.loads((stage/'Atlas.json').read_text())
size=atlas['tile']
folder=stage/'Textures'
folder.mkdir(exist_ok=True)
with Image.open(stage/'Paradox_Albedo_Atlas.png') as image:
    image.load()
    assert image.mode=='RGB' and image.width==image.height and image.width % size==0
    for tile in atlas['lookup']:
        x,y=tile['column']*size,tile['row']*size
        # Keep texture wrapping out of the atlas cell border.
        swatch=image.crop((x+2,y+2,x+size-2,y+size-2))
        swatch.resize((128,128),Image.Resampling.LANCZOS).save(folder/(tile['name']+'.png'),optimize=True)
print(f'{len(atlas["lookup"])} albedo textures')
