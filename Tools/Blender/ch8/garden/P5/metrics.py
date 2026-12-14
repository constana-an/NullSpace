"""Report action frame through the next 29 frames, using unscaled wall time."""
from pathlib import Path
import math,sys,collections
def summary(folder):
    folder=Path(folder)
    frames={int(i):float(dt) for i,dt in (line.split() for line in (folder/'frames.tsv').read_text().splitlines())}
    groups=collections.defaultdict(set)
    for line in (folder/'events.tsv').read_text().splitlines():
        i,label=line.split('\t')
        event=label.split()[0]
        key={'borrow A Bridge':'first','step H Garden':'cross'}.get(label,event)
        if key in ('first','replace','return','moon-preview','cross'):
            groups[key].update(range(int(i),int(i)+30))
    for key in ('first','replace','return','moon-preview','cross'):
        times=sorted(frames[i] for i in groups[key])
        assert times,key
        print(folder.name,key,len(times),f'{times[math.ceil(len(times)*.95)-1]:.2f}',f'{max(times):.2f}',sep='\t')
for d in sys.argv[1:]:
    summary(d)
