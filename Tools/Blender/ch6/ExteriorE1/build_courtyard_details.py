"""C6-E1 庭院墙、雪庭细部和庭池植物。所有摆件为 ArtParts，无碰撞。"""
import bpy, math, random, json
from pathlib import Path
P=Path(__file__).resolve().parent
BASE=P.parents[3]
OUT=P/"FBX"
OUT.mkdir(exist_ok=True)
setdata=json.loads((BASE/"Assets/_Project/Data/Levels/Level_C6_SnowInn.json").read_text())
rooms={d["roomId"][5:]:d for d in setdata["rooms"]}
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
sc.unit_settings.system="METRIC"
T={
 "Ivory":"DAD4C5","Plaster":"C7C3C3","Mortar":"B9AEB0","Cedar":"584237",
 "Rafter":"776052","Tile":"53596B","TileBright":"657087","Snow":"DDE4EE",
 "Frost":"C2CBDD","Stone":"656C81","StoneLight":"848E9D","StoneDark":"474B5D",
 "Needle":"456B66","PineTip":"63827E","Bark":"634B3B","Warm":"F5D3A3",
 "Leaf":"5D8F76","Stem":"82906D",
}
mats={}
for key,val in T.items():
 m=bpy.data.materials.new("M_E1_"+key)
 m.use_nodes=True
 c=[int(val[i:i+2],16)/255 for i in (0,2,4)]
 ac=tuple(v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in c)
 m.diffuse_color=(*ac,1)
 bs=m.node_tree.nodes.get("Principled BSDF")
 bs.inputs["Base Color"].default_value=m.diffuse_color
 bs.inputs["Roughness"].default_value=.8
 if key=="Warm":
  bs.inputs["Emission Color"].default_value=m.diffuse_color
  bs.inputs["Emission Strength"].default_value=1.2
 mats[key]=m

class Mesh:
 def __init__(self,name): self.name=name; self.v=[]; self.f=[]; self.k=[]
 def add(self,v,f,k):
  offset=len(self.v)
  self.v += v; self.f += [tuple(i+offset for i in face) for face in f]; self.k += ([k]*len(f) if isinstance(k,str) else k)
 def box(self,x,y,z,w,d,h,k,angle=0):
  co,si=math.cos(angle),math.sin(angle)
  pts=[]
  for a,b,c in [(-1,-1,-1),(1,-1,-1),(1,1,-1),(-1,1,-1),(-1,-1,1),(1,-1,1),(1,1,1),(-1,1,1)]:
   a,b=a*w/2,b*d/2
   pts.append((x+a*co-b*si,y+a*si+b*co,z+c*h/2))
  self.add(pts,[(3,2,1,0),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],k)
 def hip(self,x,y,z,w,d,h,k):
  v=[(x+sx*w/2,y+sy*d/2,z) for sx,sy in ((-1,-1),(1,-1),(1,1),(-1,1))]
  v.extend([(x-w*.42,y,z+h),(x+w*.42,y,z+h)])
  self.add(v,[(3,2,1,0),(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4)],k)
 def boulder(self,x,y,z,w,d,h,seed,snow=True):
  rng=random.Random(seed); v=[]; n=8
  for zf,r in ((0,.72),(.25,1),(.72,.88),(1,.48)):
   for i in range(n):
    a=math.tau*i/n
    jitter=rng.uniform(.9,1.1)
    v.append((x+w*.5*r*jitter*math.cos(a),y+d*.5*r*jitter*math.sin(a),z+h*(zf+rng.uniform(-.05,.05))))
  f=[tuple(reversed(range(n)))]
  k=["StoneDark"]
  for l in range(3):
   for i in range(n):
    j=(i+1)%n
    a,b,c,e=l*n+i,l*n+j,(l+1)*n+j,(l+1)*n+i
    f.extend([(a,b,c),(a,c,e)])
    k.extend([rng.choice(["Stone","StoneLight","StoneDark"]) if not snow or l<2 else rng.choice(["Frost","Snow"])]*2)
  f.append(tuple(range(3*n,4*n)));k.append("Snow" if snow else "StoneLight")
  self.add(v,f,k)
 def export(self, write=True):
  me=bpy.data.meshes.new(self.name);me.from_pydata(self.v,[],self.f);me.update()
  ob=bpy.data.objects.new(self.name,me);sc.collection.objects.link(ob)
  keys=list(dict.fromkeys(self.k))
  for k in keys: me.materials.append(mats[k])
  uv=me.uv_layers.new(name="UVMap")
  for p,k in zip(me.polygons,self.k):
   p.material_index=keys.index(k)
   axes=[j for j in range(3) if j!=max(range(3),key=lambda j: abs(p.normal[j]))]
   for l in p.loop_indices:
    co=me.vertices[me.loops[l].vertex_index].co
    uv.data[l].uv=(co[axes[0]]*.24,co[axes[1]]*.24)
  tris=sum(len(p.vertices)-2 for p in me.polygons)
  assert tris<=3000,(self.name,tris)
  if not write: return ob
  bpy.ops.object.select_all(action="DESELECT");ob.select_set(True);bpy.context.view_layer.objects.active=ob
  bpy.ops.export_scene.fbx(filepath=str(OUT/(self.name+".fbx")),use_selection=True,object_types={"MESH"},use_triangles=True,
   apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",bake_space_transform=True,
   mesh_smooth_type="FACE",use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode="STRIP")
  print(self.name,tris,flush=True)
  return ob

