"""Chapter 7 opera house. Video-guided, editable reconstruction; units: metres."""
import bpy, bmesh, math, json, sys
from pathlib import Path
from mathutils import Vector, Matrix, Euler
from math import sin,cos,pi
OUT=Path(sys.argv[sys.argv.index('--')+1]); OUT.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
S=bpy.context.scene; S.unit_settings.system='METRIC'; bpy.context.preferences.filepaths.save_version=0
def group(name):
 c=bpy.data.collections.new(name); S.collection.children.link(c); return c
fo=group('01 Grand foyer'); au=group('02 Auditorium and boxes'); st=group('03 Stage'); ba=group('04 Gallery and backstage'); li=group('90 Preview lighting'); ph=group('99 Walkability proxies')
def mat(n,h,m=0,r=.5,e=0):
 x=bpy.data.materials.new('M_C7_'+n); x.use_nodes=True
 rgb=[int(h[i:i+2],16)/255 for i in (0,2,4)]
 rgb=[v/12.92 if v<=.04045 else ((v+.055)/1.055)**2.4 for v in rgb]
 x.diffuse_color=(*rgb,1)
 p=x.node_tree.nodes.get('Principled BSDF'); p.inputs['Base Color'].default_value=(*rgb,1)
 p.inputs['Metallic'].default_value=m; p.inputs['Roughness'].default_value=r
 if e:
  p.inputs['Emission Color'].default_value=(*rgb,1);p.inputs['Emission Strength'].default_value=e
 return x
gold=mat('AgedBrass','B7803E',.63,.37); hi=mat('HighlightBrass','E9BB6F',.55,.28)
sand=mat('IvoryPlaster','BFB298'); cream=mat('Limestone','DCD0BA',0,.35)
jade=mat('FoyerTeal','455756'); deep=mat('ShadowBlue','253041')
wine=mat('Velvet','781F35',0,.74); red=mat('VelvetLit','A2394C',0,.65)
wood=mat('DarkMahogany','3D222A',0,.37); burl=mat('BurgundyColumns','622B36',0,.3)
warm=mat('Lamp','FFCE81',0,.4,3); cool=mat('Clerestory','91B3C6',0,.35,.23)
floor=mat('LightStone','AAA3A0',0,.29); slate=mat('InkInlay','434350',0,.4)
back=mat('StageBackdrop','334D77',0,.88); mint=mat('GreenRoom','405745')
parts={}
def getbatch(c,n,m):
 key=(c.name,n,m.name)
 if key not in parts: parts[key]=(c,n,m,bmesh.new())
 return parts[key][3]
def block(c,n,m,loc,size,ang=0):
 bm=getbatch(c,n,m); r=bmesh.ops.create_cube(bm,size=1)
 tr=Matrix.Translation(Vector(loc)) @ Euler((0,0,ang)).to_matrix().to_4x4() @ Matrix.Diagonal((*size,1))
 bmesh.ops.transform(bm,matrix=tr,verts=r['verts'])
def cyl(c,n,m,loc,r,d,r2=None,axis='z',seg=16):
 bm=getbatch(c,n,m);q=bmesh.ops.create_cone(bm,cap_ends=True,cap_tris=False,segments=seg,radius1=r,radius2=r if r2 is None else r2,depth=d)
 angle=(pi/2,0,0) if axis=='y' else (0,pi/2,0) if axis=='x' else (0,0,0)
 bmesh.ops.transform(bm,matrix=Matrix.Translation(Vector(loc)) @ Euler(angle).to_matrix().to_4x4(),verts=q['verts'])
def disk(c,n,m,loc,r,t,axis='z',seg=48): cyl(c,n,m,loc,r,t,axis=axis,seg=seg)
def rail(c,n,m,a,b,w,h):
 x,y,z=a;X,Y,Z=b
 block(c,n,m,((x+X)/2,(y+Y)/2,(z+Z)/2),(math.hypot(X-x,Y-y),w,h),math.atan2(Y-y,X-x))
