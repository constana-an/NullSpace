"""Cross-check Unity's deltaTime against monotonic timestamps; no display-time inference."""
import sys
from pathlib import Path
import time

from measure import ORDER, SHOTS, check, save, table
from contact import sheet


def clocks(src, dst):
    rows=[]
    for sample in ORDER[:6]:
        d=src/sample
        actions, sections, _ = check(d)
        frames={int(r['frame']):r for r in table(d/'trace22.csv')}
        first=actions[0]['onset']
        sections.append(dict(segment='input',start=first,last=first+7))
        for region in sections:
            ids=range(region['start'],region['last']+1)
            elapsed=[float(frames[i]['t'])-float(frames[i-1]['t']) for i in ids]
            assert min(elapsed)>0
            long=[i for i,v in zip(ids,elapsed) if v>25]
            peak=ids[elapsed.index(max(elapsed))]
            rows.append(dict(sample=d.name,region=region['segment'],n=len(ids),wallMs=round(sum(elapsed),4),
                             peak=round(max(elapsed),4),peakFrame=peak,room=frames[peak]['room'],
                             over25=len(long),over33=sum(x>33.3 for x in elapsed),
                             longFrames=' '.join(map(str,long))))
    save(dst/'clocks.csv',rows)


def contacts(src,dst):
    for name,subset in [('first',SHOTS[:4]),('axis',SHOTS[4:9]),('landing',SHOTS[9:])]:
        paths=[src/'shots'/key/(view+'.png') for view in subset for key in ['control','study']]
        sheet(dst,name,paths,480)
        time.sleep(.5)


if __name__=='__main__':
    src,dst=map(lambda p:Path(p).resolve(),sys.argv[1:3])
    dst.mkdir()
    clocks(src,dst)
    contacts(src,dst)
