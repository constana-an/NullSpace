"""C6-E2 外景：Blender XY 对应 Unity 房间 XZ，Z 是高度。只产出美术网格。"""
import json,math,random
from pathlib import Path
import bpy,bmesh
from mathutils import Vector
from mathutils.bvhtree import BVHTree
P=Path(__file__).resolve().parent
OUT=P/'FBX';OUT.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
S=bpy.context.scene;S.unit_settings.system='METRIC'
palette={'Snow':'E4EBF2','SnowSide':'D3DFE9','BlueShadow':'BCCFDE','Slate':'8795A2','SlateCool':'788A9A','BambooStem':'89A47D','Needle':'527D73','Leaf':'83B29A','LeafDark':'6E9F87','Bark':'756559','SnowCap':'EFF4F6','CrownLift':'8794A8','LeafFill':'4B7463'}
mats={}
for k,s in palette.items():
 m=bpy.data.materials.new('M_E2_'+k);m.use_nodes=True
 rgb=tuple(int(s[i:i+2],16)/255 for i in (0,2,4));rgb=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb)
 m.diffuse_color=(*rgb,1);p=m.node_tree.nodes.get('Principled BSDF');p.inputs['Base Color'].default_value=(*rgb,1);p.inputs['Roughness'].default_value=.88
 mats[k]=m
