"""Capture existing autoplay solves. Fixed-step recordings are never used as timings."""
import csv, json, re, shutil, subprocess, sys, time
from pathlib import Path

app,output=map(Path,sys.argv[1:3])
rows=list(csv.reader(Path('Documentation/Handoff/Visual12/Coverage_V19-V26.csv').open()))
assert app.is_file() and output.is_dir()
editor_only='--during-editor' in sys.argv
lock=Path('Logs/.verify.lock/owner')
def active():
    return lock.exists() and lock.read_text().strip().endswith(' play')
def valid(d):
    if not (d/'result').exists() or (d/'result').read_text()!='0 True':return False
    log=(d/'run.log').read_text()
    matched=re.search(r'\[Record\] (\d+) frame\(s\) written',log)
    return (matched and len(list((d/'raw').glob('frame_*.jpg')))==int(matched[1])
            and '[Autoplay] PASS all' in log and '[V22] different' not in log
            and '-v22Audit' in (d/'cmd.json').read_text())

def one(n,d):
    (d/'profile').mkdir(parents=True)
    args=['caffeinate','-dimsu','perl','-e','alarm shift; exec @ARGV','360',str(app),
          '-operaCandidateProfile',str(d/'profile'),'-level',rows[n][2],'-autoplay','-v22Sight','-v22Audit',
          '-screen-fullscreen','0','-screen-width','1920','-screen-height','1080',
          '-aa','smaa-high','-monitor','1','-record',str(d/'raw'),'-recordFps','30',
          '-recordQuality','95','-logFile',str(d/'run.log')]
    (d/'cmd.json').write_text(json.dumps(args))
    (d/'context').write_text('fixed step, no timing. '+(lock.read_text() if active() else 'dedicated'))
    with (d/'console.txt').open('x') as f:
        rc=subprocess.call(args,stdout=f,stderr=f,stdin=subprocess.DEVNULL)
    log=(d/'run.log').read_text() if (d/'run.log').exists() else ''
    ok=rc==0 and '[Autoplay] PASS all' in log and '[Playtest] level_complete' in log and not re.search(
        r'focus=False|focus=lost|reason=paused|^Shader error|Exception:|\[Autoplay\] FAIL|\[V22\] different',log,re.M)
    (d/'result').write_text(f'{rc} {ok}')
    print(time.ctime(),n,rc,ok,len(list((d/'raw').glob('frame_*.jpg'))),flush=True)
    if '[V22] different' in log:raise RuntimeError('A gaze result differs')

for n in map(int,[arg for arg in sys.argv[3:] if arg!='--during-editor'] or [19,27,28,24,17,18,20,21,22,23,25,26]):
    assert rows[n][2].startswith('Level_C3_')
    d=output/'solved'/str(n)
    if valid(d):continue
    for attempt in range(3):
        if editor_only:
            if not active() or (output/'levels/27').exists():sys.exit(0)
        else:
            while Path('Logs/.verify.lock').exists() or Path('Temp/UnityLockfile').exists():time.sleep(4)
        assert shutil.disk_usage(output).free>6*1024**3
        if d.exists():raise FileExistsError(d)
        one(n,d)
        if valid(d):break
        (output/'rejected').mkdir(exist_ok=True)
        d.rename(output/'rejected'/f'solve-{n}-{time.time_ns()}')
        time.sleep(3)
    else:print('needs review',n,flush=True)
