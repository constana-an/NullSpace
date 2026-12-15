"""After the Tide • Archipelago. Blender 5.2. Run from repository root, or pass -- <output folder>."""
import bpy,bmesh,os,sys,random,math
from math import sin,cos,pi,sqrt,tau
from mathutils import Vector as V, Matrix
from pathlib import Path
out=Path(sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'Assets/ATTReview/P6').resolve()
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
 box(milk,x,y+h/2+.149,z-.091,w+.324,.152,.271)
def house(floors,lit,awning):
 h=3.13*floors
 box(pick([milk,lime,'f6dbc5']),0,h/2-1.5,2.5,6,h+3,5)
 box('b6a889',0,-.46,-.02,6.04,1.17,.084)
 for k in range(floors):
  for s in (-1,1):pane(1.36*s,1.53+3.13*k,-.06,lit=lit and (k+s*2)%4!=0)
  if k%2:balcony(0,.58+3.13*k,-.335,5.48)
  if k and k%2==0:box(cream,0,3.13*k,2.51,6.22,.135,5.25)
  for j in (-1,1):
   p=len(vs);pane(0,1.54+3.13*k,0,lit=lit and k%2);turn(p,j*3.047,2.46,-90*j)
 for height,width,c in [(0,6.38,cream),(.17,6.15,sand),(.316,6.28,milk)]:box(c,0,h+height,2.5,width,.163,width-1)
 for i in (-1,1):
  box(cream,i*2.871,h+.55,2.5,.18,.71,5)
  box(cream,0,h+.55,2.5+i*2.386,6,.71,.18)
 box(cream,1.72,h+.808,3.52,.66,1.66,.54)
 box(sand,1.72,h+1.688,3.52,.824,.154,.68)
 if awning:
  for i in range(12):
   x=(i-5.5)*.448;c=jade if i%2 else milk
   box(c,x,2.71,-.72,.45,.072,1.51,0,-.241)
   box(c,x,2.446,-1.448,.45,.24,.063)
  garden(-1.27,h+.86,-.215,2.34)
for n,k,lit in [('Terrace',2,False),('Citron',3,False),('Vespers',4,True),('Amalfi',2,True)]:
 house(k,lit,k!=4);finish(n)
# Bell chamber with four open lancets and a cast bell
for x in (-1,1):
 for z in (-1,1):box(milk,1.58*x,1.76,1.58*z,.56,3.7,.56)
for deg in range(0,360,90):
 p=len(vs);arch(0,0,-1.62,1.477,1.948,.344,.343);turn(p,0,0,deg)
for h,r,c in [(0,4.41,lime),(3.61,4.17,cream),(3.89,4.37,sand),(4.04,4.55,cream)]:box(c,0,h,0,r,.218,r)
pot(gold,0,1.07,0,.93,.27,.618);pot('ba7932',0,1.34,0,.626,.91,.38);pot(iron,0,2.25,0,.08,1.28)
blob(iron,0,.98,0,.156,.229,.156)
dome(0,4.129,0,1.926,jade);finish('Campanile')
# Sailcloth. Strips follow the sagging clothesline and flutter in the vertex shader.
def linen(w,h,tear=False):
 for k in range(32):
  def xy(j):return ((j/32-.5)*w,.198*(2*j/32-1)**2)
  x,y=xy(k);a,b=xy(k+1)
  rod(wood,(x,y,0),(a,b,0),.018,n=6)
  if k%7==0:box(sand,x,y,-.029,.037,.172,.06)
  if k<2 or k>29:continue
  for j in range(16):
   if tear and 13<=k<=18 and 6<=j<=11:continue
   v=[]
   for i,l in [(k,j),(k+1,j),(k+1,j+1),(k,j+1)]:
    X,Y=xy(i);v.append((X,Y-l*h/16+.039*sin(i*.47)*l/16,.061*sin(i*1.19)+l*.007))
   geo(red if j==14 else chalk,v,[(0,1,2),(0,2,3)])
linen(5.54,1.73);finish('Scirocco')
linen(6.21,3.21,True);finish('MissingSquare')
# Two large cleats at the balcony edge, raised but clear of the way forward.
for s in (-1,1):
 x=s*1.26
 box(jade,x,.497,0,.39,.37,.33)
 ring(gold,x,.817,-.192,.268,.061,24)
 rod(iron,(x,.48,.05),(x,.73,-.194),.061)
 for r in (.47,.534):pot(sand,x,r,0,.23,.051)
