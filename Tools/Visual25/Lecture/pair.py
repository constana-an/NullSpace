"""Run A/B and free-walk passes sequentially. Only missing samples retry."""
from pathlib import Path
import json
import shutil
import sys
import time
import traceback
from tour import ROOT, launch
from readout import run


def collect(control, study, out):
    paths = {'control':control, 'study':study, 'stairs':study}
    schedule = 'control study study control control study stairs stairs stairs'.split()
    runs = {k:[] for k in paths}
    out.mkdir(parents=True, exist_ok=False)
    for index, label in enumerate(schedule):
        mode = 'climb' if label=='stairs' else 'time'
        for attempt in range(3):
            assert not (ROOT/'Logs/.verify.lock').exists()
            assert shutil.disk_usage(out).free>4*1024**3
            folder=out/f'{index+1:02d}-{label}-{attempt+1}'
            print(time.ctime(),folder.name,flush=True)
            try:
                launch(paths[label], folder, mode)
                _, data = run(folder)
            except Exception:
                folder.with_suffix('.failed.txt').write_text(traceback.format_exc())
                time.sleep(2)
                continue
            runs[label].append(str(folder))
            print(data['room'], flush=True)
            break
        else:
            raise RuntimeError(label+' review invalid samples')
    (out/'accepted.json').write_text(json.dumps(runs,indent=2))
    import subprocess
    with (out/'metrics.json').open('x') as fp:
        subprocess.run([sys.executable, '-B',str(Path(__file__).with_name('readout.py'))]+
                       [':'.join([k]+v) for k,v in runs.items()],stdout=fp,check=True)


if __name__=='__main__':
    collect(*map(Path, sys.argv[1:]))