def packed(name, objects):
 bpy.ops.object.select_all(action="DESELECT")
 for ob in objects: ob.select_set(True)
 bpy.context.view_layer.objects.active=objects[0]
 bpy.ops.export_scene.fbx(filepath=str(OUT/(name+".fbx")),use_selection=True,object_types={"MESH"},use_triangles=True,
   apply_scale_options="FBX_SCALE_UNITS",axis_forward="-Z",axis_up="Y",bake_space_transform=True,
   mesh_smooth_type="FACE",use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode="STRIP")
 print(name,sum(sum(len(p.vertices)-2 for p in ob.data.polygons) for ob in objects),flush=True)
 return objects

def walls(room):
 for side in ("North","South","East","West"):
  m=Mesh("SM_E1_"+room.title()+"_Wall"+side)
  horizontal=side in ("North","South")
  sign=1 if side in ("North","East") else -1
  # y in Blender is the N/S axis. Put the enclosure just past the room edges;
  # keep the socket approach clear for 1.35 m either side of each center.
  pos=10.17 if horizontal else 10.18
  end=10.30 if horizontal else 9.99
  doors=[d["offset"] for d in rooms[room]["doors"] if d["wall"]==side]
  openings=[(max(-end,o-1.30),min(end,o+1.30)) for o in doors]
  h=3.24
  def b(along,v,w,d,hh,k,offset=0):
   if horizontal: m.box(along,sign*(pos+offset),v,w,d,hh,k)
   else: m.box(sign*(pos+offset),along,v,d,w,hh,k)
  spans=sorted(set([-end,end]+[v for pair in openings for v in pair]))
  for j,(lo,hi) in enumerate(zip(spans,spans[1:])):
   mid=(lo+hi)/2; width=hi-lo
   gap=any(a+.001<mid<b-.001 for a,b in openings)
   if gap:
    b(mid,(2.63+h)/2,width-.025,.22,h-2.63,"Ivory")
    continue
   b(mid,h/2,width-.014,.24,h,"Plaster")
   b(mid,.31,width-.019,.38,.61,"StoneDark")
   b(mid,.62,width-.025,.41,.095,"Stone")
   n=max(1,round(width/1.67))
   for i in range(n):
    u=lo+(i+.5)*width/n; step=width/n
    b(u,1.86,step-.09,.065,2.36,["Ivory","Plaster","Ivory"][i%3],-.13)
    if i:
     b(lo+i*step,1.85,.095,.15,2.39,"Cedar",-.145)
  for o in doors:
   for s in (-1,1):
    b(o+s*1.36,1.51,.125,.30,3.00,"Cedar",-.13)
   b(o,2.746,2.66,.34,.132,"Cedar",-.12)
  cap=end if horizontal else end-.24
  b(0,3.255,cap*2,.51,.145,"Cedar")
  for j in range(15):
   u=(j-7)*(cap*2/15)
   # Segmented rounded profile, rather than paper panels or an unbroken dark strip.
   b(u,3.375,cap*2/15-.009,.78,.13,"TileBright" if j%4==0 else "Tile")
   b(u+.035,3.475,cap*2/15-.023,.65+.06*(j%3),.110+.017*(j%2),"Snow")
  for j in range(24):
   b((j-11.5)*end*2/24,3.17,.075,.64,.118,"Rafter")
  yield m.export()