finish('Eyes',.006)
for j in range(4):
 rod(sand,(.009*sin(j*pi/2),.009*cos(j*pi/2),0),(.009*sin(j*pi/2),.009*cos(j*pi/2),1),.018,n=7)
finish('Hawser')
# Travertine retaining wall and harbourside underwater vaults
for j in range(2):
 arch((j-.5)*4.4,-3.58,0,2.14,1.22,.389,.641)
box(cream,0,.081,0,9.43,.235,.88)
for i in range(34):
 x=u(-4,4)
 blob(pick([jade,leaf,patina]),x,-2.82,u(-.52,.33),.116,u(.23,.832),.087)
finish('Cistern')
for i in range(22):
 x=u(-3.69,3.64);y=u(-1.19,.29);z=u(-1.39,1.38);r=u(.096,.278)
 blob(ink,x,y,z,r,.371*r,.224*r)
 for s in (-1,1):rod(ink,(x-.75*r,y,z),(x-1.34*r,y+s*.37*r,z),.045*r,.112*r,n=5)
 blob('adceba',x,y+.113*r,z-.183*r,.819*r,.096*r,.051*r)
finish('Shoal')
# Drum, chain links and suspended mooring tackle
for i in range(42):
 x=.065*(i%2)
 a=(i%2)*pi*.5
 def pt(j):return (.093*cos(tau*j/10)*cos(a),i*.266+.184*sin(tau*j/10),.093*cos(tau*j/10)*sin(a))
 for k in range(10):rod(iron,pt(k),pt(k+1),.024,n=5)
ring(sand,0,.06,0,.222,.046,20)
finish('MooringChain')
for r,c,w in [(4.11,patina,.124),(4.25,gold,.054),(3.91,sand,.061)]:ring(c,0,0,0,r,w,80)
for i in range(72):
 a=i*tau/72
 box(iron if i%6 else gold,4.126*cos(a),4.126*sin(a),0,.318 if i%6 else .52,.114,.339,a)
 blob(milk,4.116*cos(a),4.116*sin(a),-.189,.033,.033,.04)
for s in (-1,1):
 x=s*2.68
 for a in (-1,1):box(iron,x+.076*a,0,0,.104,6.27,.277)
 for j in range(19):box(gold,x,-2.85+j*.32,-.161,.26,.052,.071)
box(red,0,-3.97,-.211,.773,.424,.21)
box(milk,0,-3.921,-.324,.285,.251,.035,pi/4)
finish('GravityWheel')
# Quoined tower with clock face, paired nave and fluted dome.
for j in range(4):
 box(lime,0,1.5+3.09*j,0,3.561,3.12,3.561)
 box(cream,0,3+3.09*j,0,3.771,.2,3.771)
 for i in (-1,1):
  box(milk,1.636*i,1.53+3.09*j,-1.78,.239,3.12,.19)
 if j!=3:pane(0,1.58+3.09*j,-1.832,.83,1.732,True)
for deg in range(0,360,90):
 p=len(vs);rod(iron,(0,10.82,-1.78),(0,10.82,-1.958),1.281,n=36)
 ring(gold,0,10.82,-1.987,1.21,.06,36)
 for i in range(12):
  a=i*tau/12;box(cream,sin(a),10.82+cos(a),-1.973,.067,.196,.063,-a)
 for i in (-.91,1.44):rod(gold,(0,10.82,-2.031),(.703*sin(i),10.82+.703*cos(i),-2.031),.04)
 turn(p,0,0,deg)
finish('Clock')
for j in (-1,1):
 box(lime,3.154*j,3.71,2.64,2.146,7.42,5.31)
 arch(3.15*j,1.7,-.134,.852,3.787,.245,.384)
 box(ink,3.15*j,3.58,-.193,1.16,3.88,.232)
 for i in range(4):box(glow,3.15*j+(i-1.5)*.252,3.563,-.32,.174,3.55,.069)
 box(cream,3.154*j,7.46,2.64,2.573,.31,5.6)
