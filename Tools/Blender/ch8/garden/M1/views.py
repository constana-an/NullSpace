from pathlib import Path
import json,sys,shutil
w=Path(sys.argv[1]);d=Path(sys.argv[2])
views=json.loads((w/'Tools/Blender/ch8/garden/cameras.json').read_text())
anchors=dict(ENTRY=(-21,0,-16),BAMBOO=(-21,0,-4),GALLERY=(-6,0,10),LAKE=(0,0,-7),GATE=(21.2,4,12),STUDY=(23.4,8,19.6))
for s in views['shots']:
    for k,a in zip('xyz',anchors[s['room'][5:]]):s['eye'][k]+=a
    if s['name']=='C8_frame':s['eye']['z']=18.15
    if s['name']=='C8_slide':s['yaw']=8
    if s['name']=='C8_ring':s['pitch']=0
    s.update(scene=1,local=False)
    shutil.copy(w/s['ref'],d/'review')
for name,scene,eye,yaw,pitch in [
 ('align',1,(-1.77,1.65,-14.6),7,-4),('joined',2,(-1.77,1.65,-14.6),7,-4),
 ('summit',3,(23.4,9.65,20.8),0,-7),('return',3,(23.4,9.65,26),180,-6),
 ('stone',4,(-9,1.65,0),90,-9),('night',5,(0,1.65,-4),0,3),
 ('outer',6,(0,1.65,-51),0,2),('survey',1,(22,31,-32),-34,-40)]:
    views['shots'].append(dict(name=name,scene=scene,eye=dict(zip("xyz",eye)),yaw=yaw,pitch=pitch))
(d/'art/Views.json').write_text(json.dumps(views,indent=2))
