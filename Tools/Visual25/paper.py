"""Record both original and cutaway from the same executable, separate from wall-clock trials."""
from pathlib import Path
import sys,subprocess,time,re,json,os
app=Path(sys.argv[1]).resolve()
root=Path(sys.argv[2]).resolve()
root.mkdir(parents=True,exist_ok=True)
for label in sys.argv[3:] or ['base','study']:
    assert label in ('base','study')
    d=root/label
    if d.exists():raise FileExistsError(d)
    for attempt in range(3):
        while any(Path(p).exists() for p in ['Temp/UnityLockfile','Logs/.verify.lock','../NullSpace-c8-m0/Temp/UnityLockfile']):time.sleep(4)
        (d/'profile').mkdir(parents=True)
        args=[str(app),'-level','Level_C3_F3_Origami','-operaCandidateProfile',str(d/'profile'),
              '-autoplay','-screen-width','1920','-screen-height','1080','-screen-fullscreen','0','-monitor','1',
              '-aa','smaa-high','-v22Sight','-v25Default','-v25Probe','-logFile',str(d/'run.log'),
              '-record',str(d/'raw'),'-recordFps','30','-recordQuality','95']
        if label=='study':args+=['-v25Paper']+(['-v25Arc'] if 'arc' in root.name.lower() else [])
        (d/'args.json').write_text(json.dumps(args))
        print(time.ctime(),label,attempt,flush=True)
        with (d/'console.txt').open('x') as wr:
            try:rc=subprocess.call(args,stdout=wr,stderr=wr,stdin=subprocess.DEVNULL,timeout=180)
            except subprocess.TimeoutExpired:rc=124
        log=(d/'run.log').read_text() if (d/'run.log').exists() else ''
        good=not rc and '[Autoplay] PASS all' in log and '[Playtest] chapter_complete level=Level_C3_F3_Origami' in log and not re.search(r'focus=False|focus=lost|reason=paused|^Shader error|Exception:|^ERROR:',log,re.M)
        (d/'result').write_text(f'{rc} {good}')
        if good:
            if label=='study':
                assert ('[V25Paper] raised' in log)==('arc' in root.name.lower())
                assert '[V25Paper] open' in log and '[V25Paper] restored' in log
            else:assert '[V25Paper]' not in log
            print([l for l in log.splitlines() if l.startswith(('[Playtest] level_complete','[Scale25]','[V25Paper]'))][:6],flush=True)
            break
        d.rename(root/f'{label}-rejected-{time.time_ns()}')
        time.sleep(2)
    else:raise RuntimeError(label)