def curved(c,n,m,coord,th,fn,seg=20):
 bm=getbatch(c,n,m); v={}
 for i in range(seg+1):
  u=pi*i/seg
  for j in (0,1):
   for k in (0,1):v[i,j,k]=bm.verts.new(coord(fn(u,j),th*(k-.5)))
 for i in range(seg):
  for j,k,J,K in ((0,0,0,1),(0,1,1,1),(1,1,1,0),(1,0,0,0)):
   bm.faces.new([v[i,j,k],v[i+1,j,k],v[i+1,J,K],v[i,J,K]])
 for i in (0,seg): bm.faces.new([v[i,0,0],v[i,0,1],v[i,1,1],v[i,1,0]])
def arch(c,n,s,fixed,z,r,h,t,d,m,axis='y',fac=1):
 def coord(uv,depth):
  u,w=uv
  return (s+u, fixed+depth, w) if axis=='y' else (fixed+depth,s+u,w)
 curved(c,n,m,coord,d,lambda a,j:((r+t*j)*cos(a),z+h+fac*(r+t*j)*sin(a)))
 for sign in (-1,1):
  xyz=coord((sign*(r+t/2),z+h/2),0)
  block(c,n,m,xyz,(t,d,h) if axis=='y' else (d,t,h))
def pil(c,n,x,y,z,h,r=.32):
 cyl(c,n,burl,(x,y,z+h*.51),r,h*.91,r*.83)
 block(c,n,wood,(x,y,z+.12),(r*2.65,r*2.65,.24))
 for zz,rr,dd in ((z+.28,r*1.16,.14),(z+h-.18,r*.99,.24),(z+h-.02,r*1.3,.12)):
  cyl(c,n,gold,(x,y,zz),rr,dd)
def bal(c,n,a,b,z):
 rail(c,n,wood,(*a,z+.04),(*b,z+.04),.16,.12)
 rail(c,n,gold,(*a,z+1.03),(*b,z+1.03),.22,.13)
 x,y=a;X,Y=b; npt=max(2,round(math.hypot(X-x,Y-y)/.32))
 for i in range(npt+1):
  t=i/npt;P=x+(X-x)*t;Q=y+(Y-y)*t
  for zz,r1,r2,d in ((.30,.064,.091,.42),(.67,.091,.048,.38),(.91,.056,.069,.09)):
   cyl(c,n,sand,(P,Q,z+zz),r1,d,r2,seg=8)
def lamp(c,n,x,y,z):
 cyl(c,n,gold,(x,y,z-.11),.08,.32)
 cyl(c,n,warm,(x,y,z+.12),.10,.28,.15,seg=12)
def trimroom(c,n,x,y0,y1,z,wall):
 for zz,m,w,h in ((z+.28,wood,.3,.45),(z+1.15,gold,.22,.094),(z+3.04,gold,.22,.09)):
  block(c,n,m,(x,(y0+y1)/2,zz),(w,y1-y0,h))
def floorplate(c,n,m,x1,x2,y1,y2,z,t=.24):
 block(c,n,m,((x1+x2)/2,(y1+y2)/2,z-t/2),(x2-x1,y2-y1,t))
# Foyer: central marble aisle, tall clock wall and opposing stairs/cross-gallery.
floorplate(fo,'FoyerFloor',floor,-10,10,0,14,0)
for x in (-9.0,-2.6,2.6,9.0):
 for off in (0,.14): block(fo,'MarbleInlay',slate,(x+off,7,.009),(.055,13.4,.014))
for y in (1.1,12.9):
 block(fo,'MarbleInlay',slate,(0,y,.009),(18,.08,.015))
