"""Plan Chapter 6 presentation changes without touching the level JSON or the generators.
Default is report only. --apply updates only this fitter's tagged entries in ArtParts.json.
"""
import argparse,json,math,re
from pathlib import Path
P=Path(__file__).resolve().parent
ap=argparse.ArgumentParser()
ap.add_argument('--project',type=Path,default=P.parents[3])
ap.add_argument('--apply',action='store_true')
ap.add_argument('--report',type=Path)
a=ap.parse_args()
project=a.project.resolve()
pa=Path('Assets/_Project/Art/Models/Parts')
fa=pa/'SnowInnEngawaFitted'
man=project/'Assets/_Project/Data/Styles/ArtParts.json'
lv=project/'Assets/_Project/Data/Levels/Level_C6_SnowInn.json'
level=json.loads(lv.read_text());lid=level['levelId'];rooms={r['roomId']:r for r in level['rooms']}
fits=json.loads((project/fa/'FittedMeasurements.json').read_text())['targets']
prefix='ArtPart_C6Fit_'
oldMasks={
    'SIDE':['Fixture_Veranda_SIDE'],
    'BYARD':['Fixture_Veranda_BYARD'],
    'POND':['Fixture_Gallery','FixtureEdge_Gallery*','POND_Gallery_Hinoki','POND_Gallery_Stone','POND_GalleryEave','POND_EaveRafters','POND_EaveSnowBanks']}
def V(x,y,z):return dict(x=round(x,6),y=round(y,6),z=round(z,6))
def entry(pack,key,room,pos,yaw=0,hide=None):
    e=dict(levelId=lid,roomId=room,model=pack+'/'+key,name=prefix+key,position=V(*pos),
        euler=V(0,yaw,0),recipes=str(pa/pack/'Materials.json'))
    if hide:e['hide']=hide
    for target in [project/pa/pack/(key+'.fbx'),project/e['recipes']]:
        if not target.is_file():raise ValueError(target)
    return e
entries=[]
for s in fits:
    if s['thick']:
        f=next(f for f in rooms[s['room']]['fixtures'] if f['id']==s['fixture'])
        assert (f['size']['x'],f['size']['z'],f['size']['y'])==(s['length'],s['depth'],s['thick'])
        assert (f['center']['x'],f['center']['z'])==tuple(s['center']) and abs(f['center']['y']+.5*f['size']['y']-s['height'])<1e-6
    e=entry(fa.name,Path(s['file']).stem,s['room'],(s['center'][0],s['height'],s['center'][1]),0,oldMasks.get(s['name']))
    e['note']='Veranda visual only, precise existing fixture top. Keep all door frames, collision, membranes, float, floor and screen.'
    entries.append(e)

# Explicit quiet positions only; measurements and test focus are recorded for each scheduled prop.
packs={
'SnowInnTrailDressing':'DescentTrailDressing',
'SnowInnThresholdDressing':'InnThresholdDressing',
'SnowInnOnsenGuestroom':'OnsenGuestroomDressing',
'SnowInnRotenburoKit':'RotenburoModularKit'}
schedules=[
('SM_TD_DescentCairn','Room_DESCENT',2.47,-7.86,0,.79,None,'Outside village exit trigger and the stairs.'),
('SM_ITD_GenkanBench','Room_BATH',3.41,-4.26,0,1,None,'South wall outside all door approaches.'),
('SM_ITD_CedarFirewoodRack','Room_STOREF',2.14,-1.97,180,.93,None,'Southeast corner clear of the Steam door and south path.'),
('SM_ITD_TsukubaiBasin','Room_BATH',-3.17,-4.09,0,.92,None,'Quiet southwest corner.'),
('SM_OG_PoolsideLinenStand','Room_BATH',2.73,4.17,0,1,None,'North wall east of the north doorway.'),
('SM_OG_RinseStationSet','Room_BATH',-.73,3.32,0,.96,None,'Beside the bath wall, apart from the north doorway.'),
('SM_OG_BathAmenityTray','Room_BATH',-.67,4.46,0,1,None,'Floor tray below the north wall.'),
('SM_OG_HinokiPrivacyScreen','Room_BATH',3.96,2.56,0,.92,None,'Quiet niche; not across a puzzle transition.'),
('SM_OG_TatamiFuton','Room_GUESTC',3.25,2.79,0,.97,None,'Northeast corner clear of the two shoji.'),
('SM_OG_ChabudaiTeaSet','Room_GUESTC',1.16,.79,0,.93,None,'Beyond the approach to the south door and west door.'),
('SM_OG_TansuLatticeCabinet','Room_GUESTC',-3.05,3.46,0,.96,None,'Northwest wall clear of the lamp socket.'),
('SM_OG_TokonomaPanel','Room_GUESTC',-2.87,-3.40,180,.96,None,'Southwest display, away from the red door.'),
('SM_RF_WinterBambooPlanter','Room_SIDE',-6.09,5.50,0,.65,'Veranda_SIDE','End of veranda, off the snow footprint plane.'),
]
def touching(u,v,buffer=0):
    return u[0]<v[2]+buffer and u[2]>v[0]-buffer and u[1]<v[3]+buffer and u[3]>v[1]-buffer
def support(r,fid):
    f=next((f for f in r.get('fixtures',[]) if f['id']==fid),None)
    return f['center']['y']+f['size']['y']/2 if fid else 0
def bounds(q,X,Z,yaw,s):
    low,hi=q
    t=math.radians(yaw)
    cs,si=math.cos(t),math.sin(t)
    # Conservatively test both exporter handedness variants for asymmetric third-party bounds.
    keys=[]
    for xx in (low[0],hi[0],-low[0],-hi[0]):
        for yy in (low[1],hi[1],-low[1],-hi[1]):
            keys.append((X+s*(xx*cs+yy*si),Z+s*(-xx*si+yy*cs)))
    return (min(x for x,z in keys),min(z for x,z in keys),max(x for x,z in keys),max(z for x,z in keys))
