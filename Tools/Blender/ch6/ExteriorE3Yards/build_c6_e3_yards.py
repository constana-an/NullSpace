"""C6-E3 院子组：仅可视几何，米制，Blender (x,z,y) → Unity (x,y,z)。"""
import bpy,bmesh,json,math,random
from pathlib import Path
from mathutils import Vector
P=Path(__file__).resolve().parent
O=P/'FBX';O.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene;S.unit_settings.system='METRIC';bpy.context.preferences.filepaths.save_version=0
colors={
 'Snow':'E4EBF2','SnowSide':'C5D4E4','Cedar':'563C30','WoodEnd':'AF896B','WoodEdge':'856752',
 'Bamboo':'879568','BambooNode':'697A50','Iron':'4A535D','Stone':'7C8A9B','StoneCool':'959FAF',
 'Pine':'516D66','PineDark':'354F51','Paper':'F5C58D','Indigo':'525E77','Rope':'9B8866'}
cedar='../SnowInnC6/Textures/T_PG_Cedar.png';stone='../SnowInnC6/Textures/T_PG_VolcanicStone.png'
grain='../SnowInnExteriorE1/Textures/T_E1_SnowGrain.png'
base={k:(cedar if k in ('Cedar','WoodEdge','WoodEnd','Bamboo','BambooNode') else stone if k in ('Stone','StoneCool') else grain) for k in colors}
mats={}
for k,h in colors.items():
 m=bpy.data.materials.new('M_E3_'+k);m.use_nodes=True;rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)];rgb=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb]
 m.diffuse_color=(*rgb,1);bs=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED');bs.inputs['Base Color'].default_value=(*rgb,1);bs.inputs['Roughness'].default_value=.73
 if k=='Paper':bs.inputs['Emission Color'].default_value=(*rgb,1);bs.inputs['Emission Strength'].default_value=.65
 mats[k]=m
reports={}; objs=[]
def frac(v):return v-math.floor(v)
class Build:
 def __init__(self,name):self.name='SM_E3_'+name;self.v=[];self.f=[];self.ks=[]
 def add(self,vs,fs,ks):
  o=len(self.v);self.v+=list(vs);self.f += [tuple(o+i for i in f) for f in fs];self.ks += [ks]*len(fs) if isinstance(ks,str) else list(ks)
 def box(self,x,y,z,w,d,h,k,b=.02,ang=0):
  b=min(w*.18,d*.18,h*.19,b)
  ring=[(-w/2+b,-d/2),(w/2-b,-d/2),(w/2,-d/2+b),(w/2,d/2-b),(w/2-b,d/2),(-w/2+b,d/2),(-w/2,d/2-b),(-w/2,-d/2+b)]
  c=math.cos(ang);s=math.sin(ang)
  vs=[(x+a*c-t*s,y+a*s+t*c,z+Z) for Z in (-h/2,h/2) for a,t in ring]
  self.add(vs,[tuple(reversed(range(8))),tuple(range(8,16))]+[(i,(i+1)%8,(i+1)%8+8,i+8) for i in range(8)],k)
 def rod(self,a,b,r,s,k,end=None,n=8,rough=0):
  a=Vector(a);b=Vector(b);q=(b-a).to_track_quat('Z','Y')
  vs=[tuple(c+q@Vector((R*(1+rough*math.sin(i*4.3))*math.cos(i*math.tau/n),R*(1+rough*math.sin(i*4.3))*math.sin(i*math.tau/n),0))) for c,R in ((a,r),(b,s)) for i in range(n)]
  self.add(vs,[tuple(reversed(range(n))),tuple(range(n,2*n))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)],([end or k]*2+[k]*n))
 def lump(self,x,y,z,w,d,h,k,seed=0,N=10):
  rng=random.Random(seed);z+=(seed%13-6)*.0011;fac=[rng.uniform(.86,1.15) for _ in range(N)]
  pts=[]
  for r,H in ((.55,0),(1,.22),(.88,.62),(.47,.91)):
   for i in range(N):
    a=math.tau*i/N;rr=r*fac[i];pts.append((x+(math.cos(a)*w*.5*rr)+(.09*w*H),y+math.sin(a)*d*.5*rr,z+h*H*(1+rng.uniform(-.05,.05))))
  pts.append((x+w*.13,y-d*.04,z+h))
  fs=[tuple(reversed(range(N)))]
  for j in range(3):
   for i in range(N):
    q=(i+1)%N;fs.append((j*N+i,j*N+q,(j+1)*N+q,(j+1)*N+i))
  for i in range(N):fs.append((3*N+i,3*N+(i+1)%N,4*N))
  self.add(pts,fs,k)
 def export(self):
  me=bpy.data.meshes.new(self.name);me.from_pydata(self.v,[],self.f);me.update()
  ob=bpy.data.objects.new(self.name,me);S.collection.objects.link(ob); objs.append(ob)
  mks=list(dict.fromkeys(self.ks));[me.materials.append(mats[k]) for k in mks]
  for f,k in zip(me.polygons,self.ks):f.material_index=mks.index(k)
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
  uv=me.uv_layers.new(name='UVMap')
  for f in me.polygons:
   axis=max(range(3),key=lambda j:abs(f.normal[j]));ix,jx=[i for i in range(3) if i!=axis]
   for li in f.loop_indices:
    a=me.vertices[me.loops[li].vertex_index].co;uv.data[li].uv=(a[ix]*.46,a[jx]*.46)
  bpy.ops.object.select_all(action='DESELECT');ob.select_set(True);bpy.context.view_layer.objects.active=ob
  bpy.ops.export_scene.fbx(filepath=str(O/(self.name+'.fbx')),use_selection=True,object_types={'MESH'},use_triangles=True,apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,mesh_smooth_type='FACE',bake_anim=False,add_leaf_bones=False,path_mode='STRIP')
  me.calc_loop_triangles()
  bounds=[[round(F(p[i] for p in self.v),4) for i in (0,2,1)] for F in (min,max)]
  assert len(me.loop_triangles)<=4400,(self.name,len(me.loop_triangles))
  reports[self.name]={'triangles':len(me.loop_triangles),'boundsUnity':bounds,'materials':mks}