disk(fo,'CompassMedallion',slate,(0,6,.012),1.76,.018);disk(fo,'CompassMedallion',cream,(0,6,.026),1.58,.017)
vs=[(0,6,.039)]+[(r*cos(i*pi/8),6+r*sin(i*pi/8),.039) for i in range(16) for r in [(1.44 if i%2==0 else .37)]]
bm=getbatch(fo,'CompassMedallion',gold); vv=[bm.verts.new(v) for v in vs]
for i in range(16): bm.faces.new((vv[0],vv[1+i],vv[1+(i+1)%16]))
for sign in (-1,1):
 x=sign*9.84
 block(fo,'FoyerShell',jade,(x,7,4.25),(.34,14,8.5))
 trimroom(fo,'FoyerMouldings',x,.3,13.7,0,jade)
 for y in (1.2,5,8.65,12.45):
  pil(fo,'FoyerColumns',sign*8.92,y,0,7.9,.41)
  lamp(fo,'FoyerSconces',sign*8.47,y-.10,2.68)
 for y in (3.17,6.82,10.47):
  block(fo,'Clerestory',cool,(sign*9.59,y,6.69),(.12,2.95,1.63))
  arch(fo,'Clerestory',y,sign*9.50,5.84,1.50,1.26,.13,.19,gold,'x',.48)
  for j in (-1,0,1): block(fo,'Clerestory',gold,(sign*9.47,y+j*.71,6.63),(.08,.046,1.57))
 for i in range(19):
  y=3.05+i*.33; z=.175*(i+1)
  floorplate(fo,'GrandStairs',cream,sign*6.65-1.20,sign*6.65+1.20,y-.165,y+.165,z,z)
  block(fo,'StairRunner',wine,(sign*6.65,y,z+.014),(1.47,.328,.024))
  for xoff in (-1.15,1.15):
   cyl(fo,'StairRail',gold,(sign*6.65+xoff,y,z+.50),.05,.94,seg=8)
 for xoff in (-1.15,1.15):
  x=sign*6.65+xoff
  # continuous sloped handrail
  a=Vector((x,2.87,1.06));b=Vector((x,9.27,4.42));v=b-a
  obm=getbatch(fo,'StairRail',gold); rr=bmesh.ops.create_cube(obm,size=1)
  tr=Matrix.Translation((a+b)/2) @ v.to_track_quat('Y','Z').to_matrix().to_4x4() @ Matrix.Diagonal((.12,v.length,.10,1));bmesh.ops.transform(obm,matrix=tr,verts=rr['verts'])
 floorplate(fo,'FoyerUpperGallery',sand,sign*6.95-2.65,sign*6.95+2.65,9.12,14,3.325)
 bal(fo,'FoyerGalleryRail',(sign*4.32,9.18),(sign*4.32,13.84),3.325)
 for y in (2.55,7.45,12.4):
  block(fo,'SideWallPanels',wood,(sign*9.64,y,2.04),(.13,2.2,2.75))
  block(fo,'SideWallPanels',jade,(sign*9.55,y,2.04),(.055,1.94,2.48))
 for xcenter in (sign*7.04,):
  arch(fo,'UpperPortal',xcenter,13.82,3.325,1.09,1.58,.15,.28,wood)
for x in (-3.25,3.25): pil(fo,'ClockWallColumns',x,13.08,0,7.25,.43)
arch(fo,'HouseEntry',0,13.55,0,1.28,2.05,.24,.48,gold,'y',.53)
for side in (-1,1):
 for lo,hi2 in ((1.49,5.85),(8.20,10)):
  floorplate(fo,'ClockWallLow',sand,*(sorted((side*lo,side*hi2))),13.61,14.0,3.43,3.43)
floorplate(fo,'ClockWallHigh',jade,-10,10,13.64,14,8.5,2.5)
floorplate(fo,'ClockWallBand',sand,-10,10,13.64,14,6.01,1.04)
for z in (5.05,5.87,7.94):block(fo,'ClockWallBand',gold,(0,13.48,z),(19.7,.31,.15))
disk(fo,'Clock',wood,(0,13.22,5.55),.83,.29,'y');disk(fo,'Clock',gold,(0,13.04,5.55),.75,.11,'y');disk(fo,'Clock',cream,(0,12.97,5.55),.65,.07,'y')
for i in range(12):
 a=i*pi/6;cyl(fo,'ClockTicks',wood,(.54*sin(a),12.92,5.55+.54*cos(a)),.033,.028,axis='y',seg=8)
for angle,length in ((-.70,.36),(1.14,.44)):
 bm=getbatch(fo,'ClockHands',wood);rr=bmesh.ops.create_cube(bm,size=1)
 v=Vector((sin(angle),0,cos(angle)))
 tr=Matrix.Translation(Vector((0,12.90,5.55))+v*(length*.34)) @ v.to_track_quat('Z','Y').to_matrix().to_4x4() @ Matrix.Diagonal((.046,.034,length,1))
 bmesh.ops.transform(bm,matrix=tr,verts=rr['verts'])
for x,z,w in ((0,5.55,.062),):
 # hand reads as a dark radial marker at modest distance
 disk(fo,'ClockHands',wood,(x,12.90,z),w,.026,'y',8)
