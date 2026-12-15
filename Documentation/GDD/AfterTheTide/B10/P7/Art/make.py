"""After the Tide • Afterlight. Blender 5.2. Run from repository root, or pass -- <output folder>."""
import bpy,bmesh,os,sys,random,math
from math import sin,cos,pi,sqrt,tau
from mathutils import Vector as V, Matrix
from pathlib import Path
out=Path(sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'Assets/ATTReview/P7').resolve()
out.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system='METRIC'
bpy.context.preferences.filepaths.save_version=0
random.seed(301)
u=random.uniform;pick=random.choice
milk='fff4d8';lime='f3dec3';sand='c49266';cream='ffefd2';chalk='fffdf2';red='c6371c';rub='812115';gold='ecac52';iron='284345';jade='127370';sea='369388';ink='102e37';wood='87462b';oak='bd7840';leaf='496b35'
vs=[];fs=[];cs=[];parts=[]
def geo(c,verts,faces):
 n=len(vs);vs.extend((-x,-z,y) for x,y,z in verts);fs.extend(tuple(n+i for i in face) for face in faces)
 cs.extend([tuple(i/255 for i in bytes.fromhex(c))+(1.,)]*len(verts))
def finish(name,bev=.0):
 m=bpy.data.meshes.new(name);m.from_pydata(vs,[],fs);m.update()
 col=m.color_attributes.new(name='Salt',type='BYTE_COLOR',domain='POINT')
 for v,c in zip(col.data,cs):v.color_srgb=c
 b=bmesh.new();b.from_mesh(m);bmesh.ops.recalc_face_normals(b,faces=list(b.faces));b.to_mesh(m);b.free()
 o=bpy.data.objects.new(name,m);bpy.context.collection.objects.link(o);parts.append(o)
 if bev:
  mod=o.modifiers.new('Soft corners','BEVEL');mod.width=bev;mod.segments=1;mod.limit_method='ANGLE';mod.angle_limit=.57
 vs.clear();fs.clear();cs.clear()
def box(c,x,y,z,w,h,d,r=0,tilt=0):
 a=Matrix.Rotation(r,3,'Z')@Matrix.Rotation(tilt,3,'X')
 geo(c,[V((x,y,z))+a@V((i*w*.5,j*h*.5,k*d*.5)) for i in(-1,1) for j in(-1,1) for k in(-1,1)],[(0,1,3,2),(4,6,7,5),(0,4,5,1),(1,5,7,3),(3,7,6,2),(2,6,4,0)])
def rod(c,a,b,r,R=None,n=12,flat=1):
 a=V(a);b=V(b);d=(b-a).normalized();t=d.orthogonal().normalized();q=t.cross(d)
 geo(c,[p+w*(cos(i*tau/n)*t+sin(i*tau/n)*q*flat) for p,w in ((a,r),(b,r if R is None else R)) for i in range(n)],[tuple(range(n)),tuple(range(n,n*2))]+[(i,(i+1)%n,(i+1)%n+n,i+n) for i in range(n)])
def pot(c,x,y,z,r,h,R=None,n=24):rod(c,(x,y,z),(x,y+h,z),r,R,n)
def ring(c,x,y,z,r,s,n=36,horizontal=False):
 def point(a):return (x+r*cos(a),y if horizontal else y+r*sin(a),z+r*sin(a) if horizontal else z)
 for i in range(n):rod(c,point(tau*i/n),point(tau*(i+1)/n),s,n=8)
def blob(c,x,y,z,w,h,d,n=7):
 v=[(x,y+h,z),(x,y-h,z)]+[(x+w*cos(i*tau/n),y+u(-.16,.16)*h,z+d*sin(i*tau/n)) for i in range(n)]
 geo(c,v,[(k,i+2,(i+1)%n+2) for i in range(n) for k in (0,1)])