def shrub(m,x,y,z,scale,seed):
 rng=random.Random(seed)
 for i in range(8):
  a=i*2.4;R=scale*rng.uniform(.09,.32)
  q=(x+math.cos(a)*R,y+math.sin(a)*R,z+scale*rng.uniform(.05,.25))
  m.rod((x,y,z),q,max(.012,scale*.031),.009,'Cedar',n=6)
 for i in range(10):
  a=i*2.39;r=scale*rng.uniform(.13,.40)
  X=x+math.cos(a)*r;Y=y+math.sin(a)*r;Z=z+scale*rng.uniform(.11,.26)
  W=scale*rng.uniform(.28,.52);D=scale*rng.uniform(.25,.44);H=scale*rng.uniform(.21,.36)
  m.lump(X,Y,Z-scale*.09,W,D,H,'Pine' if i%4 else 'PineDark',i+seed,7)
  if i%3!=1:m.lump(X+.03*scale,Y,Z+H*.46,W*.82,D*.89,H*.56,'Snow' if i%4 else 'SnowSide',seed+i+19,7)
def rocks(m,x,y,z,s,seed):
 for i,(dx,dy,w,d,h) in enumerate(((0,0,1.07,.79,.50),(-.59,.05,.66,.49,.31),(.54,.09,.57,.47,.27))):
  m.lump(x+dx*s,y+dy*s,z-.04*s,w*s,d*s,h*s,'Stone' if i!=2 else 'StoneCool',seed+i,9)
  m.lump(x+(dx-.035)*s,y+(dy+.035)*s,z+h*.49*s,w*.88*s,d*.88*s,h*.58*s,'SnowSide',seed+i+19,9)
def stick_fence(m,x,y,z,w,scale=1):
 for i in range(13):
  X=x-w/2+i*w/12;z1=z+.32*scale+(i%4)*.026
  m.rod((X,y,z),(X+.016,y+.013,z1),.026,.024,'Bamboo' if i%3 else 'BambooNode',n=7)
 for zz in (.118,.25):
  m.rod((x-w/2-.08,y+.018,z+zz*scale),(x+w/2+.08,y+.018,z+zz*scale),.032,.029,'BambooNode',n=8)
 for xx in (x-w*.43,x+w*.43):
  for zz in (.118,.25):m.box(xx,y-.037,z+zz*scale,.066,.044,.041,'Rope',.007,ang=.08)
