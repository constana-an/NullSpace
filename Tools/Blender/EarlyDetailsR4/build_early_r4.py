"""NULL SPACE Early R4: two lead-approved game meshes. Metres, Z up in Blender."""
from pathlib import Path
import sys, math, random, json
import bpy, bmesh
import numpy as np
from mathutils import Vector

out=(Path(__file__).resolve().parent/'Production')
out.mkdir(exist_ok=True)
tex=out/'Textures'; tex.mkdir(exist_ok=True)
PALETTE={'Cream':'FBF5E4','Navy':'27406F','Ink':'1D1B20'}
S=1.83
TRI=[(-.080,-.039),(.080,-.039),(-.080,.081)]
HOLE=[(-.060,-.019),(.024,-.019),(-.060,.044)]
RULER=[(-.117,-.015),(.117,-.015),(.120,-.012),(.120,.012),(.117,.015),(-.117,.015),(-.120,.012),(-.120,-.012)]
TAG='M_EarlyR4_'
BLEND_FLAGS=dict(compress=True)
def linear(c):
 return c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4
def mat(k,rough=.75):
 m=bpy.data.materials.get(TAG+k)
 if m: return m
 m=bpy.data.materials.new(TAG+k)
 c=PALETTE.get(k,'FFFFFF')
 m.diffuse_color=tuple(linear(int(c[i:i+2],16)/255) for i in (0,2,4))+(1,)
 n=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
 n.inputs['Base Color'].default_value=m.diffuse_color
 n.inputs['Roughness'].default_value=rough
 return m
def egg(n,c,dim,k,ry=0,N=10,R=6):
 bpy.ops.mesh.primitive_uv_sphere_add(segments=N,ring_count=R,radius=1,location=c)
 o=bpy.context.object;o.name=n;o.scale=dim;o.rotation_euler.y=ry;o.data.materials.append(mat(k))
 for p in o.data.polygons:p.use_smooth=True
 return o
def join(parts):
 bpy.ops.object.select_all(action='DESELECT')
 for o in parts:o.select_set(True)
 bpy.context.view_layer.objects.active=parts[0]
 bpy.ops.object.transform_apply(location=True,rotation=True,scale=True)
 if len(parts)>1:bpy.ops.object.join()
 return bpy.context.object
def modifier(o,kind,**attrs):
 m=o.modifiers.new(kind,kind)
 for k,v in attrs.items(): setattr(m,k,v)
 bpy.ops.object.modifier_apply(modifier=m.name)
def rabbit():
 # Fused plush: flat sitting base, asymmetrical stuffing and soft folded ears.
 pieces=[egg('Body',(0,.011,.083),(.067,.057,.077),'Cream'),
  egg('Head',(0,-.015,.160),(.070,.054,.061),'Cream',-.045),
  egg('LongEar',(-.038,-.003,.222),(.025,.021,.059),'Cream',-.27),
  egg('FoldedEar',(.044,.001,.215),(.027,.022,.046),'Cream',.55),
  egg('EarTip',(.066,-.006,.236),(.022,.020,.026),'Cream',.94),
  egg('Tail',(0,.055,.037),(.025,.023,.025),'Cream')]
 for s in (-1,1):
  pieces += [egg('Foot',(s*.053,-.039,.026),(.038,.036,.028),'Cream',s*.18),
             egg('Arm',(s*.057,-.020,.074),(.026,.025,.046),'Cream',s*.24)]
 body=join(pieces)
 body.data.remesh_voxel_size=.0027
 bpy.ops.object.voxel_remesh()
 if not body.data.materials: body.data.materials.append(mat('Cream'))
 modifier(body,'SMOOTH',factor=.74,iterations=5)
 modifier(body,'DECIMATE',ratio=780/sum(len(p.vertices)-2 for p in body.data.polygons))
 for v in body.data.vertices:
  if v.co.z<.005: v.co.z=.0
 # Eye and nose are colored welt features. Raycast onto the fused head so their profile sits into, not above, the cloth.
 marks=[]
 for x,z,name,dim,rot in [(-.026,.167,'Left embroidered eye',(.0075,.0025,.009),.04),
 (.026,.168,'Right embroidered eye',(.0075,.0025,.009),-.08),
 (.001,.149,'Stitched nose',(.008,.0025,.0054),0)]:
  hit,co,_,_=body.ray_cast((x,-.2,z),(0,1,0))
  assert hit, name
  marks.append(egg(name,(x,co.y-.00045,z),dim,'Ink',rot,8,4))
 # Felt ear patches, sewn on: a 2.5 mm raised appliqué whose front is ray-cast ring by ring onto the decimated ear,
 # so the faceted cloth never pokes through it (R4 review: the old 1 mm shell z-fought / broke up at 3 m).
 for x,z,w,h,angle in [(-.044,.235,.0132,.028,-.27),(.052,.222,.0131,.023,.56)]:
  N=16; rings=(.5,1.0)
  def project(fx,fz):
   xx=x+fx*w*math.cos(angle)+fz*h*math.sin(angle)
   zz=z-fx*w*math.sin(angle)+fz*h*math.cos(angle)
   hit,co,_,_=body.ray_cast((xx,-.2,zz),(0,1,0)); assert hit
   return xx,co.y,zz
  cx,cy,cz=project(0,0)
  v=[(cx,cy-.0025,cz)]
  for r in rings:
   for i in range(N):
    t=i*math.tau/N; xx,yy,zz=project(r*math.cos(t),r*math.sin(t)); v.append((xx,yy-.0025,zz))
  rim0=1+N*(len(rings)-1)
  for i in range(N):
   xx,yy,zz=v[rim0+i]; v.append((xx,yy+.0035,zz))   # back of the rim, 1 mm inside the cloth
  v.append((cx,cy+.0012,cz))
  back0=rim0+N; bc=len(v)-1
  faces=[]
  for i in range(N):
   j=(i+1)%N
   faces.append((0,1+i,1+j))
   faces.append((1+i,rim0+i,rim0+j,1+j))
   faces.append((rim0+i,back0+i,back0+j,rim0+j))
   faces.append((bc,back0+j,back0+i))
  me=bpy.data.meshes.new('Ear patch');me.from_pydata(v,[],faces);me.update()
  bm=bmesh.new();bm.from_mesh(me);bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(me);bm.free()
  obj=bpy.data.objects.new('Ear patch',me);bpy.context.collection.objects.link(obj)
  me.materials.append(mat('Navy'));marks.append(obj)
 o=join([body]+marks)
 for p in o.data.polygons:p.use_smooth=True
 bpy.ops.object.mode_set(mode='EDIT');bpy.ops.mesh.select_all(action='SELECT')
 bpy.ops.uv.smart_project(angle_limit=1.10,island_margin=.007)
 bpy.ops.object.mode_set(mode='OBJECT')
 return o
