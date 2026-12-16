"""R4 offline comparisons now include the original decorative frame, not just the structural vault and backing."""
import sys,math
from pathlib import Path
from collections import Counter
root=Path.cwd()
scope={}
base=Path(sys.argv[-2])
oldpath=root/'Tools/ArtAudit/ParadoxNaveR3/splay_rays.py'
s=oldpath.read_text()
cut=s.index("variants=[")
b=sys.argv[-1]
sys.argv[-1]=str(base)
exec(compile(s[:cut],str(oldpath),'exec'),scope)
sys.argv[-1]=b
bpy=scope['bpy'];Vector=scope['Vector'];BVHTree=scope['BVHTree']
at=scope['at'];remap=scope['position'];back=scope['bposition']
geom=scope['trees']
p2=[remap(p,.51,.055) for p in scope['vtx']]
pb=[back(p,.44,.049) for p in scope['bvtx']]
vault=BVHTree.FromPolygons(p2,scope['rows'])
mortar=BVHTree.FromPolygons(pb,scope['brows'])
geom=[(n,vault if n=='SM_PS_Sideways_Nave_Vault_Stone_Rings' else mortar if n=='SM_PS_Nave_Mortar_Backing' else tree) for n,tree in geom]
def open_mesh(path):
    before={o.as_pointer() for o in bpy.context.scene.objects}
    bpy.ops.import_scene.fbx(filepath=str(path),use_custom_normals=True)
    obj=[o for o in bpy.context.scene.objects if o.as_pointer() not in before and o.type=='MESH']
    assert len(obj)==1,obj
    o=obj[0]
    q=[o.matrix_world@x.co for x in o.data.vertices]
    return [Vector((-x.x,x.z,-x.y)) for x in q],[p.vertices[:] for p in o.data.polygons]
raw,faces=open_mesh(base.parent/'NaveReturn.fbx')
witness,ancestry=open_mesh(Path(b)/'R4Legacy23.fbx')
q=lambda p:tuple(round(x*1000) for x in p)
def mask(p,bay,j):
    x,y,z=p; z0=-20.106-1.976*bay; X=(-x-75.61)/17.76;Y=(y-14.62)/7.66
    phi=math.atan2(X,Y)
    return z0-1.082<=z<=z0+.139 and j*math.pi/32-.028<=phi<=(j+2)*math.pi/32+.028 and .953<=math.hypot(X,Y)<=1.055
ids={(i,j):{q(p) for p in witness if mask(p,i,j)} for i in (2,3) for j in (9,23)}
signatures=[tuple(map(lambda a:q(raw[a]),face)) for face in faces]
cases={
    'R3':[],
    'R4Quiet':[3], 'R4Splay':[3], 'R4Key':[3], 'R4Rhythm':[2,3], 'R4Arch':[3], 'R4ArchRhythm':[2,3]
}
eyes={'entry':Vector((-75.75,9.165,-22.88)), 'first-step':Vector((-81.21,9.165,-23.24)),
      'offset':Vector((-80.70,9.165,-23.59))}
for name,bays in cases.items():
    subsets=[ids[i,j] for i in bays for j in (9,23)]
    kept=[face for face,key in zip(faces,signatures) if not any(all(k in cut for k in key) for cut in subsets)]
    tree=geom+[('original visible trim',BVHTree.FromPolygons(raw,kept))]
    if bays:
        p,faces2=open_mesh(Path(b)/(name+'.fbx'))
        tree.append(('R4 authored section',BVHTree.FromPolygons(p,faces2)))
    for pos,eye in eyes.items():
        views={}
        for j in (9,23):
            angle=j*math.pi/32
            depth=-20.106-1.976*3
            hit=Counter()
            for i in range(11):
                for v in range(9):
                    target=at(angle+math.pi/16*(.06+.88*(i+.5)/11),depth-.947*(.06+.88*(v+.5)/9))
                    delta=target-eye
                    hits=[]
                    for n,g in tree:
                        x,_,k,d=g.ray_cast(eye,delta.normalized(),delta.length+55)
                        if k is not None: hits.append((d,n))
                    k=min(hits)[1] if hits else 'free sky/distance'
                    hit[k]+=1
            views[j]=dict(hit)
        print('frame-rays',name,pos,'upper',views[9],'lower',views[23])
print('[R4] fixed eye rays include geometry, original trim and candidate sections')