def zones(r):
    W,D=r['size']['x']/2,r['size']['z']/2
    for item in r.get('doors',[])+r.get('shoji',[]):
        wall=item['wall'];h=item.get('width',2.2)/2+.16;o=item.get('offset',0);depth=1.03
        if wall=='North':box=(o-h,D-depth,o+h,D)
        elif wall=='South':box=(o-h,-D,o+h,-D+depth)
        elif wall=='West':box=(-W,o-h,-W+depth,o+h)
        elif wall=='East':box=(W-depth,o-h,W,o+h)
        else:continue
        yield item.get('socketId',item.get('id','shoji')),box
    for item in r.get('lamps',[])+r.get('lampSockets',[]):
        p=item['position'];x,z=p['x'],p['z'];rad=.51
        yield item['id'],(x-rad,z-rad,x+rad,z+rad)
    for item in r.get('footprints',[]):
        p=item['snow']['center'];s=item['snow']['size'];x,z=p['x'],p['z']
        yield item['id'],(x-s['x']/2,z-s['z']/2,x+s['x']/2,z+s['z']/2)
    if level['goal']['roomId']==r['roomId']:
        p=level['goal']['center'];s=level['goal']['size']
        yield 'goal',(p['x']-s['x']/2,p['z']-s['z']/2,p['x']+s['x']/2,p['z']+s['z']/2)
allProps={}
for dest,src in packs.items():
    d=json.loads((P.parent/src/'MeshAndFBX_QA.json').read_text())
    for key,val in d.items():allProps[key]=(dest,val['source']['boundsMetres'])
decisions=[];accepted=[]
for key,room,x,z,rot,sc,fixture,note in schedules:
    dest,q=allProps[key];r=rooms[room];W=r['size']['x']/2;D=r['size']['z']/2
    b=bounds(q,x,z,rot,sc)
    y=support(r,fixture);reason=[]
    if b[0]<-W+.065 or b[1]<-D+.065 or b[2]>W-.065 or b[3]>D-.065:reason.append('room boundary')
    if y+(q[1][2]-q[0][2])*sc>r['size']['y']-.04:reason.append('ceiling')
    for name,k in zones(r):
        if touching(b,k,.04):reason.append(name)
    for oldroom,oldkey,k in accepted:
        if oldroom==room and touching(b,k,.055):reason.append(oldkey)
    for ident,rect in [(f['id'],(f['center']['x']-(f.get('size') or {'x':f.get('inner',.01)})['x']/2,
                                   f['center']['z']-(f.get('size') or {'z':f.get('inner',.01)})['z']/2,
                                   f['center']['x']+(f.get('size') or {'x':f.get('inner',.01)})['x']/2,
                                   f['center']['z']+(f.get('size') or {'z':f.get('inner',.01)})['z']/2)) for f in r.get('fixtures',[]) if f['id']!=fixture]:
        if touching(b,rect,.03):reason.append(ident)
    item=dict(asset=key,room=room,groundY=y,boundsXZ=b,scale=sc,expectedHeightMetres=(q[1][2]-q[0][2])*sc,note=note,decision='deferred' if reason else 'placed',conflicts=reason)
    decisions.append(item)
    if reason:continue
    e=entry(dest,key,room,(x,y-q[0][2]*sc,z),rot)
    e['model']='SnowInnEngawaFitted/Normalized/'+e['model']
    assert (project/pa/(e['model']+'.fbx')).is_file()
    e['scale']=V(sc,sc,sc);e['note']='C6 size audit: '+note
    entries.append(e);accepted.append((room,key,b))
ordered=set(p[0] for p in schedules)
for asset,(dest,b) in allProps.items():
    if asset not in ordered:
        reason=('Independent display bath set; current A/B water, approach and level fixtures do not match.'
                if dest=='SnowInnRotenburoKit' else
                'No non-conflicting anchor; avoid adding unmarked obstacles, duplicate scenery or false directional cues.')
        decisions.append(dict(asset=asset,decision='deferred',conflicts=[reason],sourceDimensionsMetres=[b[1][i]-b[0][i] for i in (0,2,1)]))
original=json.loads(man.read_text())
mask_names={name for e in entries for name in e.get('hide',[])}
assert not any(n.startswith('DoorFrame_') or n.startswith('StandingFrame_') for n in mask_names)
if a.apply:
    # Add only our one-line records, preserving formatting and concurrent edits elsewhere.
    raw=man.read_text()
    raw=''.join(line for line in raw.splitlines(keepends=True) if prefix not in line)
    mark=re.search(r'(?m)^  \],\s*"swaps"\s*:',raw)
    assert mark
    rows=',\n'.join('    '+json.dumps(e,ensure_ascii=False,separators=(', ',': ')) for e in entries)
    before=raw[:mark.start()].rstrip().rstrip(',')
    raw=before+',\n'+rows+'\n'+raw[mark.start():]
    result=json.loads(raw)
    assert [e for e in result['parts'] if not str(e.get('name','')).startswith(prefix)]==[e for e in original['parts'] if not str(e.get('name','')).startswith(prefix)]
    man.write_text(raw)
summary={'fittedVerandas':fits,'placementAudit':decisions,'entries':entries}
if a.report:a.report.write_text(json.dumps(summary,ensure_ascii=False,indent=2)+'\n')
print('fitted:',len(fits)-1,'placed props:',len(accepted),'deferred props:',len(decisions)-len(accepted))
for d in decisions:
    if d['asset'] in ordered:print(d['asset'],d['decision'],d['conflicts'])