def arch(x,y,z,r,h,w,d):
 for s in (-1,1):
  for j in range(7):box(pick([cream,lime,'ecc9a6']),x+s*r,y+h*(j+.5)/7,z,w,h/7-.009,d)
  for a,b in [(.18,.33),(h-.06,.13),(h+.035,.07)]:box(milk,x+s*r,y+a,z,w+.14,b,d+.14)
 for i in range(19):
  a=pi*(i+.5)/19
  box(gold if i==9 else pick([lime,cream,'e8ceac']),x+r*cos(a),y+h+r*sin(a),z,w+.035 if i==9 else w,r*.162,d+.11 if i==9 else d,a)
def shutter(x,y,z,w,h,c=jade):
 box(ink,x,y,z,w,h,.047)
 for j in (-1,1):
  box(c,x+j*(w/2-.03),y,z-.05,.063,h,.065)
 for j in (-1,0,1):box(c,x,y+j*(h/2-.05),z-.049,w,.092,.079)
 for i in range(int(h/.079)):
  box(pick([sea,c,c]),x,y-h/2+.07+i*.079,z-.042,w-.092,.056,.045,0,-.38)
def balcony(x,y,z,w):
 box(lime,x,y,z,w+.2,.22,1)
 for i in range(12):box(iron,x-w/2+w*i/11,y+.46,z-.45,.032,.9,.04)
 for a in (.22,.92):box(iron,x,y+a,z-.45,w,.053,.064)
# Coordinates in local game space. +Z leads away from the camera.
glow='ffbb47';blue='185677';patina='407766';sky='71e7ec';stone=[milk,lime,'ebcdaa','e6c39e','cfb18c']
def turn(first,x,z,angle):
 a=math.radians(angle)
 for i in range(first,len(vs)):
  X,Z,y=vs[i];vs[i]=(cos(a)*X+sin(a)*Z-x,cos(a)*Z-sin(a)*X-z,y)
def dome(x,y,z,r,c):
 for i in range(9):
  a=i*pi/18;b=a+pi/18
  pot(c,x,y+r*sin(a),z,r*cos(a),r*(sin(b)-sin(a)),max(.018,r*cos(b)),32)
 pot(gold,x,y+r,z,.11*r,.22*r,.05*r)
def garden(x,y,z,l):
 for i in range(12):
  a=x+u(-.94,.94);b=y
  for j in range(int(l*u(3,7))):
   a+=u(-.09,.09);b-=.134
   blob(pick(['496441','2b6257','628248']),a,b,z,.186,.196,.186,5)
   if u(0,1)>.25:blob(pick(['ed5080','b03863','fb8da2']),a+u(-.12,.12),b,z-.127,.134,.103,.106,5)
def pane(x,y,z,w=1.08,h=1.67,lit=False):
 box(iron,x,y,z,w+.16,h+.163,.113)
 box(glow if lit else ink,x,y,z-.068,w,h,.042)
 for j in (-1,1):
  bx=x+j*(w*.5+.263)
  box(jade,bx,y,z-.087,.416,h+.086,.094)
  for k in range(8):box(sea,bx,y+h*(k-3.5)*.119,z-.153,.382,.078,.06,0,-.32)
 for k in (-1,0,1):box(wood if lit else sea,x+k*w/2,y,z-.117,.053,h+.089,.047)
 for k in (-1,0,1):box(iron,x,y+k*h/2,z-.128,w,.057,.042)
 box(cream,x,y-h/2-.078,z-.091,w+.414,.136,.312)