for x in (-6.33,0,6.33):
 block(fo,'FoyerCeilingPanels',cream,(x,7,8.59),(6.16,13.82,.27))
 for xx in (x-2.9,x+2.9): block(fo,'FoyerCeilingCoﬀers'.replace('ﬀ','ff'),gold,(xx,7,8.41),(.13,13.6,.12))
# Central architectural detail, traced from the clock-wall video views.
for sign in (-1,1):
 for x in (sign*2.67,sign*3.84):
  arch(fo,'WallNiches',x,13.33,3.57,.47,.75,.12,.12,gold,fac=.78)
  disk(fo,'NicheBosses',hi,(x,13.22,4.03),.235,.066,'y',16)
 for x in (sign*1.78,sign*4.08,sign*6.12,sign*8.14):
  for j in range(5):
   disk(fo,'BronzeFrieze',hi,(x+.24*(j-2),13.24,5.91),.058,.078,'y',10)
 for y in (1.24,5.03,8.68,12.39):
  # Three-light side sconce on each deep column.
  for dy,dz in ((-.21,0),(.18,0),(0,.18)):
   lamp(fo,'ColumnSconces',sign*8.46,y+dy,2.83+dz)
arch(fo,'ClockwallUpperArch',0,13.30,3.13,1.78,.24,.13,.20,gold,fac=.47)
block(fo,'ClockwallCenterSolid',jade,(0,13.82,4.07),(3.26,.39,1.86))
# Close small silhouette gaps between arch rings and wall lintel without filling the arch opening.
for i in range(20):
 r=1.28; xx=-r+(i+.5)*2*r/20
 top=2.05+.53*math.sqrt(max(0,r*r-min(abs(xx),r)**2))
 block(fo,'HouseEntryInfill',sand,(xx,13.83,(top+3.16)/2),(2*r/20+.002,.31,3.16-top))
# Auditorium: two stacked red-and-gilt box tiers, house seating and uninterrupted central aisle.
floorplate(au,'StallsFloor',wood,-10,10,14,39.7,0)
floorplate(au,'CentralAisle',wine,-1.13,1.13,14,38.0,.015,.032)
for sg in (-1,1):
 for x in (1.63,8.0):block(au,'AisleBrass',gold,(sg*x,26.25,.011),(.035,23.6,.018))
 for row in range(15):
  y=17.4+row*1.25
  for seat in range(7):
   x=sg*(2+.79*seat)
   block(au,'StallsUpholstery',wine,(x,y,.49),(.60,.62,.20))
   block(au,'StallsUpholstery',wine,(x,y-.30,.76),(.61,.18,.66))
   block(au,'StallsFrames',wood,(x,y,.25),(.57,.49,.30))
   for xx in (x-.34,x+.34):block(au,'StallsFrames',wood,(xx,y,.58),(.075,.60,.11))
 for z in (0,3.35,6.62):
  block(au,'HouseWall',wine,(sg*9.94,26.92,z+1.58),(.27,25.8,3.22))
  trimroom(au,'BoxMouldings',sg*9.75,14.1,39.6,z,wine)
 for z in (3.35,6.62):
  lo,hi2=sorted((sg*7.62,sg*9.92))
  floorplate(au,'BoxGalleryDeck',wood,lo,hi2,14.05,39.65,z,.34)
  block(au,'GalleryFascia',gold,(sg*7.56,26.84,z-.17),(.25,25.55,.24))
  bal(au,'BoxBalustrade',(sg*7.68,14.13),(sg*7.68,39.54),z)
  for i in range(7):
   y=15.88+i*3.60
   for d in (-1,1): pil(au,'BoxPiers',sg*7.70,y+d*1.70,z,2.84,.12)
   arch(au,'BoxArcade',y,sg*7.67,z+.94,1.59,1.14,.12,.24,hi,'x',.46)
   block(au,'BoxDivider',wine,(sg*8.18,y-1.79,z+1.07),(.98,.12,2.10))
   lamp(au,'BoxLamps',sg*9.49,y,z+1.91)
   for dy in (-.57,.57):
    block(au,'BoxBenches',red,(sg*8.11,y+dy,z+.43),(.56,.73,.25))
 for y in (16.4,20,23.6,27.2,30.8,34.4,38):
  lamp(au,'StallsSconces',sg*9.50,y,1.82)
