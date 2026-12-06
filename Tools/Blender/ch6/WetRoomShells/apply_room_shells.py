"""Register exact-size standalone chapter-6 shell art; never edits the level JSON."""
from pathlib import Path
import argparse,json,re
ap=argparse.ArgumentParser();ap.add_argument('--project',type=Path,default=Path(__file__).resolve().parents[4])
ap.add_argument('--report',type=Path);a=ap.parse_args();z=a.project
rel=Path('Assets/_Project/Art/Models/Parts');l=z/'Assets/_Project/Data/Levels/Level_C6_SnowInn.json'
data=json.loads(l.read_text());rooms={r['roomId']:r for r in data['rooms']}
art=z/'Assets/_Project/Data/Styles/ArtParts.json'
base=art.read_text();prefix='ArtPart_C6NightShell_';items=[];qa={}
for folder,kinds,pre in [('SnowInnWetRoomShells',['BATH','BATHG'],'WR'),('SnowInnFootprintCourtyards',['SIDE','BYARD'],'FY')]:
    d=json.loads((z/rel/folder/'QA.json').read_text())
    for name in kinds:
        r=rooms['Room_'+name];record=d[name]
        assert (record['floorMetres'],record['heightMetres'])==([r['size']['x'],r['size']['z']],r['size']['y'])
        assert record['renderMesh']['invalid']==0
        assert abs(record['walkSurfaceBlenderBounds'][1][2])<.00001
        model='SM_'+pre+'_'+name
        assert (z/rel/folder/(model+'.fbx')).is_file()
        if pre=='FY':
            assert r.get('footprints') and record['footprintFields']==[dict(id=f['id'],center=f['snow']['center'],size=f['snow']['size']) for f in r['footprints']]
        items.append({'levelId':data['levelId'],'roomId':'Room_'+name,'model':folder+'/'+model,
            'name':prefix+name,'hide':['Floor','Ceiling*','Wall_*'],
            'recipes':str(rel/folder/'Materials.json'),'position':{'x':0,'y':0,'z':0},
            'note':('exact room shell, open sky is render-only; preserve fitted north veranda, physics ceiling and all footprint mechanics'
                     if pre=='FY' else 'exact wet-room shell; preserve ice renderer, plates, portals, fixtures and all collision')})
        qa[name]=record
raw=''.join(line for line in base.splitlines(keepends=True) if prefix not in line)
m=re.search(r'(?m)^  \],\s*"swaps"\s*:',raw)
assert m
head=raw[:m.start()].rstrip().rstrip(',')
lines=',\n'.join('    '+json.dumps(row,ensure_ascii=False,separators=(', ',': ')) for row in items)
final=head+',\n'+lines+'\n'+raw[m.start():]
def user_entries(doc):return [x for x in json.loads(doc)['parts'] if not (x.get('name') or '').startswith(prefix)]
assert user_entries(final)==user_entries(base)
art.write_text(final)
if a.report:a.report.write_text(json.dumps(qa,indent=2)+'\n')
print('Registered',len(items),'fit visual shells; no logic/collision fields edited.')
