"""After the Tide • Meridian. Blender 5.2. Run from repository root, or pass -- <output folder>."""
import bpy,bmesh,os,sys,random,math
from math import sin,cos,pi,sqrt,tau
from mathutils import Vector as V, Matrix
from pathlib import Path
out=Path(sys.argv[sys.argv.index('--')+1] if '--' in sys.argv else 'Assets/ATTReview/P5').resolve()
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
# Survey: X to player's right, Y up, Z seaward. Origin on the sill.
box(lime,-4.99,2.2,0,2.68,4.4,.4);box(lime,-1.37,2.2,0,.54,4.4,.4);box(lime,2.38,2.2,0,2.54,4.4,.4)
box(lime,-2.645,.43,0,2.01,.86,.4);box(lime,-2.645,3.77,0,2.01,1.26,.4)
box(lime,0,3.3,0,2.2,2.2,.4)
for x in (-6.33,3.7):box(lime,x,2.2,-4,.28,4.4,8)
box(lime,-2.55,2.2,-7.93,7.4,4.4,.28)
box(lime,-1.23,4.55,-4,10.5,.3,8.4)
box('927256',-1.23,-.11,-4,10.1,.21,8)
for i in range(18):
 for j in range(14):
  x=3.55-i*.565;z=-.295-j*.57
  box(pick(['edc899','e5c195','efcfab','efd6b1','d8b692','eac39e']),x,-.023,z,.558,.049,.563)
  if i*j and (i%3+j%3==0):box(jade,x+.282,.003,z+.284,.089,.003,.089,0) 
for x in (-5.54,-3.71,-1.8,.12,2.04,3.5):box(wood,x,4.29,-4,.22,.26,7.9)
for x,w in [(-3.72,5.18),(2.41,2.56)]:
 for y,h,c in [(.12,.24,'c4a17f'),(.26,.038,milk),(3.45,.095,oak),(3.54,.11,cream)]:box(c,x,y,-.21,w,h,.084)
box('baa085',-1.24,-1.92,-4,10.11,3.59,8.05)
for i in range(22):
 x=-6.04+i*.455
 for j in range(5):box(pick([sand,lime,'cea07a','bf956d']),x,-.26-j*.331,.07,.446,.319,.174)
for s in (-1,1):
 box(red,1.18*s,1.124,.221,.16,2.24,.147)
 box(gold,1.132*s,1.11,.298,.018,2.22,.018)
 shutter(-2.65+s*1.253,2.02,.29,.392,2.31)
 box(jade,-2.65+s*1.253,2.02,.35,.398,2.31,.057)
 for j in range(23):box(sea,-2.65+s*1.253,.974+j*.093,.386,.366,.046,.042)
box(red,0,2.286,.22,2.52,.172,.152)
for y in (3.64,4.24):box(cream,-1.24,y,.19,10.23,.146,.421)
for j in range(23):
 x=-6.074+j*.432
 box(cream if j%2 else jade,x,3.355,.831,.433,.079,1.34,0,.234)
 box(cream if j%2 else jade,x,3.139,1.466,.432,.194,.064)
for s in (-1,1):
 rod(wood,(s*3.78-.62,2.52,.22),(s*3.78-.62,3.15,1.42),.042)
for a in (-4.78,2.42):
 box(iron,a,1.88,.25,.244,.34,.123)
 pot(gold,a,1.792,.414,.109,.264)
 pot(iron,a,2.044,.414,.163,.121,.03)
finish('Osteria',.007)
box(milk,-2.65,.849,-.18,2.39,.154,.551)
for s in (-1,1):
 x=-2.65+1.03*s
 box(iron,x,2,-.19,.079,2.33,.12)
 for j in range(2):
  box(jade,x+.07*s,2,-.34-.23*j,.11,2.29,.265)
  for i in range(27):box(sea,x+.002*s,1+i*.078,-.34-.23*j,.036,.052,.228)
 shutter(x+.252*s,2,-.648,.298,2.29)
 for y in (1.15,2.81):pot(gold,x+.1*s,y,-.72,.025,.12)