def lantern(m,x,y,z,s):
 # z is light centre. Rectangular cedar wall-lantern (no stone base, circle, pull or bronze bell).
 m.box(x,y,z,.317*s,.214*s,.264*s,'Paper',.022*s)
 for X in (-1,1):
  for Y in (-1,1):
   m.box(x+X*.148*s,y+Y*.099*s,z,.032*s,.031*s,.297*s,'Cedar',.007*s)
 for H in (-.15,.15):m.box(x,y,z+H*s,.36*s,.254*s,.038*s,'WoodEdge',.01*s)
 m.box(x,y,z+.190*s,.394*s,.276*s,.05*s,'Cedar',.016*s)
 m.lump(x+.007,y+.014,z+.206*s,.39*s,.257*s,.047*s,'Snow',13,10)
 m.rod((x,y,z+.17*s),(x,y,z+.35*s),.022*s,.028*s,'Iron',n=7)
# Lantern courtyard: north edge only, 0.10 m veranda. Distinct from western ritual lantern.
a=Build('SideLanternGallery')
for x in (-4.55,-2.16,.23):
 a.box(x,5.52,1.276,.15,.24,2.34,'Cedar',.028)
 a.box(x,5.52,.170,.23,.26,.145,'Stone',.025)
a.box(-2.16,5.51,2.33,5.12,.30,.164,'WoodEdge',.025)
a.box(-2.16,5.51,2.453,5.28,.48,.094,'Cedar',.023)
for k,x in enumerate((-4.29,-2.99,-1.62,-.43)):
 a.lump(x,5.51,2.488,1.51,.45,.14+.022*k,'Snow',13+k)
for x,z in ((-3.77,1.80),(-2.15,1.71),(-.88,1.89)):
 a.box(x,5.46,2.152,.064,.298,.035,'Iron',.006)
 lantern(a,x,5.32,z,1.04)
for x in (-4.10,-.23):
 a.rod((x,5.49,1.90),(x+(.36 if x<-3 else -.34),5.49,2.33),.051,.046,'Cedar',n=7)
shrub(a,-3.95,5.27,.10,.78,84);rocks(a,-2.57,5.36,.10,.73,63)
stick_fence(a,-1.07,5.29,.10,1.02)
a.export()
a=Build('SideEastBank')
rocks(a,3.86,5.38,.10,.82,49);shrub(a,4.77,5.36,.10,.78,17);shrub(a,5.45,5.42,.10,.67,33)
a.export()
# North wall mount. BFRONT footprints cover full room; lowest visible element y 1.48 m.
a=Build('BfrontWinterTools')
for x in (-2.35,-.72,.93):
 a.box(x,5.815,2.42,.117,.29,1.55,'Cedar',.017)
 a.box(x,5.842,1.689,.164,.255,.093,'Stone',.016)
a.box(-.72,5.802,2.96,3.61,.30,.16,'WoodEdge',.018)
a.box(-.72,5.706,2.46,3.79,.17,.10,'BambooNode',.015)
a.box(-.72,5.723,3.105,3.83,.43,.082,'Cedar',.025)
for x,i in ((-2.07,0),(-.89,1),(.34,2)):
 a.lump(x,5.72,3.124,1.39,.418,.137+.013*i,'Snow',43+i)
for x,z,d in ((-1.99,1.65,.15),(-1.10,1.58,.12),(.34,1.68,.18)):
 a.rod((x,5.636,2.50),(x+.30,5.642,z+.25),.033,.027,'WoodEdge',n=8)
 a.box(x+.30,5.632,z+.107,.24,d,.30,'Iron',.037,ang=.02)
 a.box(x+.26,5.572,z+.087,.26,.04,.085,'WoodEnd',.014)
 a.rod((x-.06,5.701,2.46),(x+.055,5.646,2.486),.024,.017,'Rope',n=7)
for x,y,z in ((-.45,5.70,2.54),(.84,5.74,2.533)):
 a.rod((x,y,z),(x,y,z+.195),.095,.105,'Cedar',n=11,end='WoodEdge')
 a.rod((x,y,z+.055),(x,y,z+.073),.107,.108,'Iron',n=11)
 a.rod((x,y,z+.147),(x,y,z+.161),.114,.115,'Iron',n=11)
a.box(.20,5.80,2.50,2.0,.28,.064,'Cedar',.014)
a.export()
# Firewood service yard. Wood grain layers, raised shelf and sheltered buckets, no path markers.
a=Build('ByardFirewood')
for x in (-2.84,-.51,1.79):
 a.box(x,5.57,1.104,.113,.11,2.04,'Cedar',.023)
 a.box(x,5.56,.157,.17,.17,.111,'Stone',.012)