def lantern():
 m=Mesh("SM_E1_YukiIshi")
 m.box(0,0,.07,.68,.57,.13,"StoneDark")
 m.box(0,0,.18,.49,.43,.092,"Stone")
 m.box(0,0,.38,.26,.22,.31,"Stone")
 m.box(0,0,.56,.51,.46,.09,"StoneLight")
 m.box(0,0,.72,.28,.265,.20,"Warm")
 for x in (-.155,.155):
  for y in (-.148,.148):
   m.box(x,y,.735,.055,.056,.22,"StoneDark")
 m.hip(0,0,.842,.65,.56,.19,"StoneDark")
 m.hip(.025,0,.975,.46,.405,.11,"Snow")
 return m.export()

def heaps(room):
 name="SM_E1_"+room.title()+"_SnowHeaps"
 objects=[]
 # COURT Drift3 sat on the night staff door (East, z -7.5; playtest 2026-12-07): now a small corner drift south of it.
 places={"COURT":[(-9.0,7.85,1.48,2.9,.29),(-7.45,9.1,2.4,1.19,.21),
    (8.86,7.88,1.4,3.32,.30),(9.2,-9.45,1.25,1.0,.2),(-9.1,-1.68,1.55,1.64,.22)],
  "YARD":[(-9.0,7.8,1.45,2.7,.26),(-7.93,8.9,1.95,1.41,.21),
    (8.9,-8.05,1.55,2.37,.27),(9.2,8.8,1.2,1.95,.23),(-8.54,-5.25,1.9,1.32,.16)]}
 for i,(x,y,w,d,z) in enumerate(places[room]):
  m=Mesh(name+"_Drift"+str(i));m.boulder(x,y,-.06,w,d,z,824+i,True);objects.append(m.export())
 return objects

def court_floor():
 m=Mesh("SM_E1_Court_SnowField")
 # Entire ArtParts floor stays below the ice surface; collision is the original plane.
 n=22;vs=[];fs=[];ks=[];rng=random.Random(220)
 for j in range(n+1):
  for i in range(n+1):
   x=-10.18+20.36*i/n;y=-10.18+20.36*j/n
   near=abs(y+5)<1.33 or (abs(x+8)<1.42 and y<-5.05) or (abs(x-4)<2.3 and abs(y+5)<1.8)
   z=-.037 if near else -.022+.013*math.cos(x*.48+y*.61)+.01*math.sin(1.75*x-y*.55)
   vs.append((x,y,z))
 for j in range(n):
  for i in range(n):
   a=j*(n+1)+i;b=a+1;c=a+n+2;d=a+n+1
   fs.extend([(a,b,c),(a,c,d)] if (i+j)%2 else [(a,b,d),(b,c,d)])
   k=rng.choices(["Snow","Frost"],weights=[93,7])[0];ks.extend([k,k])
 m.add(vs,fs,ks)
 return m.export()

def splitwall():
 m=Mesh("SM_E1_Court_DriftWall")
 m.box(0,0,1.294,20.00,1.001,2.594,"Frost")
 for j in range(15):
  x=(j-7)*1.392
  m.boulder(x,(j%4-1.5)*.03,2.49,1.40,.97,.235+(j%5)*.015,332+j,True)
 return m.export()