def inset(poly,d):
 q=[Vector(v) for v in poly];out=[]
 for i,p in enumerate(q):
  a=(p-q[i-1]).normalized();b=(q[(i+1)%len(q)]-p).normalized()
  n1=Vector((-a.y,a.x));n2=Vector((-b.y,b.x))
  bis=n1+n2; out.append(tuple(p+bis*(d/bis.dot(n1))))
 return out
def module(name,outer,hole,z,off,a,is_tri):
 # Rings share vertices across beveled top and bottom, cut edges, and the actual finger hole.
 b=.00060
 inner=inset(outer,b)
 offset_top=(.046,.042) if is_tri else (.046,.645)
 offset_bot=(.046,.303) if is_tri else (.046,.728)
 src_min=tuple(min(p[i] for p in outer) for i in range(2))
 verts=[]; faces=[]; uvs=[]
 def make(loop,zz):
  st=len(verts);verts.extend((x,y,zz) for x,y in loop);return list(range(st,len(verts)))
 def face(ids,uv):faces.append(tuple(ids));uvs.append(tuple(uv))
 def flat(ids,offset):
  return [(offset[0]+(verts[i][0]-src_min[0])*S,offset[1]+(verts[i][1]-src_min[1])*S) for i in ids]
 def wall(loops,verts2,ybase,rev=False):
  N=len(verts2)
  q=[Vector(v) for v in verts2]
  dist=[0.]
  for i in range(N):dist.append(dist[-1]+(q[i]-q[(i+1)%N]).length)
  ys=[0,b*math.sqrt(2),z-2*b+b*math.sqrt(2),z-2*b+2*b*math.sqrt(2)]
  for k in range(3):
   for i in range(N):
    j=(i+1)%N; ids=[loops[k][i],loops[k][j],loops[k+1][j],loops[k+1][i]]
    ui,uj=(.031+1.70*dist[h] for h in (i,i+1))
    vi,vj=(ybase+S*ys[h] for h in (k,k+1))
    coords=[(ui,vi),(uj,vi),(uj,vj),(ui,vj)]
    face(ids[::-1] if rev else ids,coords[::-1] if rev else coords)
 A=[make(p,h) for p,h in ((inner,0),(outer,b),(outer,z-b),(inner,z))]
 wall(A,outer,.553 if is_tri else .815)
 if hole:
  hi=inset(hole,-b)
  I=[make(p,h) for p,h in ((hi,0),(hole,b),(hole,z-b),(hi,z))]
  wall(I,hole,.594,True)
  for i in range(3):
   j=(i+1)%3
   v=[A[3][i],A[3][j],I[3][j],I[3][i]]
   face(v,flat(v,offset_top))
   v=[I[0][i],I[0][j],A[0][j],A[0][i]]
   face(v,flat(v,offset_bot))
 else:
  for ids,offset in ((A[0][::-1],offset_bot),(A[3],offset_top)):
   face(ids,flat(ids,offset))
 c,s=math.cos(a),math.sin(a)
 vs=[(x*c-y*s+off[0],x*s+y*c+off[1],zz) for x,y,zz in verts]
 m=bpy.data.meshes.new(name);m.from_pydata(vs,[],faces);m.update()
 o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o)
 o.data.materials.append(mat('SchoolWood',.76))
 uv=m.uv_layers.new(name='UV0')
 for p,t in zip(m.polygons,uvs):
  for li,val in zip(p.loop_indices,t):uv.data[li].uv=val
 # No UV2: ArtParts parts are not lightmapped (pipeline §7.3).
 m.uv_layers.active_index=0
 return o
