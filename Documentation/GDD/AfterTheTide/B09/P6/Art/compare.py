"""Check the same crossing and laundry frames from three runs of the player."""
import csv,sys,shutil
from pathlib import Path
import numpy as np
from PIL import Image
out=Path(sys.argv[1]);runs=[Path(a) for a in sys.argv[2:]]
def sequence(folder):
    with (folder/'Cameras.csv').open() as f:
        return {r['tick']:r for r in csv.DictReader(f) if r['section'] in ['Bay','Laundry']}
sets=[sequence(run) for run in runs]
assert len(sets)==3 and all(s.keys()==sets[2].keys() for s in sets)
for t in sets[2]:
    for q,s in enumerate(sets):
        assert int(s[t]['detail'])==q
        for key in ('roll','x','y','z','fov','section'):
            assert s[t][key]==sets[2][t][key]
        im=Image.open(runs[q]/(s[t]['image']+'.jpg'))
        assert im.size==(960,540) and np.array(im).std()>5
print('PASS',len(sets[2]),'aligned frames per quality, including the crossing and laundry')
for q,s in enumerate(sets):
    shutil.copyfile(runs[q]/'Cameras.csv',out/'QA'/('Detail'+str(q)+'.csv'))
    for key,t in [('Bank','14796'),('Window','15894')]:
        if key=='Bank':assert abs(float(s[t]['roll']))>40
        shutil.copyfile(runs[q]/(s[t]['image']+'.jpg'),out/'Views'/(key+str(q)+'.jpg'))
print("PASS six route images")
