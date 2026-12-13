"""Measure encoded luma and vertical variation in a fixed crop of the return stairs."""
import csv
from pathlib import Path
import re
import sys
import numpy as np
from PIL import Image


def stairs(directory):
    log=(directory/'run.log').read_text()
    if '[Tour] PASS' not in log or 'fov=75 ' not in log:
        raise ValueError(directory)
    if not re.search(r'probe rise room=\(-13.36, -3.59, 8.24\) grounded=True',log):
        raise ValueError('Wrong foothold')
    if '[Tour] step look 90 14' not in log:
        raise ValueError('Wrong heading')
    with Image.open(directory/'rise.png') as im:
        if im.size!=(1920,1080):raise ValueError(im.size)
        pixels=np.asarray(im.convert('RGB'),dtype=float)
    crop=pixels[590:990,880:1040] @ [.2126,.7152,.0722]
    # The row means reduce texture noise along the step. Describe the strength
    # of light/dark separation, without treating it as a human readability score.
    rows=crop.mean(axis=1)
    return dict(view=directory.name,mean=round(crop.mean(),2),p10=round(np.percentile(rows,10),2),
                p90=round(np.percentile(rows,90),2),span=round(np.ptp(np.percentile(rows,[10,90])),2),
                darkest=round(np.mean(crop<10)*100,2))


if __name__=='__main__':
    result=[stairs(Path(arg)) for arg in sys.argv[1:]]
    out=csv.DictWriter(sys.stdout,fieldnames=list(result[0]))
    out.writeheader()
    out.writerows(result)