def courtstones():
 name="SM_E1_Court_StoneShoulder";objects=[]
 for i,(x,y,w,d) in enumerate([(-6.43,2.38,.98,.52),(-4.97,3.02,1.3,.61),(-3.10,3.18,1.64,.51),(-.8,3.91,.86,.58),(1.04,4.39,1.38,.74)]):
  m=Mesh(name+"_Flag"+str(i));m.boulder(x,y,-.055,w,d,.123,502+i,False);objects.append(m.export())
 return objects

def garden():
 m=Mesh("SM_E1_Pond_BambooCrown")
 rng=random.Random(284)
 for j in range(7):
  x=(j-3)*.156;r=(j%3-1)*.12;h=rng.uniform(1.07,1.70);lean=rng.uniform(-.14,.14)
  # stems wholly inside the existing raised side planter footprint
  m.box(x,r,h*.50,.037,.035,h,"Stem",j*.62)
  for i in range(3):
   z=h*(.56+i*.17); s=-1 if (i+j)%2 else 1; u=.13+.035*i
   m.add([(x,r,z-.03),(x+s*u,r-.063,z+.07),(x+s*(u+.135),r-.09,z+.025),(x+s*.11,r+.038,z+.016)],[(0,1,2,3),(3,2,1,0)],"Leaf" if i%3 else "PineTip")
 return m.export()

def yard_tread():
 m=Mesh("SM_E1_Yard_SweptTrack")
 rng=random.Random(73)
 vs=[]; fs=[]; ks=[]
 # 一条宽而连续的压雪色块，不是脚印。远离冰道、孤门和所有墙门。
 for i in range(9):
  y=-8.12+.53*i
  x=.35+.23*math.sin(i*.59)
  w=.59+.11*math.sin(i*1.7)
  vs.extend([(x-w,y,.026),(x+.08*rng.random(),y,.036),(x+w*.93,y,.024)])
 for i in range(8):
  a=i*3
  fs.extend([(a,a+1,a+4),(a,a+4,a+3),(a+1,a+2,a+5),(a+1,a+5,a+4)])
  ks.extend(["Frost","Frost","Frost","Snow" if i in (0,7) else "Frost"])
 m.add(vs,fs,ks)
 return m.export()

def pond_eaves():
 m=Mesh("SM_E1_Pond_PlatedEaves")
 for horizontal in (True,False):
  limit=8.24 if horizontal else 6.67
  for sign in (-1,1):
   if not horizontal and sign<0: continue  # 保留低窗一面原檐，避免 LEDGE 视线中的横条
   at=sign*(7.15 if horizontal else 8.15)
   for j in range(13):
    u=(j-6)*limit*2/13
    k="Tile" if j%4!=0 else "TileBright"
    if horizontal:
     m.box(u,at,6.137,limit*2/13-.011,.65,.11,k)
     m.box(u+.026,at+.015*sign,6.232,limit*2/13-.07,.528,.109+.012*(j%3),"Snow")
    else:
     m.box(at,u,6.142,.65,limit*2/13-.011,.12,k)
     m.box(at+.015*sign,u+.018,6.24,.528,limit*2/13-.07,.109+.014*(j%3),"Snow")
 return m.export()

def ledge_shoulder():
 m=Mesh("SM_E1_Ledge_CrestShoulder")
 # 可走平台北端 z<=4；这块岩肩留在平台外、POND 西墙以西。
 m.boulder(3.52,6.83,-1.63,2.75,3.42,6.29,107,True)
 m.v=[(min(x,4.63),y,z) for x,y,z in m.v]
 return m.export()

objects=[]
for room in ("COURT","YARD"): objects+=list(walls(room))
objects += [court_floor(),splitwall(),lantern(),garden(),yard_tread(),pond_eaves(),ledge_shoulder()]
objects += heaps("COURT")+heaps("YARD")+courtstones()
for i,o in enumerate(objects): o.location.x=i*25
bpy.ops.wm.save_as_mainfile(filepath=str(P/"C6E1_CourtyardDetails.blend"))
(P/"DetailPalette.json").write_text(json.dumps(T,indent=2)+"\n")