# Waterfront, front face at Z=0. Quay is at local Y=0, T1 at 22m.
terra=['c65d41','ca6248','a54639','dd774c','ea9160','b75034']
pale=['ffddbf','ffefcf','f9d8b8','f9ead9']
for k,h in enumerate([21.6,22.73,20.86,22.2]):
 body=pale[k]
 box(body,0,h/2,4.96,10.42,h,9.9)
 box('927768',0,.56,-.092,10.48,1.12,.22)
 for y in [4.52,8.51,12.8,17.1,h-.13]:
  box(sand,0,y,-.08,10.58,.18,.26)
  box(cream,0,y+.138,-.098,10.62,.148,.38)
 for side in (-1,1):
  for i in range(8):box(pick(stone),side*4.966,i*.547+.27,-.103,.59 if i%2 else .418,.538,.27)
 for x in [-2.45,2.45]:
  box('364048',x,1.63,-.164,3.68,3.26,.153)
  box(ink,x,1.57,-.26,3.28,3.07,.06)
  for j in (-1,0,1):
   box(patina,x+j*1.02,1.46,-.32,.96,2.72,.13)
   box(iron,x+j*1.02,2.05,-.392,.77,1.22,.066)
   for l in (.38,.74,1.03):box(jade,x+j*1.02,l,-.393,.78,.247,.072)
  arch(x,0,-.415,1.981,2.197,.47,.46)
  for p in range(4):
   y=6.76+4.23*p
   pane(x,y,-.036,1.48,2.32)
   if (p+k+(x>0))%2==0 or p==1:
    balcony(x,y-1.32,-.626,3.65)
    for j in (-1,1):box(sand,x+1.35*j,y-1.58,-.4,.178,.61,.96,0,-.54)
  if k==0 or x<0:
   box(cream,x,h+.78,4.3,1,2.17,1.23)
   box(sand,x,h+1.88,4.3,1.35,.24,1.43)
   for a in (-.215,.215):
    pot(pick(terra),x+a,h+1.98,4.3,.175,.87,.131,10)
    pot(rub,x+a,h+2.81,4.3,.193,.11,n=10)
 for j in (-1,1):
  for l in range(20):
   box(pick(terra),-5.13+l*.54,h+.52,4.946+j*2.68,.552,.24,5.71,0,.262*j)
   box(pick(terra),-5.13+l*.54,h+.625,4.946+j*2.68,.104,.157,5.71,0,.262*j)
 for y in [1.16,4.2,9.36,14.9]:
  box(sand,.07,y,-.14,.229,.09,.224)
 rod(iron,(.07,0,-.213),(.07,h,-.213),.067,n=7)
 finish('Quay'+str(k))
# A fine stepped arch spanning the avenue, with a washing line and eroded plaster.
arch(0,0,0,7,6.6,.97,2.13)
for j in range(31):
 x=(j-15)*.46;y=6.6+sqrt(max(0,7.22**2-x*x))
 box(pick(stone),x,(y+14.15)/2,0,.462,14.16-y,1.94)
for z in [-1.01,1.01]:
 box(cream,0,14.23,z,14.64,.26,.42)
 for j in range(28):box(sand,-6.75+.5*j,14.73,z,.136,.93,.17)
 box(cream,0,15.17,z,14.32,.167,.25)
box(lime,0,14,0,14.36,.31,2.05)
finish('Via')
garden(0,0,0,3.2)
finish('Bougainvillea')
# A shutter with three missing slats and a broken lower corner.
box(ink,0,0,.04,1.53,2.45,.11)
for j in range(19):
 w=1.37-max(0,4-j)*.21
 box(patina if j%4 else jade,(w-1.37)*.5,(j-9)*.119,-.076,w,.106,.131,0,-.25)
for x,y,h in [(-.704,0,2.48),(.704,.291,1.898)]:box(jade,x,y,-.155,.133,h,.19)
box(jade,0,1.162,-.149,1.486,.132,.19)
box(sea,-.23,-1.155,-.157,.92,.123,.181)
box(wood,.403,-.892,-.144,.791,.072,.172,.787)
for h in [-.385,.753]:box(iron,0,h,-.251,1.51,.075,.065)
finish('Chipped',.009)
# Broken Ionic columns, amphorae, encrustation, weeds and marooned shells.
for j in (-1,1):
 x=j*1.31
 for a,b,r in [(0,.14,.571),(.14,.113,.471),(.253,.093,.544)]:rod(cream,(x+j*a,.59,0),(x+j*(a+b),.59,0),r,n=18)
