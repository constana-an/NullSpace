"""Portable launcher. Keep player builds and output directories separate."""
import argparse,datetime as dt,os,platform,re,subprocess,sys,tempfile
from pathlib import Path

HERE=Path(__file__).resolve().parent
def main():
    parser=argparse.ArgumentParser(description=__doc__)
    parser.add_argument('player',type=Path)
    parser.add_argument('size',help='native width x height, e.g. 2880x1864')
    parser.add_argument('phase',nargs='?',default='probe',choices=['probe','controls','base','action','lines','all'])
    a=parser.parse_args()
    if not re.fullmatch('[1-9][0-9]{2,4}x[1-9][0-9]{2,4}',a.size):parser.error('Expected WxH')
    player=a.player.resolve(strict=True)
    if player.is_dir() and player.suffix=='.app':player=player/'Contents/MacOS/NULL SPACE'
    if not player.is_file():parser.error('Standalone player required')
    location=Path(os.getenv('NULLSPACE_V25_OUTPUT',Path.home()/'NullSpace-V25')).resolve()
    location.mkdir(exist_ok=True)
    out=Path(tempfile.mkdtemp(prefix=dt.datetime.now().strftime('%Y%m%d-%H%M%S-'),dir=location))/'samples'
    phases=['base','probe','controls','action','lines'] if a.phase=='all' else [a.phase]
    cmd=[sys.executable,'-B',str(HERE/'device.py'),str(player),str(out),*phases,'--native',a.size]
    print('Output:',out,flush=True)
    if platform.system()=='Darwin':cmd=['caffeinate','-dimsu']+cmd
    rc=subprocess.call(cmd)
    for stage in ['base','action']:
        if stage in phases and (out/stage/'results.csv').exists():
            subprocess.run([sys.executable,'-B',str(HERE/'bench.py'),str(out/stage)],check=True)
    return rc
if __name__=='__main__':raise SystemExit(main())