floorplate(au,'HouseCeiling',sand,-10,10,14,40,10.06,.26)
disk(au,'CeilingOculus',deep,(0,26.2,9.90),5.40,.22)
disk(au,'CeilingOculus',gold,(0,26.2,9.76),5.16,.08)
disk(au,'CeilingOculus',slate,(0,26.2,9.69),4.98,.08)
for i in range(24):
 a=i*2*pi/24; cyl(au,'OculusStuds',hi,(4.76*cos(a),26.2+4.76*sin(a),9.62),.115,.12,seg=8)
for j,(z,r) in enumerate(((8.55,.58),(8.08,1.02),(7.57,.64))):
 cyl(au,'Chandelier',gold,(0,26.2,z+.21),.085,.90)
 for i in range(12):
  a=i*pi/6;x=r*cos(a);y=26.2+r*sin(a)
  rail(au,'Chandelier',gold,(0,26.2,z),(x,y,z),.045,.063)
  cyl(au,'Chandelier',warm,(x,y,z+.14),.062,.24,.095,seg=8)
# Stage: scenic blue backing, proscenium, curtains and wing corridors.
floorplate(st,'StageDeck',wood,-10,10,39.65,48.2,.81,.81)
arch(st,'Proscenium',0,39.88,.80,6.18,5.20,.33,.62,gold,'y',.34)
arch(st,'Proscenium',0,39.70,.80,6.59,5.20,.13,.25,hi,'y',.34)
block(st,'ScenicCyclorama',back,(0,47.03,4.04),(14.1,.24,6.52))
for sign in (-1,1):
 pil(st,'ProsceniumPiers',sign*6.96,39.56,.81,7.48,.40)
 for i in range(15):
  x=sign*(4.79+i*.181); y=40.17+.13*cos(i*pi*.86)
  cyl(st,'VelvetCurtain',red if i%3==0 else wine,(x,y,4.39),.144,7.13,.108,seg=10)
 for i in range(8):
  floorplate(st,'WingStairs',sand,sign*8.0-1.05,sign*8.0+1.05,37.69+i*.24,37.93+i*.24,.1*(i+1),.1*(i+1))
for i in range(47):
 x=(i-23)*.268; h=.64+.27*(1-(x/6.3)**2)
 cyl(st,'Valance',wine,(x,40.10+.07*cos(i*pi*.84),7.47+h/2),.147,h,.113,seg=8)
for x in (-4.46,4.46):
 pil(st,'ScenicColumns',x,44.80,.81,4.15,.20)
 bal(st,'ScenicRail',(x,45.02),(x*.33,45.02),.82)
# Upper and backstage returns: observed thresholds/green room, connecting routes inferred.
for sg in (-1,1):
 x=sg*8.83
 floorplate(ba,'UpperLink',wine,*(sorted((sg*5.90,sg*9.92))),13.93,16.0,3.35,.24)
 block(ba,'SideGalleryBack',wood,(sg*9.91,30.12,3.18),(.25,35.81,6.4))
 for z in (3.35,6.62):
  floorplate(ba,'StageWingLanding',wood,*(sorted((sg*7.68,sg*9.92))),39.40,45.5,z,.28)
  bal(ba,'StageWingRail',(sg*7.74,39.4),(sg*7.74,45.5),z)
  arch(ba,'StageWingPortal',x,44.80,z,1.0,1.62,.15,.24,gold)
# Inferred switchback link makes the optionally playable upper tier reachable.
for sg in (-1,1):
 lo,hi2=sorted((sg*8.79,sg*9.89))
 floorplate(ba,'UpperTierLanding',wood,lo,hi2,39.5,40.25,6.62)
 for i in range(19):
  y=40.25+i*.274; z=6.62-(i+1)*(3.27/19)
  floorplate(ba,'UpperTierStair',wood,lo,hi2,y,y+.274,z,.26)
  if i%2==0: lamp(ba,'UpperTierStairLights',sg*9.63,y+.08,z+1.68)
# Back of the auditorium and box wings are enclosed by a shallow service room.
block(st,'RearShell',deep,(0,48.06,5.0),(20.0,.28,10.0))
for sg in (-1,1):
 block(st,'WingShell',deep,(sg*9.96,44.07,5.0),(.28,8.1,10.0))