box(jade,-2.65,3.14,-.21,2.21,.09,.13)
box(cream,-2.65,3.25,-.21,2.49,.16,.32)
finish('Persiane',.006)
for s in (-1,1):
 x=1.18*s
 box(red,x,1.17,-.224,.16,2.34,.19)
 box(rub,x+.072*s,1.17,-.322,.04,2.34,.05)
 box(gold,x-.063*s,1.17,-.32,.017,2.34,.019)
 box(rub,x,.14,-.23,.19,.28,.243)
box(red,0,2.293,-.224,2.53,.186,.19)
box(rub,0,2.40,-.227,2.61,.065,.23)
box(gold,0,2.218,-.322,2.22,.018,.01)
# Folded panel at the jamb, brass detents.
x=1.69
box(rub,x,1.11,-.295,.855,2.21,.142)
for j in range(9):box(red,1.32+j*.093,1.11,-.372,.091,2.18,.03)
for a,h in ((.39,.62),(1.32,1.12),(2.01,.209)):
 for s in (-1,1):
  box('e45129',x+s*.338,a,-.4,.045,h,.056)
  box('d74820',x,a+s*h*.5,-.4,.72,.037,.052)
for a in (.26,1.02,1.91):pot(gold,1.268,a,-.409,.026,.15)
for i in range(10):
 a=i*pi/18
 box(milk if i%3==0 else gold,1.54-.35*sin(a),1.27+.35*cos(a),-.414,.026,.078 if i%3==0 else .044,.024,a)
for s in (-1,1):
 box(gold,1.09*s,.008,-.652,.13,.01,.13)
 for i in range(3):box(iron,1.09*s,.015,-.69+i*.034,.08,.003,.012)
finish('PortaRossa',.005)
for c in (gold,red):
 ring(c,0,0,0,.276,.028,52);ring(wood,0,0,.016,.276,.024)
 for i in range(6):
  a=tau*i/6
  rod(c,(0,0,.014),(.275*sin(a),.275*cos(a),0),.023,.013)
  blob(milk,.27*sin(a),.27*cos(a),-.02,.014,.014,.013)
 rod(iron,(0,0,-.066),(0,0,.12),.074,.085,20)
 rod(gold,(0,0,-.083),(0,0,-.062),.043,n=8)
 rod(rub,(0,.276,0),(0,.276,-.18),.026,.033)
 rod(cream,(0,.276,-.18),(0,.276,-.20),.037)
 finish('Ottone' if c==gold else 'Argano')

# A table for two
x=-2.49;z=-1.82
pot(iron,x,0,z,.35,.075,.21);pot(jade,x,.07,z,.107,.71,.056)
for y,r,c,h in [(.744,.72,wood,.041),(.779,.79,milk,.079),(.79,.796,gold,.012),(.853,.77,cream,.012)]:pot(c,x,y,z,r,h,n=64)
ring(jade,x,.864,z,.716,.007,60,True)
for x in (-1.52,-3.46):
 s=1 if x< -2 else -1
 for i in (-1,1):
  for j in (-1,1):rod(jade,(x+i*.208,0,z+j*.204),(x+i*.186,.48,z+j*.19),.022,.034)
  rod(jade,(x-s*.19,.45,z+i*.19),(x-s*.232,1.12,z+i*.219),.029)
 for i in range(6):box(oak,x-.19+i*.075,.486,z,.069,.047,.462)
 for y in (.81,1.03):box(sea,x-s*.225,y,z,.043,.13,.48)
for i in range(5):box(pick([milk,lime]),-2.64,.868+i*.007,-2.11,.42,.006,.282)
for j in range(15):
 for i in range(3):box(iron,-2.78+i*.14,.901,-2.21+j*.013,u(.075,.12),.001,.0038)
box(iron,-2.64,.901,-2,.375,.001,.017)
x=-2.25;z=-1.95
for c,y,r,h,R in [(milk,.865,.085,.017,.137),(jade,.88,.134,.006,.138),(milk,.883,.048,.021,.053),(chalk,.904,.053,.077,.087),(sea,.965,.082,.009,.086),('401c12',.981,.079,.002,.08)]:pot(c,x,y,z,r,h,R,40)
ring(chalk,x+.09,.942,z,.031,.009,20)
ring(milk,x,.983,z,.084,.004,36,True)
rod(gold,(-2.35,.894,-2.07),(-2.13,.89,-2.03),.006)
blob(gold,-2.13,.89,-2.03,.027,.007,.016)
finish('Doppio',.003)
for j in range(3):
 y=1.32+j*.64
 box(wood,-4.91,y,-.413,2.24,.079,.42)
 for i in range(9):
  x=-5.83+i*.23;r=u(.056,.093);h=u(.14,.36)
  pot(pick([jade,iron,wood,milk]),x,y+.04,-.45,r,h,r*.96);pot(gold,x,y+h+.04,-.45,r,.04,r*.42)