results={}
class Mesh:
 def __init__(self,n): self.n='SM_E2_'+n; self.v=[];self.f=[];self.k=[];self.sm=[]
 def add(self,v,f,k,sm=False):
  off=len(self.v);self.v+=v;self.f += [tuple(i+off for i in face) for face in f];self.k+=([k]*len(f) if isinstance(k,str) else k)
  self.sm += [sm]*len(f)
 def grid(self,v,nu,nv,k,smooth=True):
  self.add(v,[(i*nv+j,(i+1)*nv+j,(i+1)*nv+j+1,i*nv+j+1) for i in range(nu-1) for j in range(nv-1)],k,smooth)
 def rod(self,a,b,r1,r2,k,n=7):
  a=Vector(a);b=Vector(b);q=(b-a).to_track_quat('Z','Y');v=[tuple(p+q@Vector((r*math.cos(i*math.tau/n),r*math.sin(i*math.tau/n),0))) for p,r in ((a,r1),(b,r2)) for i in range(n)]
  f=[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)];self.add(v,f,k,True)
 def leaf(self,a,b,w,k):
  a=Vector(a);b=Vector(b);d=(b-a);l=d.cross(Vector((0,0,1))).normalized()*w;c=a.lerp(b,.48);mid=c+Vector((0,0,w*.46))
  self.add([a,c+l,b,c-l,mid],[(0,1,4),(1,2,4),(2,3,4),(3,0,4)],k)
 def rounded(self,x,y,z,w,d,h,seed,k='Snow',stretch=1):
  n=16; layers=6;vv=[];ff=[]
  for j in range(layers):
   t=j/(layers-1); t=.015+.985*t
   for i in range(n):
    a=math.tau*i/n
    fr=1+.09*math.sin(3*a+seed)+.038*math.cos(5*a-seed)
    zz=(1-t*t)**1.78
    vv.append((x+w*.5*t*fr*math.cos(a)+h*.16*(1-t)*stretch,y+d*.5*t*fr*math.sin(a),z+h*zz*(1+.09*t*math.cos(a-seed))))
  ff.append(tuple(range(n)))
  for j in range(layers-1):
   for i in range(n):
    a=j*n+i;b=j*n+(i+1)%n;ff.append((a,a+n,b+n,b))
  self.add(vv,ff,k,True)
 def export(self):
  me=bpy.data.meshes.new(self.n);me.from_pydata(self.v,[],self.f);me.update()
  obj=bpy.data.objects.new(self.n,me);S.collection.objects.link(obj)
  keys=list(dict.fromkeys(self.k))
  for k in keys:me.materials.append(mats[k])
  uv=me.uv_layers.new(name='UVMap')
  for p,k,sm in zip(me.polygons,self.k,self.sm):
   p.material_index=keys.index(k);p.use_smooth=sm
   axes=[i for i in range(3) if i!=max(range(3),key=lambda j:abs(p.normal[j]))]
   for l in p.loop_indices:
    q=me.vertices[me.loops[l].vertex_index].co;uv.data[l].uv=(q[axes[0]]*.29,q[axes[1]]*.29)
  # Orient closed islands automatically; open snow strips explicit upward orientation.
  bpy.ops.object.select_all(action='DESELECT');obj.select_set(True);bpy.context.view_layer.objects.active=obj
  bpy.ops.export_scene.fbx(filepath=str(OUT/(self.n+'.fbx')),use_selection=True,object_types={'MESH'},use_triangles=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
  me.calc_loop_triangles();count=len(me.loop_triangles);assert count<=3000,(self.n,count)
  results[self.n]=count
  return obj

wall=Mesh('Court_SnowWall')
sections=[]
for i in range(72):
 x=-10.15+20.30*i/71
 crest=2.725+.078*math.sin(x*.64+.45)+.040*math.cos(x*1.43-.6)
 foot=.966+.061*math.cos(x*.58)+.037*math.sin(x*1.26)
 push=.045*math.sin(x*.41)
 row=[(-foot+push,-.05),(-foot*.97+push,.11),(-foot*.89+push,.26),(-.69+push,.56),(-.58+push,1.05),(-.51+push,1.78),(-.44+push,2.32),(-.34+push,crest-.16),(-.19+push,crest-.032),(.02+push,crest),(.23+push,crest-.046),(.38+push,crest-.16),(.49+push,2.31),(.55+push,1.77),(.60+push,1.0),(.71+push,.55),(.84+push,.25),(.94+push,.09),(foot+push,-.05)]
 sections.append((x,crest,row))
# x × cross-profile faces top toward +Z. End caps meet the side enclosure behind the visible joint.
pts=[(x,d,h) for x,_,row in sections for d,h in row]
n=len(sections[0][2]);wall.grid(pts,len(sections),n,['Snow']*((len(sections)-1)*(n-1)))
for idx,p in enumerate(wall.k):
 j=idx%(n-1);wall.k[idx]='CrownLift' if j in (8,9) else 'SnowCap' if 7<=j<=10 else 'Snow' if 4<=j<=13 else 'SnowSide'
for start in (0,(len(sections)-1)*n):
 cap=tuple(range(start,start+n));wall.f.append(tuple(reversed(cap)) if start else cap);wall.k.append('SnowSide');wall.sm.append(False)
wall.export()
bounds={'crest_min':min(t[1] for t in sections),'crest_max':max(t[1] for t in sections),'halfwidth':max(abs(d) for _,_,row in sections for d,_ in row)}
assert bounds['crest_min']>=2.6 and bounds['halfwidth']<=1.1,bounds

kerb=Mesh('Court_StoneKerb')
for i in range(13):
 x=-9.0+(i+.5)*11.4/13
 a=-9+i*11.4/13+(.008 if i else 0);b=-9+(i+1)*11.4/13-(.008 if i<12 else 0)
 ys=(-4.50,-4.20);vs=[(u,v,w) for w in (0,.552) for u,v in ((a,ys[0]),(b,ys[0]),(b,ys[1]),(a,ys[1]))]
 kerb.add(vs,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],'Slate' if i%3 else 'SlateCool')
 kerb.rounded(x,-4.35,.547,(b-a)*1.015,.298,.053,20+i,'Snow')
# 软雪网格也必须完全在原玩法石路缘包围盒内。
kerb.v=[(max(-9,min(2.4,x)),max(-4.5,min(-4.2,y)),max(0,min(.6,z))) for x,y,z in kerb.v]
assert all(abs((max(v[i] for v in kerb.v)-min(v[i] for v in kerb.v))-w)<.001 for i,w in enumerate((11.4,.3,.6)))
kerb.export()

