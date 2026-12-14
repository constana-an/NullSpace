"""Revalidate a matrix after a single replacement. Leave all original files in place."""
import sys,os
from pathlib import Path
from device import info,ensure,table
from bench import summarize
root=Path(sys.argv[1]).resolve()
out=root/'checked/action'
out.mkdir(parents=True)
entries=[]
for n in (1,2,3):
    for profile in ('default','performance','qhd','native'):
        key=f'{profile}-{n}'
        p=root/'cross/action'/key
        if key=='performance-2':
            try:info(p,'time')
            except ValueError as e:ensure('clock mismatch' in str(e),e)
            else:raise RuntimeError('original valid')
            p=root/'repair/passage/passage'
        entry=info(p,'time')
        ensure(entry['profile']==profile,entry)
        (out/key).symlink_to(os.path.relpath(p,out),target_is_directory=True)
        entries.append(dict(entry,run=key))
table(out/'results.csv',entries)
summarize(out)