box(jade,-4.95,.49,-.56,2.23,.98,.63);box(milk,-4.95,1,-.56,2.29,.093,.718)
for i in range(8):box(sea,-5.89+i*.27,.5,-.888,.218,.82,.046)
for j in range(17):pot(wood if j%2 else sand,2.65,.038*j,-.61,.26+j*.005,.041,.272+j*.005)
for j in range(12):
 a=j*tau/12;rod(oak,(2.65+.26*sin(a),.02,-.61+.26*cos(a)),(2.65+.348*sin(a),.64,-.61+.348*cos(a)),.013)
for j in range(12):
 x=2.35+j*.061;z=-.32+.037*cos(j*1.8)
 box('c5cec3',x,1.933,z-.044,.068,1.31,.052)
 for y in (1.39,1.47):box(jade,x,y,z-.072,.069,.023,.01)
box(wood,2.67,2.6,-.35,1.01,.08,.157)
# A second place setting left in the bar
for x in (-5.66,-5.46,-5.26,-4.46):
 pot(milk,x,1.048,-.812,.06,.098,.075);pot(jade,x,1.13,-.812,.077,.016)
for i in range(3):
 x=-4.41+i*1.78
 box(wood,x,1.977,-7.752,1.24,1.64,.09)
 box(milk,x,1.977,-7.674,1.109,1.508,.08)
 box(sea,x,2.125,-7.62,.868,.973,.033)
 for s in (-1,1):box(gold,x+.183*s,1.444,-7.616,.287,.019,.039)
 box(cream,x,2.166,-7.592,.443,.022,.021,.596)
box(wood,2.46,.48,-6.863,2.1,.96,1.053);box(milk,2.46,.988,-6.863,2.22,.105,1.132)
for j in range(7):
 pot(pick([jade,iron,milk]),1.61+j*.266,1.046,-6.65,.104,u(.17,.31),.09)
finish('Dispensa',.005)
def flowers(x,y,z,length,n):
 for k in range(n):
  a=x+u(-.33,.33);b=y+u(-.1,.1);e=z+u(-.12,.12)
  for j in range(int(u(.34,1.1)*length*12)):
   X=a+u(-.093,.093);Y=b-u(.05,.11);Z=e+u(-.057,.057)
   rod(leaf,(a,b,e),(X,Y,Z),.012,n=5);a,b,e=X,Y,Z
   for i in range(2):blob(pick([leaf,'769242','295237','86a041']),a+u(-.096,.096),b,e+u(-.08,.08),.086,.073,.058,5)
   if u(0,1)>.47:
    for i in range(5):blob(pick(['e92972','ff5191','c01958','ff87af']),a+u(-.104,.104),b+u(-.108,.06),e-.107+u(-.081,.01),.044,.046,.039,5)
flowers(-3.8,3.51,-.83,1.37,12);flowers(-4.583,3.95,.45,2.48,15);flowers(2.48,3.95,.46,1.614,12);flowers(-2.9,3.49,-.64,.74,11)
for i in range(18):blob('e92972',u(-3.66,-2.09),.939,u(-.42,-.27),.029,.008,.023)
finish('Bougainvillea')
arch(0,0,7.82,1.16,2.07,.426,.808)
for s in (-1,1):
 for j in range(5):
  z=.34+j*1.43;x=1.02*s
  pot(wood,x,-.23,z,.065,.87,.075)
  for y in (.07,.48,.52,.56,.6):pot(gold if y>.58 else sand,x,y,z,.081,.036)
  if j<4:
   for i in range(9):
    def knot(q):return (x,.545-.123*sin(q*pi),z+1.43*q)
    rod(sand,knot(i/9),knot((i+1)/9),.019,n=8)