arch(0,0,0,1.917,3.528,.474,.59)
box(cream,0,7.417,2.63,4.62,3.56,5.26)
rod(ink,(0,7.38,0),(0,7.38,-.25),1.31,n=32)
ring(glow,0,7.38,-.31,1.18,.087)
for i in range(12):
 a=i*tau/12;rod(gold,(0,7.38,-.31),(1.18*cos(a),7.38+1.18*sin(a),-.31),.041)
 blob(glow,.78*cos(a),7.38+.78*sin(a),-.35,.152,.152,.07)
pot(milk,0,9.188,2.61,3.1,.88)
dome(0,10.031,2.61,3.014,blue)
finish('Basilica')

# Hollow bridge rims and reflected balustrade
for i in range(32):
 a=(i+.5)*tau/32
 box(gold if i%4 else cream,1.516*cos(a),1.516*sin(a),0,.067,.281,.126,a)
for r in (1.45,1.57):ring(iron,0,0,0,r,.021,48)
finish('Sighting')
for side in (0,1):
 for i in range(17):
  a=(i+.5)*pi/34+side*pi/2
  box(pick(stone),3.25*cos(a),3.25*sin(a),0,.482,.298,.74,a)
  box(gold if i%4 else glow,3.181*cos(a),3.181*sin(a),-.396,.044,.291,.056,a)
 finish('WestRim' if side else 'EastRim')
for j in range(28):
 z=(j-13.5)*.51
 box(pick(stone),0,.006,z,2.81,.019,.499)
 for s in (-1,1):
  box(jade,1.339*s,.019,z,.081,.009,.451)
  if j%2==0:
   box(cream,1.494*s,.225,z,.178,.448,.204)
   pot(iron,1.494*s,.448,z,.143,.046)
   pot(glow,1.494*s,.494,z,.084,.147,.061)
for s in (-1,1):
 for j in (1,2,3):
  p=len(vs);arch(0,-4.651,0,2.359,2.047,.297,.276);turn(p,s*1.349,(j-2)*4.71,90)
finish('Crossing')
# Track with one-metre registration, twin soffit arches, inner water gutter
for i in range(20):
 z=(i+.5)*.5
 for j in range(3):box(pick(stone),-.989+j*.556,.011,z,.541,.041,.489)
 box(jade,.429,.047,z,.137,.109,.494)
 for s in (-1,1):
  box(pick(stone),s*1.567,.31,z,.222,.641,.491)
  box(lime,s*1.567,.702,z,.314,.114,.487)
  if i%5==2:
   box(cream,s*1.567,.44,z,.298,.861,.323)
   box(gold,s*1.567,.89,z,.31,.091,.323)
for x in (-1.422,1.422):
 p=len(vs);arch(0,-25,0,5.034,18.868,1.18,.821);turn(p,x,5,90)
 box(sand,x,-.587,5,.72,.46,10)
for s in (-1,1):
 box(cream,1.631*s,-.197,5,.344,.26,10)
 box(patina,s*1.366,-.822,5,.643,.118,10)
finish('Aqueduct')
# A carried segment around a 4pi spiral, built once and instanced around both shafts.
for i in range(112):
 a=i*4*pi/112
 p=len(vs)
 for j in range(2):
  y=-(i+j*.5)*26/112-.09
  box(pick(stone),0,y,.18-.377*j,2.02,.183,.514)
  box(gold if i%7==0 else lime,0,y+.098,.372-.377*j,1.866,.014,.056)
 if 3<=i<=108 and abs(i-56)>=3:
  for x in (-.936,.936):box(patina,x,.451-i*26/112,0,.069,.911,.069)
 if i%4==0:box(cream,0,-i*26/112-.37,1.151,.354,.251,4.444)
 # Local radial X along the width, local Z is the descending tangent
 for k in range(p,len(vs)):
  X,Z,y=vs[k];r=6.85-X;t=Z
  vs[k]=(-r*sin(a)-t*cos(a),-r*cos(a)+t*sin(a),y)
finish('Spiral')
for i in range(26):
 y=i-26;r=4.54-i*.042
 pot(red if i in (5,6,7,13,14,15,21,22,23) else pick([cream,milk,lime]),0,y,0,r,.999,r-.042,44)
 if i%4==1:
  pot(sand,0,y-.071,0,r+.069,.133,r+.077,44)
  for k in range(5):
   a=k*tau/5-.1
   p=len(vs);box(iron,0,y+1.659,-r,.794,1.47,.148)
   box(glow,0,y+1.689,-r-.076,.467,1.29,.061)
   box(milk,0,y+.838,-r,.961,.121,.342)
   for j in range(5):box(iron,0,y+1.24+j*.232,-r-.13,.561,.041,.069)
   turn(p,0,0,math.degrees(a))