def image(name,a,noncolor=False):
 h,w,c=a.shape
 im=bpy.data.images.new(name,width=w,height=h,alpha=True)
 if noncolor:im.colorspace_settings.name='Non-Color'
 rgba=np.ones((h,w,4),dtype=np.float32)
 rgba[:,:,:c]=np.clip(a,0,1)
 im.pixels.foreach_set(rgba.ravel())
 im.file_format='PNG';im.filepath_raw=str(tex/(name+'.png'));im.save()
 return im
def texture():
 # Texture is authored in workpiece-local UV. Long fibers, bowed early/late wood, wear at edges and recessed end grain.
 v,u=np.mgrid[0:512,0:512].astype(np.float64);u=(u+.5)/512;v=(v+.5)/512
 gen=np.random.default_rng(1927)
 cos=np.cos;sin=np.sin
 gray=np.zeros_like(u)+.74
 srgb=np.stack([.57+0*u,.384+0*u,.218+0*u],axis=2)
 ao=np.ones_like(u)
 def segdist(x,y,pts):
  out=np.full_like(x,1e3)
  for a,b in zip(pts,pts[1:]+pts[:1]):
   dx=b[0]-a[0];dy=b[1]-a[1]
   t=np.clip(((x-a[0])*dx+(y-a[1])*dy)/(dx*dx+dy*dy),0,1)
   out=np.minimum(out,np.hypot(x-a[0]-t*dx,y-a[1]-t*dy))
  return out
 for index,(x0,y0,x1,y1,kind) in enumerate([
  (.020,.018,.376,.292,'tri'),(.020,.279,.376,.548,'triBack'),
  (.020,.541,.925,.576,'end'),(.02,.581,.480,.620,'end'),
  (.020,.628,.527,.718,'ruler'),(.020,.718,.527,.804,'rulerBack'),
  (.020,.808,.965,.855,'end')]):
  is_r=kind.startswith('ruler');edge=kind=='end'
  mask=(u>=x0)&(u<x1)&(v>=y0)&(v<y1)
  ox=.046;oy={'tri':.042,'triBack':.303,'ruler':.645,'rulerBack':.728}.get(kind,y0)
  baseline=RULER if is_r else TRI
  x=(u[mask]-ox)/S+min(p[0] for p in baseline)
  y=(v[mask]-oy)/S+min(p[1] for p in baseline)
  phase=.014*sin(x*27+index)+.003*sin(x*74+.49*index)+.0011*cos(x*126)
  field=y+.09*phase+(.0005*x if is_r else .0015*x*x)
  coarse=.024*sin((field+.013*sin(x*6+index))*314)+.011*cos(field*862+sin(x*43)*.7)
  fibres=.032*(.5+.5*sin(field*4860+cos(x*83)*.62))**10
  fibres+=.021*(.5+.5*cos(field*12850+sin(x*160)))**14
  pores=gen.uniform(0,.011,len(x))
  tone=coarse-fibres-pores
  dd=segdist(x,y,baseline)
  if not is_r and not edge: dd=np.minimum(dd,segdist(x,y,HOLE))
  edgewear=np.exp(-dd/.0018)*(.60+.40*sin(x*240+index)**2)
  rubbed=.025*sin(x*61+y*31)**4 + .017*cos(x*89-y*26)**6
  # Fine unnumbered graduation cuts. Colors are restrained and remain near-field only.
  tick=np.zeros_like(x)
  if kind in ('ruler','tri'):
   xstart=-.11 if is_r else -.07
   idx=np.rint((x-xstart)/.005)
   max_idx=44 if is_r else 27
   spacing=np.abs(x-(xstart+.005*idx))
   depth=np.where(idx%2==0,.0039,.00265)
   yedge=(-.015 if is_r else -.039)
   tick=np.clip(1-spacing/.00055,0,1)*(y>yedge+.00087)*(y<yedge+depth)*(idx>=0)*(idx<=max_idx)
  base=np.array([.60,.424,.263] if is_r else [.655,.472,.290])
  if edge:
   base=np.array([.435,.305,.184]);tone+=.035*sin(x*2311+y*1927)+.021*cos(x*5443)
   edgewear=0
  shadow=.97-.17*np.exp(-dd/.003) if edge else .965-.08*np.exp(-dd/.001)
  srgb[mask]=(base+(tone+.057*edgewear-rubbed-.18*tick)[:,None]*np.array([1,.84,.67]))*shadow[:,None]
  ao[mask]=shadow
  gray[mask]=np.clip(.72+.055*sin(x*97+y*401)+.04*edgewear+.11*tick+gen.uniform(-.025,.025,len(x)),.56,.91)
 return (image('T_EarlyR4_MeasuringWood_Color',np.clip(srgb,0,1)),
  image('T_EarlyR4_MeasuringWood_Roughness',gray[:,:,None],True),
  image('T_EarlyR4_MeasuringWood_AO',ao[:,:,None],True))