finish('Loggia')
for i in range(24):
 z=.345+i*.25
 box(pick(['b78252','ce9869','be875a','ceab84']),0,-.053,z,1.59,.105,.242)
 for s in (-1,1):
  pot(iron,.658*s,0,z,.018,.006,n=8);box(milk if i%4==0 else gold,s*.757,.002,z,.032,.008,.242)
finish('Pontile',.005)
for i in range(19):
 y=-.087-i*.143;z=.398+i*.436
 box(pick([lime,'bdb792','dccb9f',cream]),0,y-.127,z,3.12,.25,.444)
 box(milk,0,y-.018,z-.226,3.16,.044,.046)
for j in (0,1,2):arch(0,-2.71,9+j*3,1.816,3.08,.451,.771)
for s in (-1,1):
 for j in range(6):
  z=1.85+j*2.48;y=-.38*j
  x=s*(3.24+.21*sin(j))
  box(lime,x,y-1.41,z,3.41,3.1,2.42)
  box(cream,x,y+.12,z,3.5,.21,2.44)
  if j>0:
   h=u(2,5)
   box(lime,x+s*.39,y+h/2,z,2.32,h,2.413)
   box(cream,x+s*.39,y+h,z,2.49,.23,2.491)
   for k in (1.15,3.17):
    if k<h:shutter(x,y+k,z-1.24,.69,1.14)
  for k in range(19):
   a=s*u(1.21,1.68);b=z+u(-1.1,1.1)
   blob(pick([leaf,jade,sea]),a,y-.036,b,.081,u(.07,.48),.077)
for j in range(360):blob('e8fdf2',u(-3.4,3.4),u(-1.5,4),u(.4,9),.006,.008,.006,4)
for j in range(22):
 a=j*.346
 box(lime,0,-2.852+.086*j,8.68+a,3.35,.21,.349)
for s in (-1,1):
 for j in range(3):
  x=s*(1.23+j*.056);y=-.27-j*.155;z=1.22+j*.441
  pot('bda589',x,y,z,.113,.288,.189)
  pot('b78458',x,y+.288,z,.189,.18,.074)
  pot('bc996d',x,y+.468,z,.09,.054,.09)
for i in range(len(vs)):
 x,z,y=vs[i];vs[i]=(x+.154*z,z,y)
finish('Sommersa')
for i in range(26):
 x,y,z=u(-1.866,1.67),u(.87,2.21),u(1,5)
 r=u(.114,.216)
 blob('0a1b24',x,y,z,r,.34*r,.247*r,10)
 blob('b6d8cd',x,y+.072*r,z-r*.192,r*.894,.119*r,.095*r,8)
 for j in (-1,1):rod('123542',(x-.82*r,y,z),(x-1.46*r,y+j*.31*r,z),.072*r,.146*r,6)
 blob(ink,x+.641*r,y+.071*r,z-.19*r,.066*r,.061*r,.042*r)
for x,y,z in [(-.66,1.57,.94),(-.228,1.283,1.564),(-.114,1.679,1.31)]:
 blob('082432',x,y,z,.164,.049,.052,12)
 for s in (-1,1):rod('0d2b37',(x-.123,y,z),(x-.211,y+.046*s,z),.013,.026,n=8)
 blob('bfd9c2',x+.079,y+.011,z-.042,.011,.011,.01,8)
finish('Alici')
# Cape seen through the window
x=-11.38;z=18.22
for i in range(81):blob(pick([sand,lime,'998470','dbbc97']),x+u(-5.8,5.8),-3.22+u(-2.06,-.94),z+u(-2.7,3.1),u(.41,1.921),u(.47,.95),u(.52,1.723))
for j in range(5):
 y=-1.89+j*1.35
 pot(red if j in(1,3) else milk,x,y,z,1.12-.097*j,1.35,1.023-.097*j,32)
 box(ink,x+.29,y+.702,z-(1.11-.097*j),.226,.454,.091)
for y,r,h,c,R in [(4.85,.734,.27,milk,1.09),(5.12,1.13,.15,iron,1.13),(5.27,.63,1.12,ink,.63),(6.39,.87,.14,red,.87),(6.53,.882,.58,rub,.067),(7.11,.044,.652,gold,.041)]:pot(c,x,y,z,r,h,R)
for i in range(16):
 a=i*tau/16
 for r,h in ((1.01,.61),(.637,1.17)):pot(gold if r<1 else iron,x+r*cos(a),5.19,z+r*sin(a),.026,h)