for h,r,c in [(-.545,sqrt(14),iron),(-.376,4.16,cream),(-.2,4.379,red)]:
 pot(c,0,h,0,r,.182,n=48)
pot(ink,0,0,0,2.51,1.939,n=48)
for i in range(32):
 a=tau*i/32
 pot(gold if i%2 else iron,2.522*cos(a),0,2.522*sin(a),.061,1.988,n=8)
 if i%2:pot(glow,2.485*cos(a),.289,2.485*sin(a),.117,1.277,n=10)
for y in (.113,1.742,1.988):ring(iron,0,y,0,2.62,.084,48,True)
pot(rub,0,2.015,0,2.926,.178,n=48)
pot(red,0,2.193,0,2.923,.577,.147,48)
pot(gold,0,2.77,0,.121,.074,.021)
finish('Faros')
for i in range(344):
 a=u(0,tau);y=-u(.4,25.7);r=3.529-.042*y
 blob(pick([sand,patina,cream,'aaa483']),r*sin(a),y,r*cos(a),u(.046,.185),u(.146,.422),.126)
for j in (-4,-11,-16,-19,-24):
 pot(patina,0,j,0,3.627-.042*j,.236,3.564-.042*j,48)
finish('Barnacles')
for i in range(12):
 r=(i+1)*.044
 ring(glow if i%3==0 else '8fc7ba',0,0,-.163*(1-r*r*2),r,.021,42)
for r,w,c in [(.564,.064,gold),(.64,.03,wood),(.734,.024,iron)]:ring(c,0,0,0,r,w,56)
for i in range(24):
 a=i*tau/24;box(milk if i%6 else red,.69*sin(a),.69*cos(a),-.035,.019,.098,.062,-a)
pot(iron,0,-2.3,0,.246,1.658,.132)
for y in [-2.21,-1.61,-.917]:pot(gold,0,y,0,.257,.084)
finish('Fresnel')
# Torn laundry frame, bronze hinges and peacock-blue sliding shutter
for s in (-1,1):
 box(wood,.606*s,0,0,.092,1.283,.139)
 box(wood,0,.606*s,0,1.302,.09,.139)
 box(gold,.576*s,.44,0,.071,.178,.165)
finish('Inspection')
shutter(0,0,0,1.12,1.104);finish('Venetian')
for i in range(8):
 x=(i-3.5)*.334
 box(oak,x,0,0,.312,.219,2.736)
 for j in (-1,1):box(iron,x,.117,1.24*j,.052,.018,.064)
for j in (-1,1):
 for x in (-1.242,1.242):box(iron,x,1.582,1.25*j,.066,3.1,.066)
 box(jade,1.251*j,.66,0,.114,.106,2.49)
finish('Hoist')
for j in range(19):
 a=j*2.37
 blob(pick(['ef4879','ec6262',milk]),u(-.094,.101),u(.013,.043),u(-.184,.166),.053,.018,.054,4)
finish('Petals')

# Export only mesh parts at installation pivots. Arrange spares in the authoring file.
bpy.ops.object.select_all(action='DESELECT')
target=str(out/'Archipelago.fbx')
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
 o.location=((i%6)*19,(i//6)*22,0)
for a,b in [('Clock','Campanile'),('Faros','Spiral'),('Faros','Barnacles')]:
 bpy.data.objects[b].location=bpy.data.objects[a].location
 if a=='Clock':bpy.data.objects[b].location.z=12.48
bpy.context.view_layer.update()
bpy.ops.wm.save_as_mainfile(filepath=str(out.parent/'Archipelago.blend'))
expected={o.name for o in parts}
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=target)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
assert {o.name for o in meshes}==expected
for o in meshes:
 assert o.data.color_attributes and min(o.dimensions)>.001 and max(o.dimensions)<200
 assert all(len(f.vertices)==3 for f in o.data.polygons)
 print(o.name,len(o.data.polygons),[round(x,3) for x in o.dimensions])
print('ATT_MESH_PASS',len(meshes),sum(len(o.data.polygons) for o in meshes))
