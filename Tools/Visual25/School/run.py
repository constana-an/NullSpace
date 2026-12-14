"""Run only one player at a time. Resume reuses passing samples of the same build."""
from pathlib import Path
import json
import os
import shutil
import subprocess
import sys
import time
import traceback

from measure import ROOT, ORDER, check, route

LOCKS = ('Temp/UnityLockfile','Logs/.verify.lock','../NullSpace-c8-m0/Temp/UnityLockfile')


def guard():
    return [p for p in LOCKS if (ROOT/p).exists()]


def args_for(player,folder,src):
    kind = folder.parent.name
    args = ['zsh','Tools/Visual12/ns12_tour.sh',str(player),str(folder),'Level_C4_School','shots',
            '-monitor','1','-aa','smaa-high','-tourShots',str(src/(kind+'.json')),'-v21Study']
    if kind=='time':
        args.extend(['-v21Trace','-v22Trace'])
    if folder.name.startswith('study'):
        args.append('-v25School')
    return args


def trial(player,folder,src):
    while guard():
        time.sleep(5)
    if shutil.disk_usage(src).free < 3*1024**3:
        raise RuntimeError('Less than 3 GiB free')
    cmd = args_for(player,folder,src)
    print(time.ctime(),folder,flush=True)
    process = subprocess.Popen(cmd,cwd=ROOT,stdin=subprocess.DEVNULL)
    collisions=set()
    while process.poll() is None:
        collisions.update(guard())
        time.sleep(.45)
    if process.returncode:
        raise ValueError('tour exited '+str(process.returncode))
    if collisions:
        raise ValueError('Concurrent project activity: '+str(sorted(collisions)))
    check(folder)


def main(player,src):
    if not player.is_file() or not os.access(player,os.X_OK):
        raise ValueError(player)
    src.mkdir(parents=True,exist_ok=True)
    config = {'player':str(player),'mtimeNs':player.stat().st_mtime_ns,'order':ORDER}
    for key,obj in [('session',config),('time',dict(steps=route('time'))),('shots',dict(steps=route('shots')))]:
        filename = src/(key+'.json')
        if filename.exists():
            if json.loads(filename.read_text())!=obj:
                raise ValueError('Do not mix different routes or players in '+str(src))
        else:
            with filename.open('x') as f:
                json.dump(obj,f,indent=2)
    for name in ORDER:
        dst=src/name
        if dst.is_symlink():
            if not dst.resolve().is_relative_to(src/'attempts'):
                raise ValueError(dst)
            check(dst)
            print('Validated previous',name,flush=True)
            continue
        if dst.exists():
            raise FileExistsError(dst)
        for trial_id in range(4):
            home = src/'attempts'/str(time.time_ns())
            folder = home/name
            folder.parent.mkdir(parents=True)
            try:
                trial(player,folder,src)
            except (AssertionError,ValueError,OSError,KeyError,IndexError,StopIteration):
                err=traceback.format_exc()
                (home/'rejected.txt').write_text(err)
                print('Rejected',folder,err,flush=True)
                time.sleep(2)
                continue
            dst.parent.mkdir(exist_ok=True)
            dst.symlink_to(os.path.relpath(folder,dst.parent),target_is_directory=True)
            print('Accepted',dst,flush=True)
            break
        else:
            raise RuntimeError('Retry budget exhausted for '+name+'. Resume with the same arguments.')
    print(time.ctime(),'V25 School validated',len(ORDER),'samples',flush=True)


if __name__ == '__main__':
    main(Path(sys.argv[1]).resolve(),Path(sys.argv[2]).resolve())