ring(iron,x,5.8,z,1.01,.038,32,True)
for i in (-1,1):
 box(milk,x+i*2.48,-1.264,z,2.54,1.631,1.65)
 box(wood,x+i*2.48,-.42,z,2.78,.19,1.75)
 for j in (-1,1):box(jade,x+i*2.48+j*.61,-1.25,z-.86,.45,.79,.09)
 for j in range(4):blob(leaf,x+i*(3.78+.58*j),-.817,z+u(-1,1),.43,u(.62,2.13),.45)
for j in range(23):
 a=-65+j*2.29;blob('799eb5',a,-4,36,u(4,11),u(4.5,8.3),5)
# Perspective cape, compressed to leave the sea visible above the sill.
for i in range(len(vs)):
 xx,zz,yy=vs[i];vs[i]=(11.38+(xx-11.38)*.72,zz,yy*.64+1.12)
for j in range(7):
 x=-7.349-j*1.068;z=5.3+j*1.944
 pot(wood,x,-2.438,z,.113,1.56,.12)
 pot(cream,x,-.934,z,.122,.112)
for j in range(3):
 x=-16.308+8*j;z=24+j*6
 pot(wood,x,-3.42,z,.8,.34,.951)
 pot(iron,x,-3.13,z,.044,3.56)
 geo(milk,[(x,-2.84,z),(x,.35,z),(x-1.285,-2.76,z),(x-.71,-1.965,z+.234)],[(0,1,3),(1,2,3),(0,3,2)])
finish('Capo')
for s in (-1,1):
 for j in range(5):
  x=s*(5.3+j*.61+(16 if s<0 else 0));z=5.9+j*4.87;h=u(4,7.41)+j*1.51
  box(lime,x,(h-2)*.5,z,4.77,h+2,4.73)
  box(cream,x,h,z,5.1,.34,4.95)
  for y in range(1,int(h),3):
   for k in (-1,1):shutter(x+k*1.05,y,z-2.407,1.142,1.94)
   if y>1:balcony(x,y-1.13,z-2.59,3.82)
  for k in range(7):box(pick(['756f51','988a62','689283']),x+k*.64-1.89,-.77,z-2.374,.64,u(1.26,1.81),.12)
  if j<2:flowers(x-s*1.71,h,z-2.581,2.05,7)
 if s==1:
  for j in range(12):
   box(lime,2.14,.176*j-1.76,4.73+.38*j,1.51,3.49,.39)
   box(milk,2.14,.176*j,4.73+.38*j,1.53,.069,.41)
  # Inner canal facade
  for j in range(4):
   z=5.25+4.78*j
   for y in (2.84,5.86):
    box(ink,2.895,y,z,.096,1.97,1.26)
    for k in (-1,1):
     box(jade,2.812,y,z+k*.946,.11,2.01,.559)
     for i in range(18):box(sea,2.742,y-.91+i*.109,z+k*.946,.056,.059,.488)
    box(milk,2.712,y-1.045,z,.471,.112,2.42)
    if y>4:flowers(2.57,y-.916,z,1.63,3)
  for i in range(6):
   pot(oak,1.28,-.41,11.3+i*2,.09,1.25,.084)
 else:
  for i in range(16):
   blob(pick([sand,lime,wood]),-2.037-u(0,.991),-1.113,8.63+u(-1,1.91),1,u(.49,1.236),.72)
  for i in range(5):blob(leaf,-3.11+u(-.612,.62),.71,9.31+u(-.71,.71),.519,u(.79,1.62),.47)
  box(lime,-3.807,1.131,13.8,4.156,4.67,4.72)
  box(milk,-3.807,3.473,13.8,4.57,.248,4.96)
  for i in range(2):shutter(-2.77-i*1.76,1.67,11.37,1.046,1.82)
  flowers(-2.99,3.611,11.31,1.66,7)
for j in range(4):
 z=10.63+j*4.224
 for i in range(8):
  box(pick([lime,milk,'edceaa','efd9b4']),0,.008,z+i*.524,2.76,.026,.517)
 for k in (-1,1):
  box(sand,1.264*k,.025,z+1.866,.064,.018,4.173)
  for i in range(4):box(cream,k*1.428,.537,z+i*1.044,.188,1.124,.235)
finish('Riva')

