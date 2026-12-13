from pathlib import Path
import json,sys
o,h,f=map(Path,sys.argv[1:])
def write(key,data):
    path=o/'routes'/(str(key)+'.json')
    if path.exists():
        assert path.read_text()==data
    else:
        with path.open('x') as out:out.write(data)
walk=(h/'routes/ch3.json').read_text().replace('pan19','pan22').replace('start19','start22')
write('walk',walk)
steps=json.loads(walk)['steps']
end=steps.index("expect room Room_H")
write('short',json.dumps({'steps':steps[:end+1]+['wait 1','expect nofall']},indent=2))
for i in range(17,29):
    name=('extra' if i in [24,25,27] else 'film')+str(i)
    write(i,(h/'routes'/(name+'.json')).read_text())
for k in ['ticket','edge','hatch','film','cut-bench']:
    write('cut' if k=='cut-bench' else k,(f/(k+'.json')).read_text())

shadow=json.loads((o/'routes/23.json').read_text())['steps']
shadow[shadow.index('shot back')+1:shadow.index('shot back')+1]=['wait 1.2','probe delayed','shot delayed']
write('shadow',json.dumps({'steps':shadow},indent=2))
