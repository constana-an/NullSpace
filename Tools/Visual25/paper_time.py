"""Compare 4 one-second buckets reported after F3 chapter completion, with recording disabled."""
import sys,json,re,time
from pathlib import Path
from device import ensure,start,write,table
p,root=map(lambda x:Path(x).resolve(),sys.argv[1:3])
(root/'rejected').mkdir(parents=True)
data=[]
for label in sys.argv[3:] or ['base1','study1','study2','base2','base3','study3']:
    ensure(label in ('base1','study1','study2','base2','base3','study3'),label)
    d=root/label
    for retry in range(3):
        (d/'profile').mkdir(parents=True)
        args=[str(p),'-level','Level_C3_F3_Origami','-operaCandidateProfile',str(d/'profile'),
              '-autoplay','-frametimes','-screen-width','1920','-screen-height','1080','-screen-fullscreen','0',
              '-monitor','1','-aa','smaa-high','-v22Sight','-v25Default','-v25Probe','-logFile',str(d/'run.log')]
        if label.startswith('study'):args+=['-v25Paper']+(['-v25Arc'] if 'arc' in root.name.lower() else [])
        write(d/'args.json',args)
        print(time.ctime(),label,retry,flush=True)
        try:
            start(d,args)
            log=(d/'run.log').read_text()
            ensure('[Autoplay] PASS all' in log and '[Scale25] screen=1920x1080 target=1920x1080 detail=Default' in log,'no pass')
            ensure(not re.search(r'focus=False|focus=lost|reason=paused|^Shader error|Exception:|^ERROR:|\[Record\]',log,re.M),'focus or error')
            ensure(('[V25Paper] restored' in log)==label.startswith('study'),'cutaway')
            ensure(('[V25Paper] raised' in log)==('arc' in root.name.lower() and label.startswith('study')),'arc')
            part=log.split('[Playtest] chapter_complete level=Level_C3_F3_Origami')[-1]
            ensure(len(part)<len(log) and 'rotations=3 connects=2 folds=2 cuts=1' in part,'wrong route')
            samples=re.findall(r'\[FrameTimes\] sec=(\d+) frames=(\d+) avgMs=([.\d]+) maxMs=([.\d]+)',part)[:4]
            ensure(len(samples)==4 and all(int(x[0])==int(samples[0][0])+i for i,x in enumerate(samples)),samples)
            frames=sum(int(s[1]) for s in samples)
            ensure(abs(sum(int(s[1])*float(s[2]) for s in samples)-4000)<=100,'incomplete clock coverage')
            row=dict(label=label,firstSec=samples[0][0],frames=frames,
                avg=round(sum(int(s[1])*float(s[2]) for s in samples)/frames,3),peak=max(float(s[3]) for s in samples),
                peaks=' '.join(s[3] for s in samples))
            print(row,flush=True)
            data.append(row)
            break
        except (ValueError,OSError) as exc:
            write(d/'failure.json',dict(reason=str(exc)))
            print('rejected',exc,flush=True)
            d.rename(root/'rejected'/f'{label}-{time.time_ns()}')
    else:raise RuntimeError(label)
table(root/'results.csv',data)