drifts={
 'Court_WallFootNorth':[(-8.7,9.77,2.28,.94,.29),(-5.65,9.76,3.4,1.0,.24),(4.62,9.77,2.48,.932,.31),(8.45,9.82,2.65,1.08,.35)],
 'Court_WallFootSide':[(-9.75,2.42,.93,1.63,.19),(9.75,3.74,1.03,3.90,.34),(9.73,-1.79,1,2.65,.21),(-9.79,1.05,.91,1.23,.20)],
 'Yard_WallFootNorth':[(-8.74,9.78,2.35,.95,.27),(-4.08,9.83,3.12,.91,.29),(8.55,9.76,1.16,1.01,.32)],
 'Yard_WallFootSouth':[(-3.07,-9.78,1.19,1.02,.26),(3.32,-9.79,1.95,.92,.27),(5.9,-9.78,2.28,.98,.27)],
 'Yard_WallFootSide':[(-9.77,7.41,.94,2.88,.26),(9.78,-2.62,1.01,2.05,.23),(9.81,7.57,.95,2.39,.34)],
 # 近肩只在房壳外，不进入门口/踏面。远处保留 E1 遮挡脊的峰顶。
 'Gate_ForeShoulder':[(-7.45,-1.5,2.5,7.2,.68),(-1.4,-7.7,7.8,2.55,.64),(4.62,-8.45,3.25,3.15,1.14)],
 'Ledge_ForeShoulder':[(-4.6,.80,2.66,4.8,.72),(-2.96,5.0,3.5,1.62,.68),(.57,5.05,3.54,1.66,.49)],
}
for name,data in drifts.items():
 stale=OUT/('SM_E2_'+name+'.fbx')
 if stale.exists(): stale.unlink()
 for i,(x,y,w,d,h) in enumerate(data):
  m=Mesh(name+'_'+str(i+1))
  m.rounded(x,y,0,w,d,h,17+i,'Snow')
  m.export()

def snow_height(name,x,y):
 if name.startswith('Pond'):return None
 target='SM_E2_'+name.split('_')[0]+'_SnowRidge'
 with bpy.data.libraries.load(str(P/'C6E2_SnowRidges.blend')) as (src,dst):
  assert target in src.objects,target
  dst.objects=[target]
 mesh=dst.objects[0].data
 faces=[tuple(f.vertices) for f in mesh.polygons]
 tree=BVHTree.FromPolygons([p.co for p in mesh.vertices],faces,all_triangles=True)
 hit=tree.ray_cast(Vector((x,y,25)),Vector((0,0,-1)),40)[0]
 bpy.data.objects.remove(dst.objects[0],do_unlink=True)
 return None if hit is None else hit.z

def bough(m,center,angle,r,drop,accent):
 x,y,z=center;dx,dy=math.cos(angle),math.sin(angle)
 def v(a,b,h):
  return (x+dx*a-dy*b,y+dy*a+dx*b,z+h)
 verts=[v(0,0,0),v(.41*r,.31*r,-.32*drop),v(.92*r,.12*r,-drop),v(r,0,-.94*drop),v(.92*r,-.12*r,-drop),v(.41*r,-.31*r,-.32*drop),v(.48*r,0,.04*drop),v(.47*r,0,-.79*drop)]
 f=[];k=[]
 for i in range(6):
  j=(i+1)%6
  f.extend([(j,i,6),(i,j,7)])
  k.extend([('SnowSide' if accent and i in (0,1,4,5) else 'LeafFill' if i in (1,4) else 'Needle'),'Needle'])
 m.add(verts,f,k)

