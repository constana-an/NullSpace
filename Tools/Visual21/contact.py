"""Side-by-side sheets from release PNGs. Originals remain untouched."""
import subprocess
import sys
from pathlib import Path


def sheet(folder, filename, paths, width):
    assert paths and len(paths)%2==0
    assert all(p.is_file() for p in paths)
    desc=folder/(filename+'.list')
    with desc.open('x') as f:
        for p in paths:
            assert "'" not in str(p)
            f.write(f"file '{p}'\n")
    subprocess.run(['ffmpeg','-n','-v','error','-threads','1','-filter_threads','1','-f','concat','-safe','0',
                    '-i',str(desc),'-vf',f'scale={width}:-2,tile=2x{len(paths)//2}:padding=2:color=gray',
                    '-frames:v','1','-q:v','2',str(folder/(filename+'.jpg'))], check=True)


def paired(src, dst):
    dst.mkdir()
    for filename,width,labels in [('school',760,['passage','corridor']),
                                  ('hall',450,['lobby','plaque','cabinet','from402']),
                                  ('lt',400,['plate','rows','back','seats','axis','x','z'])]:
        paths=[src/'shots'/key/(label+'.png') for label in labels for key in ('base','study')]
        sheet(dst,filename,paths,width)
    sheet(dst,'columns',[src/'film/hall'/(name+'.png') for name in
                         ['start','westStart','finish','westFinish','eastFoot','westFoot']],580)
    sheet(dst,'gate',[src/'shots/wayback'/(name+'.png') for name in ['entry','near','back','opposite']],520)


if __name__=='__main__':
    paired(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve())