def square():
 # Match composition approved in the graybox: two separately manufactured closed pieces, both supported by one tabletop.
 # R4 review: the square's corner rested on the ruler and the pair read as an "A" / arrow. Now two loose pieces,
 # about 4 cm apart (checked in plan), the square turned ~43 deg, the ruler slightly skewed: put down, not arranged.
 a=module('Beech set square',TRI,HOLE,.0045,(.035,.07),.75,True)
 b=module('Boxwood ruler',RULER,None,.005,(0,-.07),-.22,False)
 o=join([a,b])
 c,r,ao=texture()
 m=mat('SchoolWood',.76);nt=m.node_tree
 n=next(n for n in nt.nodes if n.type=='BSDF_PRINCIPLED')
 n.location=(90,80)
 for im,port,loc,label in [(c,'Base Color',(-280,260),'Wood with wear and edge AO'),(r,None,(-280,-30),'Roughness (source only: ArtParts reads colour + one smoothness, user 2026-12-07)'),(ao,None,(-280,-350),'Edge AO (already multiplied into base color)')]:
  t=nt.nodes.new('ShaderNodeTexImage');t.image=im;t.label=label;t.location=loc
  im.filepath='//Textures/'+Path(im.filepath).name
  if port:nt.links.new(t.outputs['Color'],n.inputs[port])
 return o
def rebuild(name,fn,budget):
 bpy.ops.wm.read_factory_settings(use_empty=True)
 bpy.context.preferences.filepaths.save_version=0
 o=fn()
 o.name=o.data.name=name
 m=o.data
 # Center footprint, bottom on the support. The approved Unity position is kept.
 lo=[min(v.co[i] for v in m.vertices) for i in range(3)]
 hi=[max(v.co[i] for v in m.vertices) for i in range(3)]
 pivot=Vector(((lo[0]+hi[0])*.5,(lo[1]+hi[1])*.5,lo[2]))
 for v in m.vertices:v.co-=pivot
 bm=bmesh.new();bm.from_mesh(m)
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces));bm.to_mesh(m);bm.free()
 m.update();m.calc_loop_triangles();bpy.context.view_layer.update()
 assert len(m.loop_triangles)<=budget and min(x.area for x in m.polygons)>1e-10
 bpy.context.scene.unit_settings.system='METRIC'
 bpy.ops.wm.save_as_mainfile(filepath=str(out/(name+'.blend')),**BLEND_FLAGS)
 bpy.ops.export_scene.fbx(filepath=str(out/(name+'.fbx')),use_selection=True,axis_forward='-Z',axis_up='Y',
  apply_unit_scale=True,apply_scale_options='FBX_SCALE_UNITS',bake_space_transform=True,use_triangles=True,
  mesh_smooth_type='FACE',add_leaf_bones=False,path_mode='STRIP',embed_textures=False,bake_anim=False)
 return {'dimensions_m':[round(x,6) for x in o.dimensions],'tris':len(m.loop_triangles),
         'uv':[u.name for u in m.uv_layers],'slots':[u.name for u in m.materials]}
report={name:rebuild(name,fn,cap) for name,fn,cap in [('SM_EarlyR4_C3_ClothRabbit',rabbit,1200),('SM_EarlyR4_C4_MeasuringSet',square,900)]}
(out/'BuildReport.json').write_text(json.dumps(report,indent=2)+'\n')