a.box(-.53,5.28,.250,4.63,.75,.084,'WoodEdge',.018)
for x in (-2.81,-.48,1.78):a.box(x,5.28,.174,.126,.72,.121,'Cedar',.016)
a.box(-.53,5.55,1.81,4.76,.13,.145,'Cedar',.019)
a.box(-.53,5.53,2.145,4.55,.172,.038,'Cedar',.007)
for i in range(9):
 x=-2.78+i*.562
 a.box(x,5.32,2.20,.550,.87,.083,'WoodEdge',.019)
 a.lump(x,5.36,2.227,.63,.82,.13+(i%4)*.017,'Snow',i+94)
rng=random.Random(602)
for row,N in enumerate((10,10,9,9,8)):
 for i in range(N):
  x=-2.60+i*.202+(row%2)*.087+rng.uniform(-.008,.008);z=.377+.161*row+rng.uniform(-.007,.007);r=rng.uniform(.106,.125)
  a.rod((x,4.975+.039*row+.012*(i%2),z),(x,5.50+.027*(i%3)+.011*row,z),r,r*.935,'Cedar',end='WoodEnd',n=9,rough=.09)
for x,s in ((.44,.84),(1.14,1.07)):
 y=5.36;z=.29
 a.rod((x,y,z-.009),(x,y,z+.43*s),.214*s,.237*s,'Cedar',n=15)
 for i in range(13):
  t=i*math.tau/13;u=x+math.cos(t)*.255*s;v=y+math.sin(t)*.192*s
  a.box(u,v,z+.232*s+(i-6)*.0006,.104*s,.058*s,.46*s,'WoodEdge' if i%4==0 else 'Cedar',.015,ang=t+math.pi*.5)
 a.rod((x,y,z+.153*s),(x,y,z+.197*s),.269*s,.271*s,'Iron',n=15)
 a.rod((x,y,z+.35*s),(x,y,z+.386*s),.276*s,.279*s,'Iron',n=15)
 a.lump(x+.013,y,z+.408*s,.485*s,.40*s,.13*s,'Snow',int(s*77))
a.export()
a=Build('ByardSnowRack')
stick_fence(a,4.55,5.62,.10,2.4,1.22)
shrub(a,4.69,5.31,.10,.66,94);rocks(a,5.53,5.44,.10,.64,11)
a.export()
# Main yards, far from player center, door throats, and all ice and snowwall.
a=Build('YardWestShrubBank')
for (x,y,s,i) in ((-9.16,-4.42,1.16,213),(-9.19,-5.72,.78,127),(-9.24,-3.15,.69,65)):shrub(a,x,y,0,s,i)
rocks(a,-9.23,-4.93,0,.82,20);a.export()
a=Build('YardNorthPebbles')
rocks(a,-6.23,9.15,0,1.01,23);shrub(a,-5.0,9.21,0,.91,6);shrub(a,-7.09,9.34,0,.72,12);a.export()
a=Build('CourtEastShrubBank')
for (x,y,s,i) in ((9.14,4.6,1.16,64),(9.26,5.78,.81,42),(9.23,6.67,.63,29)):shrub(a,x,y,0,s,i)
rocks(a,9.27,5.96,0,.62,49);a.export()
a=Build('CourtNorthPebbles')
rocks(a,6.44,9.18,0,.98,32);shrub(a,7.70,9.20,0,.91,56);shrub(a,5.39,9.34,0,.74,73);a.export()
# Write the shared report and recipes; source and exported geometry contain no colliders.
bpy.ops.wm.save_as_mainfile(filepath=str(P/'C6_E3_Yards.blend'),compress=True)
(P/'BuildReport.json').write_text(json.dumps(reports,ensure_ascii=False,indent=2)+'\n')
recipe={'materialRecipes':{'M_E3_'+k:dict(baseColorSRGB='#'+h,smoothness=.22 if k=='Iron' else .09,metallic=.11 if k=='Iron' else 0,emissionMultiplier=.51 if k=='Paper' else 0,baseMap=base[k]) for k,h in colors.items()}}
(P/'Materials.json').write_text(json.dumps(recipe,ensure_ascii=False,indent=2)+'\n')
print('C6 E3 YARDS READY',list(reports),sum(a['triangles'] for a in reports.values()))
