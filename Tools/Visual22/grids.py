"""Spatial comparisons are crops of the recorded players. No resampling for the prompt."""
from pathlib import Path
import sys
from PIL import Image
import measure
root=Path(sys.argv[1])

def compare(kind):
    dest=root/'check'
    if kind=='edge':
        tag='edge'
        cells=['aim','hold','cancel','done','side','reverse']
        w,h=480,270
        sheet=Image.new('RGB',(3*w,4*h))
        for i,variant in enumerate(['base','study']):
            d=root/'views'/(variant+'-'+tag)
            assert '[Tour] PASS' in (d/'run.log').read_text()
            for j,k in enumerate(cells):
                with Image.open(d/(k+'.png')) as pic:
                    sheet.paste(pic.resize((w,h)),(j%3*w,(2*i+j//3)*h))
    elif kind in ('views','narrow'):
        sheet=Image.new('RGB',(1400,4*330))
        width,height=(1280,960) if kind=='narrow' else (1920,1080)
        for j,lang in enumerate(['zh','en']):
            for i,variant in enumerate(['base','study']):
                d=root/kind/(variant+'-'+lang)
                assert '[Tour] PASS' in (d/'run.log').read_text()
                events=measure.rows(d/'events22.csv')
                kinds=[e['event'] for e in events]
                assert kinds.count('hold')==kinds.count('holdEnd')==1
                assert 'confirmed' not in kinds and kinds.count('hatchAbove')==i
                for l,name in enumerate(['held','released']):
                    with Image.open(d/(name+'.png')) as pic:
                        assert pic.size==(width,height)
                        x,y=width//2,height//2
                        sheet.paste(pic.crop((x-350,y-180,x+350,y+150)),(700*i,(2*j+l)*330))
    elif kind=='poses':
        sheet=Image.new('RGB',(1200,12*169))
        for i in range(17,29):
            for j,name in enumerate(['entry','near','result','back']):
                with Image.open(root/'levels'/str(i)/(name+'.png')) as pic:
                    sheet.paste(pic.resize((300,169)),(300*j,169*(i-17)))
    else:raise ValueError(kind)
    with (dest/(kind+'.png')).open('xb') as f:sheet.save(f,format='PNG')
    print(kind,sheet.size)
for k in sys.argv[2:]:compare(k)