def trees(name,data):
 m=Mesh(name)
 for i,(x,y,z,h,w) in enumerate(data):
  hit=snow_height(name,x,y)
  if hit is not None:z=max(z,hit-.12)
  m.rod((x,y,z),(x+.12*w,y,z+h),w*.084,w*.014,'Bark',8)
  for j in range(3):
   z0=z+h*(.31+.184*j);R=w*(1-.18*j)
   for k in range(5):
    a=math.tau*(k+.22*j)/5;c=math.cos(a);s=math.sin(a)
    dx=x+w*.08*j/4;dy=y;Q=(dx+c*R*.61,dy+s*R*.61,z0-.09*h)
    bough(m,(dx,dy,z0+.16*h),a,R*1.33,h*.19,(j+k)%3==0)
  m.rod((x+.12*w,y,z+h*.72),(x+.12*w,y,z+h*1.06),w*.23,.006,'Needle',7)
 m.export()
trees('Gate_MidPines',[(x,y,-.15,h,w) for x,y,h,w in [(-10,-1.9,3.45,.9),(-11.3,-5.9,4.05,1.01),(-7.0,-10.1,3.45,.8),(-3.8,-11.15,3.26,.86),(.15,-11.0,2.60,.79),(4.5,-11,3.14,.90)]])
trees('Ledge_MidPines',[(x,y,-.19,h,w) for x,y,h,w in [(-6.1,-.5,3.35,.68),(-6.8,2.72,3.85,.7),(-5.1,5.33,3.2,.77),(-2.25,6.43,3.73,.71),(.56,6.85,3.45,.69)]])
trees('Pond_SnowPine',[(0,0,0,2.86,.72)])
def bamboo(name,seed):
 m=Mesh(name);rng=random.Random(seed)
 for i in range(6):
  h=rng.uniform(2.57,3.82);x,y=rng.uniform(-.31,.31),rng.uniform(-.30,.30);dx,dy=x*.97+rng.uniform(-.13,.13),y*.75+rng.uniform(-.09,.09)
  def center(z): return (x+dx*(z/h)**1.6,y+dy*(z/h)**1.45,z)
  # 一根连续的竹秆，竹节是管面凸环，不叠放端盖或共面圆片。
  rings=[(0,.034)]
  for seg in range(1,7):
   z=seg*h/7;r=.034-.0029*seg
   rings.extend([(z-.014,r),(z-.003,r*1.18),(z+.007,r*1.16),(z+.019,r*.97)])
  rings.append((h,.010))
  vs=[(x0+r*math.cos(k*math.tau/7),y0+r*math.sin(k*math.tau/7),z) for zz,r in rings for x0,y0,z in [center(zz)] for k in range(7)]
  faces=[];slots=[]
  for j in range(len(rings)-1):
   for k in range(7):
    q=(k+1)%7;faces.append((j*7+k,j*7+q,(j+1)*7+q,(j+1)*7+k))
    slots.append('LeafDark' if j%4==2 else 'BambooStem')
  m.add(vs,faces,slots,True)
  for j in range(4):
   f=.47+.139*j;a=math.tau*(j*.618+i*.151);c,s=math.cos(a),math.sin(a)
   p=center(f*h);length=rng.uniform(.33,.59)*(1-.075*j)
   tip=(p[0]+length*c,p[1]+length*s,p[2]+.16)
   m.rod(p,tip,.011,.004,'BambooStem',5)
   for k in range(5):
    t=k/5; q=Vector(p).lerp(Vector(tip),.23+t*.73); side=(-1)**k
    off=Vector((c*.19-s*.25*side,s*.19+c*.25*side,rng.uniform(-.15,.09)))
    m.leaf(q,q+off,.061+rng.uniform(0,.035),['Leaf','LeafFill','LeafDark','LeafFill','Needle'][(j+k)%5])
 m.export()
bamboo('Pond_BambooNorth',4721);bamboo('Pond_BambooSouth',8137)
bpy.ops.wm.save_as_mainfile(filepath=str(P/'C6E2_ExteriorDetails.blend'))
(P/'BuildReport.json').write_text(json.dumps({'triangle_counts':results,'court_wall_m':bounds},indent=2)+'\n')