rod(lime,(-1.32,.59,0),(1.32,.59,0),.409,n=24)
for j in range(18):
 a=j*tau/18
 rod(pick(stone),(-1.32,.59+.38*cos(a),.38*sin(a)),(1.32,.59+.38*cos(a),.38*sin(a)),.061,n=6)
finish('Fluted',.008)
for j in range(3):
 x=j*.63-.6
 for y,r,h,r2 in [(0,.143,.42,.318),(.42,.318,.27,.23),(.69,.23,.18,.108),(.87,.108,.186,.119),(1.056,.124,.05,.16)]:pot(terra[1+j],x,y,0,r,h,r2,14)
 for s in [-1,1]:ring(terra[j],x+.183*s,.802,0,.117,.032,10)
 pot('362724',x,1.112,0,.104,.012)
finish('Amphora')
for i in range(79):
 x=u(-.85,.85);z=u(-.51,.51);r=u(.061,.279)
 blob(pick(['493638','7f5c50','534947','905c3b','8d7b60']),x,.045,z,r,u(.073,.26),r*.83,6)
 if i%2==0:
  y=u(.081,.25)
  pot(pick(stone),x,y,z,r*.438,r*.49,r*.235,6)
  pot(iron,x,y+r*.49,z,r*.149,.006,n=6)
for i in range(19):
 x=u(-.83,.83);z=u(-.56,.56)
 for j in range(3):box(pick(['496254','685a2c','32483a']),x,.178,z,.085,u(.41,.71),.045,u(-.87,.87),u(-.52,.52))
finish('Tangle')
for i in range(84):
 x=u(-.72,.72);y=u(-.56,.74);r=u(.037,.126)
 rod(pick(stone),(x,y,0),(x,y,-1.4*r),r,r*.553,n=7)
 rod('584540',(x,y,-1.409*r),(x,y,-1.465*r),r*.37,n=7)
finish('Limpets')
# Door frame, ring pulls and hinges. Single leaf origin is the left hinge.
for j in (-1,1):
 for k in range(12):box(pick(stone),j*2.059,.185+.369*k,0,.71+.067*(k%2),.358,.83)
 box(sand,j*1.701,2.12,-.11,.193,4.27,1)
 box(rub,j*1.611,2.08,-.37,.157,4.16,.45)
 box(cream,j*2.063,.249,0,.987,.49,1.22)
 box(cream,j*2.063,4.11,0,.987,.379,1.22)
for h,w,c in [(4.32,5.03,lime),(4.58,5.48,sand),(4.79,5.62,cream)]:box(c,0,h,0,w,.244,1.32)
box(wood,0,4.074,-.22,3.44,.262,.72)
box(lime,0,.009,-.28,3.87,.068,1.02)
finish('Portale',.021)
for j in range(8):box(pick([red,'bb3522','9c291c','c44521']),(j+.5)*.19,1.981,0,.188,3.934,.106)
for x in [.087,1.432]:box(rub,x,1.99,-.051,.165,3.915,.14)
for y in [.154,.731,2.034,3.786]:
 box(rub,.76,y,-.086,1.51,.18,.137)
 if y!=2.034:
  box(iron,.443,y,-.165,.858,.092,.073)
  for x in [.15,.31,.722]:blob(gold,x,y,-.21,.023,.023,.024)
for j in range(90):
 x=u(.18,1.36)
 box(pick([wood,'91311c','f56f34']),x,u(.21,3.76),-.054,.008,u(.045,.41),.004)
pot(iron,0,.12,0,.115,3.73,n=12)
rod(iron,(1.201,1.471,-.12),(1.201,1.471,-.197),.147,n=24)
ring(gold,1.201,1.319,-.229,.183,.036,22)
finish('Battente',.007)
# Worn stripe, both sides of the chapter's Gozzo.
for s in [-1,1]:
 for j in range(43):
  box(pick([oak,sand,wood]),s*.706,u(-.153,-.101),u(-.854,.715),.008,u(.007,.035),u(.018,.168),0,.073)
 box(terra[1],s*.706,-.076,-.553,.012,.126,.287)
