"""Recheck per-run evidence and summarize accepted trials. Separate peaks from the first street frame."""
from device import info,rows,table,ensure
import re,json,sys,statistics as st
from pathlib import Path

def street(d):
    log=(d/'run.log').read_text(encoding='utf8',errors='replace')
    line=next(x for x in log.splitlines() if x.startswith('[V12Opera] firstFrame '))
    handoffs=' '.join(x for x in log.splitlines() if x.startswith('[FrameTimes] handoff scene=Level_ParadoxSanctuary '))
    marks=dict(re.findall(r'(\w+)=([.\d]+)',line+' '+handoffs))
    r={k:float(marks[k]) for k in ['prepareMs','activationToLoadMs','movementReadyMs','firstFrameMs','unityAllocatedMiB','startToMainEndMs','frameEndToNextUpdateMs']}
    f=rows(d/'trace22.csv')
    i=next(i for i,t in enumerate(f) if int(t['frame'])==int(marks['frame']))
    ensure(int(f[i]['frame'])==int(marks['firstCameraFrame'])+1,marks)
    r['firstDelta']=float(f[i]['ms'])
    ensure(abs(r['firstDelta']-float(marks['unscaledDtMs']))<.11,line)
    elapsed=0
    after=[]
    for frame in f[i+1:]:
        after.append(float(frame['ms']))
        elapsed+=after[-1]
        if elapsed>=5000:break
    ensure(elapsed>=5000,'short follow-up')
    r.update(next5peak=max(after),next5over33=sum(x>33.3 for x in after),next5p95=sorted(after)[int(.95*len(after))])
    return r

def summarize(dest):
    groups={}
    crossings=[]
    action=dest.name=='action'
    for entry in rows(dest/'results.csv'):
        d=dest/entry['run']
        result=info(d.resolve(),'time')
        ensure(result==json.loads((d/'validated.json').read_text()),d)
        result['run']=d.name
        if result['route'] in ('ch7','passage'):
            result.update(street(d))
            crossings.append(result)
        groups.setdefault(result['profile' if action else 'route'],[]).append(result)
    out=[]
    for label,runs in groups.items():
        ensure(len(runs)==3,label)
        fields=['p50','p95','p99','peak']
        if action:fields+=['firstDelta','next5peak','next5p95','movementReadyMs','firstFrameMs','unityAllocatedMiB']
        result={k:round(st.median(r[k] for r in runs),4) for k in fields}
        result.update(over33=sum(r['over33'] for r in runs),over50=sum(r['over50'] for r in runs),peaks=' '.join(str(round(r['peak'],2)) for r in runs))
        out.append(dict(label=label,**result))
        print(label,result)
    if not action:ensure(len(out)==6,len(out))
    table(dest/'summary.csv',out)
    table(dest/'street.csv',crossings)

if __name__=='__main__':
    for arg in sys.argv[1:]:summarize(Path(arg))
