"""Cross-check the door controls, continue path and fixed-camera stair exposure."""
from pathlib import Path
import csv
import re
import sys
import numpy as np
from PIL import Image

root = Path(sys.argv[1])


def checked(run):
    d = root/run
    log = (d/'run.log').read_text()
    assert (d/'meta.txt').read_text().startswith('rc=0 ')
    assert '[Tour] PASS' in log and '[Record]' not in log
    assert not re.search(r'\[Tour\] FAIL|focus=lost|focus=False|reason=paused|^Shader error|Exception:',log,re.M)
    return log


def save(name, rows):
    with (root/name).open('x', newline='') as stream:
        out = csv.DictWriter(stream,fieldnames=list(rows[0]))
        out.writeheader()
        out.writerows(rows)


upper = []
for name in ('terraces','ridge'):
    log = checked(name)
    assert 'probe middle room=(-10.70, -2.22, 8.24) grounded=True' in log
    assert 'step look 92 17' in log and 'fov=75 ' in log
    assert len(list((root/name).glob('*.png')))==29
    with Image.open(root/name/'middle.png') as image:
        assert image.size==(1920,1080)
        pixels = np.asarray(image.convert('RGB'),float)
    # Central strip of the upper flight; use the same coordinates in both renders.
    crop = pixels[600:700,880:1040] @ [.2126,.7152,.0722]
    upper.append(dict(view=name,mean=round(crop.mean(),2),
                      rowSpan=round(np.ptp(np.percentile(crop.mean(axis=1),[10,90])),2)))
assert 'probe boxes' in checked('boxes')
rows = []
for run in ('previous','return','quiet'):
    log = checked(run)
    quiet = run=='quiet'
    assert log.count('[V20Repeat]')==2 and log.count('[V20Door]')==2
    assert ('route=straight reduced=True' in log if quiet else 'route=angle reduced=False' in log)
    yaw = 0 if quiet else 17
    assert f'yaw={yaw}.0 pitch=10.0' in log
    err = ''
    if not quiet:
        assert '[V20Continue] scene=Level_C7_Opera' in log
        assert '[V20Continue] scene=Level_ParadoxSanctuary' in log
        err = float(re.search(r'\[V20Restore\] error=([\d.]+) districts=1 grounded=True',log)[1])
        assert err<=.65 and (root/run/'afterContinue.png').is_file()
    for n,partner,light in ((1,'Socket_FOY_Main','Foyer'),(2,'Socket_STREET_S','Street')):
        repeat = re.search(rf'\[V20Repeat\] pass={n} second=(\w+)',log)[1]
        assert repeat in ('Busy','NoChange')
        target = f'[V20Door] pass={n} partner={partner} light={light} spill=True dust={not quiet} sound={n==2} volume='
        vol = float(log.split(target,1)[1].splitlines()[0])
        assert (vol==0 if n==1 else vol>0)
        rows.append(dict(run=run,go=n,repeat=repeat,partner=partner,light=light,spill=True,
                         dust=not quiet,cartVolume=vol,yaw=yaw if n==2 else '',
                         courtErrorM=err if n==2 else ''))
save('upper.csv',upper)
save('review.csv',rows)