finish('Scuff')
# Rosette finial in the lantern and a mounting base
pot(glow,0,-.771,0,2.488,1.68,n=44)
for i in range(16):
 a=tau*i/16;pot(iron,2.501*cos(a),-.851,2.501*sin(a),.051,1.78,n=8)
finish('LampHouse')

# Gunwale follows the old hull and extends it into a tapered bow.
for sign in [-1,1]:
 path=[(0,-2.54,.311),(.317,-2.32,.26),(.617,-1.78,.17),(.69,-1.13,.11),(.701,.72,.11),(.585,1.69,.178),(.29,1.925,.206),(0,2.066,.221)]
 for (a,z,h),(b,t,k) in zip(path,path[1:]):
  for j,c in enumerate([wood,sea,jade,milk,sea,ink]):
   def edge(x,z,y,j):
    q=j/6
    return (sign*x*(1.063-.20*q*q),y-.12*j,z*(1-.061*q*q))
   geo(c,[edge(a,z,h,j),edge(b,t,k,j),edge(b,t,k,j+1),edge(a,z,h,j+1)],[(0,1,2,3)])
  rod(oak,(a*sign*1.057,h,z),(b*sign*1.057,k,t),.049,n=9)
  if z< -1.13 or z>=1.69:
   geo(oak,[(0,h-.04,z),(0,k-.04,t),(b*sign,k-.04,t),(a*sign,h-.04,z)],[(0,1,2,3)])
 for z in [-1.28,-.93,.36]:
  rod(sand,(sign*.62,.149,z),(sign*.62,.149,z+.122),.053,n=8)
 for z in [-.87,.782]:pot(wood,sign*.377,.014,z,.046,.263,n=8)
for z in [-.87,.782]:
 box(oak,0,.27,z,1.29,.055,.221)
 box(sand,0,.28,z+.09,1.24,.052,.042)
rod(iron,(0,-.21,-2.5),(0,.43,-2.5),.051)
for j in range(5):ring(cream,.232,.101+j*.024,.31,.17,.015,16,True)
finish('Gunwale')
# Inner panels remain visible as the two leaves open.
for x in [.102,1.421]:box(rub,x,1.98,.117,.185,3.94,.168)
for y in [.123,1.74,3.806]:box(rub,.761,y,.124,1.48,.19,.161)
for x in [.104,1.41]:
 for y in [.159,.711,1.74,2.91,3.803]:blob(gold,x,y,.216,.034,.037,.021)
ring(gold,1.18,1.461,.264,.169,.029,18)
rod(iron,(1.18,1.618,.14),(1.18,1.618,.261),.11)
finish('Panels',.007)
# Export only mesh parts at installation pivots. Arrange spares in the authoring file.
bpy.ops.object.select_all(action='DESELECT')
target=str(out/'Afterlight.fbx')
for o in parts:
 o.modifiers.new('Unity triangles','TRIANGULATE')
 o.select_set(True)
bpy.context.view_layer.objects.active=parts[0]
bpy.ops.export_scene.fbx(filepath=target,use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,colors_type='SRGB')
mat=bpy.data.materials.new('Salt | pigment');mat.use_nodes=True;nodes=mat.node_tree.nodes
v=nodes.new('ShaderNodeVertexColor');v.layer_name='Salt'
mat.node_tree.links.new(v.outputs[0],nodes.get('Principled BSDF').inputs[0])
for i,o in enumerate(parts):
 o.data.materials.append(mat)
 o.location=((i%5)*20,(i//5)*22,0)
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(out.parent/'Afterlight.blend'))
expected={o.name for o in parts}
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=target)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
assert {o.name for o in meshes}==expected
for o in meshes:
 assert o.data.color_attributes and min(o.dimensions)>.001 and max(o.dimensions)<200
 assert all(len(f.vertices)==3 for f in o.data.polygons)
 print(o.name,len(o.data.polygons),[round(x,3) for x in o.dimensions])
print('ATT_MESH_PASS',len(meshes),sum(len(o.data.polygons) for o in meshes))