floorplate(st,'StageCeiling',deep,-10,10,39.85,48.16,10.06,.23)
floorplate(ba,'GreenRoomFloor',floor,10,15.25,9.40,13.96,0)
block(ba,'GreenRoomWalls',mint,(15.16,11.69,1.58),(.24,4.6,3.16))
for y in (9.52,13.82):
 block(ba,'GreenRoomWalls',mint,(12.56,y,1.58),(5.1,.24,3.16))
for y in (12.82,10.18):
 block(ba,'GreenRoomWallPanels',wood,(15.02,y,1.82),(.12,1.52,2.34))
 block(ba,'GreenRoomWallPanels',mint,(14.93,y,1.82),(.09,1.31,2.13))
block(ba,'GreenRoomSettee',wine,(14.22,11.62,.39),(1.10,2.16,.25))
block(ba,'GreenRoomSettee',wine,(14.78,11.62,.72),(.25,2.18,.72))
# Additional shell at entrances; modular wall chunks leave central gaps.
for x in (-5.6,5.6):
 block(fo,'StreetWall',jade,(x,.06,4.20),(8.5,.40,8.4))
block(fo,'StreetWall',jade,(0,.06,5.57),(3,.40,5.66))
arch(fo,'StreetArch',0,.32,0,1.30,2.21,.16,.18,gold,'y',.52)
# Real doorway from foyer to green room: split the east wall around this aperture.
full=parts.pop((fo.name,'FoyerShell',jade.name))
full[3].free()
block(fo,'FoyerShell',jade,(-9.84,7,4.25),(.34,14,8.5))
for a,b in ((0,10.48),(12.81,14)):
 block(fo,'FoyerShell',jade,(9.84,(a+b)/2,4.25),(.34,b-a,8.5))
block(fo,'FoyerShell',jade,(9.84,11.645,5.62),(.34,2.33,5.76))
floorplate(ba,'GreenRoomThreshold',floor,9.59,10.02,10.48,12.81,0)
arch(ba,'GreenRoomPortal',11.645,9.66,0,1.08,2.1,.16,.25,wood,'x',.37)
# Fill the regions between the foyer portals with solid walls, not textured quads.
for side in (-1,1):
 block(fo,'ClockWallPortalInfill',sand,(side*3.70,13.82,4.21),(4.78,.36,1.66))
 block(fo,'ClockWallPortalInfill',sand,(side*9.18,13.82,4.21),(1.64,.36,1.66))
# Simple floor/collision proxies are deliberately separate from visible meshes.
for n,x1,x2,y1,y2,z in [('Foyer',-10,10,0,14,0),('House',-10,10,14,39.65,0),('Stage',-10,10,39.65,48.2,.81),('GreenRoom',9.59,15.25,9.4,13.96,0)]:
 floorplate(ph,'COL_'+n,slate,x1,x2,y1,y2,z)
for sg in (-1,1):
 tag='L' if sg<0 else 'R'
 for tier,z in enumerate((3.35,6.62)):
  floorplate(ph,'COL_Box_'+tag+str(tier),slate,*(sorted((sg*7.62,sg*9.92))),14.05,39.65,z)
 p=Vector((sg*6.65,2.89,.00));q=Vector((sg*6.65,9.17,3.325));v=q-p
 bm=getbatch(ph,'COL_Stair_'+tag,slate);rr=bmesh.ops.create_cube(bm,size=1)
 bmesh.ops.transform(bm,matrix=Matrix.Translation((p+q)/2+Vector((0,0,-.08))) @ v.to_track_quat('Y','Z').to_matrix().to_4x4() @ Matrix.Diagonal((2.28,v.length,.13,1)),verts=rr['verts'])
for c,n,m,bm in parts.values():
 if not bm.verts: bm.free();continue
 bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
 me=bpy.data.meshes.new(n+'_'+m.name)
 bm.to_mesh(me);bm.free()
 me.validate(verbose=False);me.update()
 ob=bpy.data.objects.new(n+'_'+m.name.removeprefix('M_C7_'),me);c.objects.link(ob);me.materials.append(m)
def addlight(n,type,p,power,color,size=3,target=None):
 d=bpy.data.lights.new(n,type);d.energy=power;d.color=color
 if type=='AREA': d.shape='DISK';d.size=size
 if type=='POINT':d.shadow_soft_size=size
 o=bpy.data.objects.new(n,d);li.objects.link(o);o.location=p
 if target:o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler()
