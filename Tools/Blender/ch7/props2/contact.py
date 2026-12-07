"""将审图 PNG 排版成可快速巡检的接触图。"""
from pathlib import Path
import subprocess
d=Path(__file__).resolve().parent/'review'
def sheet(tag,images):
    for batch in range(0,len(images),12):
        paths=images[batch:batch+12]
        argv=['ffmpeg','-v','error','-y','-filter_complex_threads','1']
        for p in paths: argv+=['-i',str(p)]
        graph=';'.join(f'[{i}:v]scale=360:213,format=rgb24[a{i}]' for i in range(len(paths)))+';'
        graph+=''.join(f'[a{i}]' for i in range(len(paths)))+f'xstack=inputs={len(paths)}:layout='+'|'.join(f'{(i%3)*360}_{(i//3)*213}' for i in range(len(paths)))
        if len(paths)==1:continue
        out=d/f'contact_{tag}_{batch//12+1}.png'
        subprocess.run(argv+['-filter_complex',graph,'-frames:v','1','-threads','1',str(out)],check=True)
        out.with_suffix('.txt').write_text('\n'.join(p.name for p in paths)+'\n')
geo=d/'geometry'
scene=sorted(geo.glob('c7p2*.png'))
hands=sorted(x for x in geo.glob('c7p*.png') if not x.name.startswith('c7p2'))
sheet('scene',scene);sheet('polish',hands)
sheet('lookdev',sorted(d.glob('c7p*.png')))