for i in range(16):
 z=-1.69+i*.225;w=.672-.175*max(0,z-.99)-.07*max(0,-z-1.25)
 box(pick([sand,oak,'b4774b']),0,-.035,z,w*2,.07,.218)
 box(jade,0,-.29,z,w*1.88,.439,.227)
 for s in (-1,1):
  for h,c in [(-.29,sea),(-.177,milk),(-.064,jade),(.048,wood)]:box(c,s*w,h,z,.059,.112,.226)
  pot(gold,s*.407,.002,z,.013,.006,n=8)
for s in (-1,1):
 for z in (-1.14,.13,1.07):
  pot(ink,s*.709,-.42,z,.042,.084,.101)
  pot(milk,s*.709,-.336,z,.101,.289,.093)
  pot(iron,s*.709,-.047,z,.093,.068,.038)
  rod(sand,(s*.709,.02,z),(s*.51,.027,z),.013)
for i in range(6):ring(sand,-.226,.021+i*.021,-1.13,.176,.014,22,True)
box(iron,0,.058,1.727,1.143,.185,.123)
for i in (-1,1):box(milk,i*.113,.013,1.12,.057,.023,.51)
finish('Gozzo',.005)
box(ink,-.04,1.971,-5.561,.312,4.29,.161)
for i in range(3):
 y=.3+1.5*i
 for j in range(i+1):box(milk,-.151+.109*j,y,-5.675,.069,.223,.052)
 box(gold,-.04,y-.138,-5.684,.363,.046,.062)
 if i<2:
  for j in range(6):box(lime,-.093,y+.27+.183*j,-5.658,.141,.022,.04)
finish('Marea',.004)
for j in range(11):box(jade if j%2 else sea,-.454+j*.091,0,0,.086,.97,1.04)
for s in (-1,1):
 box(iron,0,.392*s,0,.997,.06,1.11)
 for j in range(6):box(gold,-.428+.171*j,.392*s,-.566,.023,.022,.061)
box(iron,0,0,0,.036,1.12,1.092,.93)
finish('Chiusa',.005)
# Export only mesh parts at installation pivots. Arrange spares in the authoring file.
bpy.ops.object.select_all(action='DESELECT')
target=str(out/'Meridian.fbx')
for o in parts:
 o.modifiers.new('Unity triangles','TRIANGULATE')
 o.select_set(True)
bpy.context.view_layer.objects.active=parts[0]
bpy.ops.export_scene.fbx(filepath=target,use_selection=True,object_types={'MESH'},apply_scale_options='FBX_SCALE_ALL',axis_forward='-Z',axis_up='Y',bake_space_transform=True,use_mesh_modifiers=True,add_leaf_bones=False,bake_anim=False,colors_type='SRGB')
mat=bpy.data.materials.new('Salt | pigment');mat.use_nodes=True;nodes=mat.node_tree.nodes
v=nodes.new('ShaderNodeVertexColor');v.layer_name='Salt'
mat.node_tree.links.new(v.outputs[0],nodes.get('Principled BSDF').inputs[0])
for o in parts:
 o.data.materials.append(mat)
 if o.name in ['Sommersa','Alici']:o.location=(16,0,0)
 if o.name=='Ottone':o.location=(-1.54,.43,1.27)
 if o.name in ['Argano','Gozzo','Marea','Chiusa']:o.location=(-11,0,0 if o.name=='Gozzo' else 1.3)
 if o.name=='Chiusa':o.location=(-13,0,1.35);o.scale=(2.31, .22,2.82)
bpy.ops.wm.save_as_mainfile(filepath=str(out.parent/'Meridian.blend'))
expected={o.name for o in parts}
bpy.ops.wm.read_factory_settings(use_empty=True);bpy.ops.import_scene.fbx(filepath=target)
meshes=[o for o in bpy.context.scene.objects if o.type=='MESH']
assert {o.name for o in meshes}==expected
for o in meshes:
 assert o.data.color_attributes and min(o.dimensions)>.001 and max(o.dimensions)<200
 assert all(len(f.vertices)==3 for f in o.data.polygons)
 print(o.name,len(o.data.polygons),[round(x,3) for x in o.dimensions])
print('ATT_MESH_PASS',len(meshes),sum(len(o.data.polygons) for o in meshes))