for y in (2.1,6.5,11.5):
 addlight('FoyerWarm','AREA',(0,y,7.7),1700,(1,.67,.42),5,(0,y,0))
 for sg in (-1,1): addlight('ClerestoryFill','AREA',(sg*9.0,y,6.7),640,(.62,.75,1),3,(0,y,2.4))
for y in (16.5,22,27.5,33,38.1):
 addlight('HouseFill','AREA',(0,y,8.4),950,(1,.59,.33),4,(0,y,0))
 for sg in (-1,1):
  for z in (4.75,8.02):addlight('WarmBox','POINT',(sg*8.75,y,z),73,(1,.57,.24),.42)
addlight('StageBlue','AREA',(0,42.0,6.8),1900,(.44,.63,1),5,(0,46.6,2.5))
addlight('StageApron','AREA',(0,38.7,6.0),850,(1,.72,.43),5,(0,42.0,1.4))
addlight('GreenRoom','POINT',(13,11.6,2.6),130,(1,.77,.51),.55)
world=bpy.data.worlds.new('Opera House ambient');S.world=world;world.use_nodes=True
world.node_tree.nodes['Background'].inputs[0].default_value=(.29,.34,.46,1);world.node_tree.nodes['Background'].inputs[1].default_value=.32
cams=[]
for n,p,t,f in [('Foyer',(0,1.45,1.72),(0,13.7,4.12),22),('Stalls',(0,16,1.71),(0,39.85,4.74),22),('Box',(7.95,22.9,5.04),(0,36.85,4.4),21),('Stage',(0,36.5,1.71),(0,46.4,4.1),19)]:
 d=bpy.data.cameras.new(n);d.lens=f;d.clip_start=.07;d.clip_end=100
 o=bpy.data.objects.new(n,d);li.objects.link(o);o.location=p;o.rotation_euler=(Vector(t)-o.location).to_track_quat('-Z','Y').to_euler();cams.append(o)
S.camera=cams[0]; S.render.engine='CYCLES';S.cycles.samples=12;S.cycles.use_denoising=True;S.render.resolution_x=1080;S.render.resolution_y=608
S.render.image_settings.file_format='PNG';S.view_settings.view_transform='AgX'; S.render.threads_mode='FIXED';S.render.threads=6
ph.hide_render=True;ph.hide_viewport=True
visible=[o for c in (fo,au,st,ba) for o in c.objects]
assert all(len(x.data.vertices)>0 and x.scale[:]==(1,1,1) for x in visible)
for o in visible:o.data.calc_loop_triangles()
stats={'mesh_objects':len(visible),'triangles':sum(len(o.data.loop_triangles) for o in visible),'materials':len({o.data.materials[0].name for o in visible}),'bounding_box_m':[[round(min(v.co[i] for o in visible for v in o.data.vertices),3),round(max(v.co[i] for o in visible for v in o.data.vertices),3)] for i in range(3)],'collision_proxy_objects':len(ph.objects)}
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'C7_OperaHouse.blend'))
def select(obs):
 bpy.ops.object.select_all(action='DESELECT')
 for o in obs:o.select_set(True)
 bpy.context.view_layer.objects.active=obs[0]
def fbx(name,obs):
 select(obs);bpy.ops.export_scene.fbx(filepath=str(OUT/name),use_selection=True,object_types={'MESH'},apply_unit_scale=True,axis_forward='-Z',axis_up='Y',add_leaf_bones=False,mesh_smooth_type='FACE',use_triangles=True)
fbx('C7_OperaHouse_Unity.fbx',visible)
ph.hide_viewport=False
fbx('C7_OperaHouse_WalkProxies.fbx',list(ph.objects))
ph.hide_viewport=True
(OUT/'asset_stats.json').write_text(json.dumps(stats,indent=2)+'\n')
print('C7_ASSET_STATS',stats,flush=True)
if '--render' in sys.argv:
 (OUT/'Previews').mkdir(exist_ok=True)
 for c in cams:
  S.camera=c;S.render.filepath=str(OUT/'Previews'/f'{c.name}.png');bpy.ops.render.render(write_still=True)

