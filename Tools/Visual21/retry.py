"""Validate or rerun V21 samples. Original outputs, including invalid runs, are immutable."""
from pathlib import Path
import argparse
import json
import os
import shutil
import subprocess
import time

from analyze import measure_run, validate
from archive import ROOT

TASKS = ['time/'+k for k in 'base1 study1 rot1 study2 base2 rot2 base3 study3 rot3'.split()]
TASKS += ['shots/base','film/base','shots/study','film/study','film/hall','shots/wayback','solve/wayback','solve/gravity']
SCHOOL='Level_C4_School'
WAYBACK='Level_C1M_07_WayBack'
FLAGS=['-monitor','1','-aa','smaa-high']


def gate(src):
    locks=['Temp/UnityLockfile','Logs/.verify.lock','../NullSpace-c8-m0/Temp/UnityLockfile']
    while any((ROOT/f).exists() for f in locks):
        time.sleep(3)
    if shutil.disk_usage(src).free < 3*1024**3:
        raise RuntimeError('Less than 3 GiB free')


def valid(d):
    kind=d.parent.name
    try:
        if kind=='time':
            measure_run(d)
        else:
            validate(d,kind)
        return True,'accepted'
    except (AssertionError,ValueError,KeyError,IndexError,OSError,StopIteration) as e:
        return False,type(e).__name__+': '+str(e)


def args_for(player,d,src):
    kind,key=d.parent.name,d.name
    if kind=='solve':
        level=WAYBACK if key=='wayback' else 'Level_04_Gravity'
        return ['caffeinate','-dimsu','perl','-e','alarm shift; exec @ARGV','360',str(player),
                '-operaCandidateProfile',str(d/'profile'),'-level',level,'-autoplay','-screen-fullscreen','0',
                '-screen-width','1920','-screen-height','1080',*FLAGS,'-record',str(d/'raw'),
                '-recordFps','30','-recordQuality','95','-logFile',str(d/'run.log')]
    level=SCHOOL
    options=[]
    if kind=='time':
        route='school'
        if key.startswith('rot'):
            level,route='Level_02_Rotation','rotation'
        options.extend(['-v21Trace','-v22Trace'])
    elif key=='wayback':
        level,route=WAYBACK,'wayback'
    elif key=='hall':
        level,route='Level_C1M_02_ShedHall','hall'
    else:
        route='plates' if kind=='shots' else 'gallery'
    if key.startswith('study'):
        options.append('-v21Study')
    if kind=='film':
        options.extend(['-record',str(d/'movie'),'-recordFps','30','-recordQuality','95'])
    return ['zsh','Tools/Visual12/ns12_tour.sh',str(player),str(d),level,'shots',*FLAGS,
            '-tourShots',str(src/'routes'/(route+'.json')),*options]


def run(player,d,src):
    gate(src)
    args=args_for(player,d,src)
    if d.exists() or d.is_symlink():
        raise FileExistsError(d)
    print(time.ctime(),d,flush=True)
    if d.parent.name=='solve':
        (d/'profile').mkdir(parents=True)
        with (d/'console.txt').open('x') as log:
            rc=subprocess.call(args,cwd=ROOT,stdin=subprocess.DEVNULL,stdout=log,stderr=subprocess.STDOUT)
        (d/'meta.txt').write_text(f'rc={rc}\n')
    else:
        rc=subprocess.call(args,cwd=ROOT)
    if d.is_dir():
        (d/'cmd.json').write_text(json.dumps(args,indent=2))
    if rc:
        return False,f'exit={rc}'
    return valid(d)


def main(player,src,check=False):
    flagged=src/'invalid/dirs.txt'
    invalid=set(Path(p).resolve() for p in flagged.read_text().splitlines()) if flagged.is_file() else set()
    plan={}
    for key in TASKS:
        d=src/key
        if d.resolve() in invalid:
            result=(False,'reported by run.zsh')
        elif not (d/'meta.txt').exists():
            result=(False,'pending or missing meta.txt')
        else:
            result=valid(d)
        print(key,result[1],flush=True)
        plan[key]=result
    if check:
        return
    if not os.access(player,os.X_OK) or not player.is_file():
        raise FileNotFoundError(player)
    if any(result[1]=='pending or missing meta.txt' for result in plan.values()):
        raise RuntimeError('Wait for run.zsh to finish first. Use --check to inspect partial results.')
    dst=src/'retry-1'
    dst.mkdir()
    for part in ('time','shots','film','solve','invalid'):
        (dst/part).mkdir()
    (dst/'routes').symlink_to('../routes',target_is_directory=True)
    with (dst/'selection.tsv').open('x') as log:
        print('sample\tattempt\tresult\tlocation',file=log)
        failed=[]
        for key,(ok,reason) in plan.items():
            d=src/key
            for attempt in range(4):
                if attempt:
                    d=dst/f'attempt{attempt}'/key
                    ok,reason=run(player,d,src)
                path=os.path.relpath(d,dst)
                print(key,attempt,reason,path,sep='\t',file=log,flush=True)
                if ok:
                    ref=dst/key
                    ref.symlink_to(os.path.relpath(d,ref.parent),target_is_directory=True)
                    assert ref.resolve()==d and ref.is_dir()
                    break
                if attempt<3:
                    time.sleep(2)
            else:
                failed.append(key)
        if failed:
            (dst/'invalid/dirs.txt').write_text('\n'.join(failed)+'\n')
            raise RuntimeError('Exhausted three replacements: '+', '.join(failed))
    print('Validated',len(TASKS),'samples in',dst,flush=True)


if __name__=='__main__':
    parser=argparse.ArgumentParser()
    parser.add_argument('player',type=Path)
    parser.add_argument('evidence',type=Path)
    parser.add_argument('--check',action='store_true')
    a=parser.parse_args()
    main(a.player.resolve(),a.evidence.resolve(),a.check)
