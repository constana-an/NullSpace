"""Two actual Cycles passes: the store image shows a warm hall inside the court's 3.6 m utility shed."""
import bpy,math,os,sys,json
from pathlib import Path
from mathutils import Vector
from bpy_extras.object_utils import world_to_camera_view
HERE=Path(__file__).resolve().parent
# Output location and format are explicit; never overwrite the reference main capsule.
folder, variant=sys.argv[sys.argv.index("--")+1:sys.argv.index("--")+3]
rules={
 "Header":((920,430),33.8,(-.90,-.65,1.53),(.055,.403,.235,.735)),
 "Small":((462,174),30,(-1.04,-.65,1.68),(.047,.455,.15,.83)),
 "LibraryCapsule":((600,900),43,(.0,-.80,2.07),(.077,.923,.793,.920)),
 "Hero":((3840,1240),35,(0,-1.865,1.14),(.0,.0,.0,.0))
}
resolution,lens,target,title_area=rules[variant]
P=Path(folder).resolve()/variant
P.mkdir(parents=True,exist_ok=False)
bpy.ops.wm.read_factory_settings(use_empty=True)
sc=bpy.context.scene
def hexcol(v):
    def f(c):return c/12.92 if c<.04045 else ((c+.055)/1.055)**2.4
    return tuple(f(int(v[i:i+2],16)/255) for i in (0,2,4))+(1,)
def mat(n,h,rough=.58,metal=0,emit=0,grain=0):
    m=bpy.data.materials.new(n);m.diffuse_color=hexcol(h)
    p=next(n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED')
    p.inputs['Base Color'].default_value=m.diffuse_color;p.inputs['Roughness'].default_value=rough;p.inputs['Metallic'].default_value=metal
    p.inputs['Emission Color'].default_value=m.diffuse_color;p.inputs['Emission Strength'].default_value=emit
    if grain:
        nodes=m.node_tree.nodes;l=m.node_tree.links
        co=nodes.new('ShaderNodeTexCoord');noi=nodes.new('ShaderNodeTexNoise');noi.inputs['Scale'].default_value=6.0;noi.inputs['Detail'].default_value=3
        l.new(co.outputs['Object'],noi.inputs['Vector'])
        bu=nodes.new('ShaderNodeBump');bu.inputs['Strength'].default_value=grain;bu.inputs['Distance'].default_value=.048
        l.new(noi.outputs['Fac'],bu.inputs['Height']);l.new(bu.outputs['Normal'],p.inputs['Normal'])
    return m
stage='court';groups={'hall':[],'court':[]}
def reg(o):groups[stage].append(o);return o
def cube(n,p,d,m,b=.009):
    bpy.ops.mesh.primitive_cube_add(size=1,location=p);o=bpy.context.object;o.name=n;o.dimensions=d
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    o.data.materials.append(m)
    if b>0:
        bev=o.modifiers.new('Cut edges','BEVEL');bev.width=b;bev.segments=2
        norm=o.modifiers.new('Weighted normals','WEIGHTED_NORMAL');norm.keep_sharp=True
    return reg(o)
def point(n,kind,p,e,h,size,target):
    data=bpy.data.lights.new(n,kind);o=bpy.data.objects.new(n,data);sc.collection.objects.link(o);o.location=p
    o.rotation_euler=(Vector(target)-o.location).to_track_quat('-Z','Y').to_euler();data.energy=e;data.color=hexcol(h)[:3]
    if kind=='AREA':data.shape='DISK';data.size=size
    if kind=='SUN':data.angle=math.radians(size)
    return reg(o)
blue=mat('Deep Twilight Concrete','354457',.82,0,0,.15)
paves=[mat('Blue Concrete '+str(i),h,.66,0,0,.16) for i,h in enumerate(['4A586B','536274','46586C','617181','59697B'])]
lightsteel=mat('Shed Border Navy','182B3E',.39,.45)
steelstripe=mat('Shed Weathered Trim','647C87',.48,.25)
warmstone=mat('Hall Cream Mineral','C4A686',.58,0,0,.15)
warmalt=mat('Hall Champagne Limestone','E3C7A2',.49,0,0,.14)
wood=mat('Hall Rafter Bronze','88654D',.65)
light=mat('Warm Light Slot','FFD39E',.35,0,2.6)
iv=mat('Wordmark','F6EBD9',.45,0,1.35)
mark=mat('Wordmark Mark','F6CE96',.44,0,.65)
strip=mat('Recessed Paving Inlay','A98D71',.49,.24)
# A continuous shed skin avoids the hard dark gaps visible on the gameplay LOD
# at this camera distance. Keep the 3.6 m exterior footprint and 2.2 m front opening.
zinc=mat("Pressed smoke-blue zinc","5A687D",.52,.25,0,.025)
patina=mat("Raised standing seams","778391",.52,.23)
roof=mat("Shed standing seam roof","3D4C64",.44,.32)
trim=mat("End rail painted navy","263753",.44,.25)
for side in (-1,1):
    cube("Side blue zinc shell",(side*1.75,0,1.54),(.10,3.60,3.08),zinc,.012)
    cube("Front jamb cladding",(side*1.454,-1.744,1.121),(.692,.112,2.242),zinc,.008)
    cube("Square rainwater flashing",(side*1.764,-1.795,1.54),(.071,.051,3.08),trim,.006)
    cube("Mid-wall shadow drain",(side*1.78,-.05,1.08),(.035,3.38,.030),trim,.004)
    for i in range(11):
        y=-1.58+i*.315
        cube("Side pressed seam",(side*1.797,y,1.55),(.025,.021,3.02),patina,.004)
    for i in range(3):
        x=side*(1.174+i*.216)
        cube("Front pressed seam",(x,-1.803,1.119),(.015,.016,2.208),patina,.003)
cube("Front header continuous skin",(0,-1.744,2.669),(3.6,.112,.858),zinc,.01)
for i in range(17):
    cube("Header seam",(-1.64+.205*i,-1.805,2.674),(.015,.016,.785),patina,.003)
cube("Back skin",(0,1.747,1.54),(3.49,.10,3.08),zinc,.006)
cube("Roof slab",(0,0,3.125),(3.60,3.60,.15),roof,.014)
for i in range(12):
    cube("Roof seam",(-1.65+.30*i,0,3.201),(.035,3.57,.025),patina,.005)
cube("Flashing drip rail",(0,-1.802,3.086),(3.6,.048,.044),trim,.006)
for x in (-1.43,1.43):
    cube("Service air grille",(x,-1.812,1.78),(.29,.030,.19),trim,.009)
    for i in range(5):
        cube("Dark slat",(x,-1.833,1.714+.031*i),(.243,.018,.012),patina,.004)
for i in range(16):
    for j in range(-11 if variant=="Hero" else 0,15):
        cube('Courtyard Flagstone',(i*1.35-10.125,j*1.20-12.3,-.079),(1.342,1.192,.156),paves[(i*11+j*7+i*j*2)%5],.007)
cube('Courtyard Ground Core',(0,-8 if variant=='Hero' else -3,-.189),(26,36 if variant=='Hero' else 22,.16),blue,0)
for x in (-10.85,10.85):
    cube('Side Perimeter',(x,-1.9,1.015),(.37,21.3,2.03),blue,.02)
    cube('Perimeter Cap',(x,-1.9,2.064),(.45,21.31,.082),steelstripe,.01)
    if variant=='Hero':
        cube('Extended side perimeter',(x,-18.925,1.015),(.37,12.75,2.03),blue,.02)
        cube('Extended perimeter cap',(x,-18.925,2.064),(.45,12.75,.082),steelstripe,.01)
for i in range(13):
    x=(i-6)*1.62
    cube('Rear Mineral Panel',(x,8.85,1.09),(1.608,.32,2.18),paves[(i*2+3)%5],.012)
cube('Rear Parapet Cap',(0,8.85,2.267),(21.1,.45,.143),darkmetal if 'darkmetal' in globals() else lightsteel,.01)
for x in (-1.1,1.1):
    cube('Navy Portal Uprights',(x,-1.803,1.124),(.144,.136,2.248),lightsteel,.008)
cube('Navy Portal Lintel',(0,-1.803,2.253),(2.344,.136,.15),lightsteel,.010)
for x in (-1.033,1.033):
    cube('Inner Thin Weather Seal',(x,-1.879,1.1),(.018,.015,2.21),steelstripe,.002)
cube('Steel Threshold',(0,-1.867,.008),(2.19,.312,.027),steelstripe,.003)
for i in range(3):
    y=-3.2-i*.83
    for x in (-.91,.91):cube('Approach Paving Inlay',(x,y,.002),(.032,.39,.011),strip,.001)
point('Low amber horizon','SUN',(-8,-7,3),2.1,'FFBF96',2,(4,1,1.35))
point('Steel-blue sky fill','AREA',(2,-3,11),1400,'A9C6F8',8,(0,0,1.2))
point('Shed rim from behind','AREA',(5,6,8),1100,'758DB5',6,(0,0,1.5))
world=bpy.data.worlds.new('Blue dusk');sc.world=world;
bg=world.node_tree.nodes.get('Background');bg.inputs[0].default_value=hexcol('7186AA');bg.inputs[1].default_value=.44
coord=world.node_tree.nodes.new("ShaderNodeTexCoord")
xyz=world.node_tree.nodes.new("ShaderNodeSeparateXYZ")
world.node_tree.links.new(coord.outputs["Normal"],xyz.inputs[0])
ramp=world.node_tree.nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position=.00;ramp.color_ramp.elements[0].color=hexcol("BD8795")
ramp.color_ramp.elements[1].position=.22;ramp.color_ramp.elements[1].color=hexcol("485B8D")
world.node_tree.links.new(xyz.outputs["Z"],ramp.inputs[0])
world.node_tree.links.new(ramp.outputs[0],bg.inputs[0])
camd=bpy.data.cameras.new('Capsule camera');cam=bpy.data.objects.new('Capsule camera',camd);sc.collection.objects.link(cam);sc.camera=cam
camd.lens=lens;camd.sensor_width=36;camd.sensor_fit="HORIZONTAL"
C=Vector((-8.5,-24.5,3.26) if variant=="Hero" else (-2.75,-8.98,2.52));goal=Vector(target)
cam.location=C;cam.rotation_euler=(goal-C).to_track_quat('-Z','Y').to_euler()
rot=cam.rotation_euler.copy()
portal_y=-1.866;hall_y=26;O=Vector((0,hall_y-portal_y,0))
stage='hall'
cube('Hall continuous base',(0,hall_y+15,-.2),(25,33,.40),warmstone,.013)
for i in range(14):
    for j in range(24):
        m=warmalt if (i+j*3)%7 in (2,4) else warmstone
        cube('Hall terrazzo tile',((i-6.5)*1.7,hall_y+.70+j*1.31,.008),(1.689,1.301,.025),m,.005)
for s in (-1,1):
    cube('Hall high sidewall',(s*12.13,hall_y+15.5,5.0),(.40,32,10.0),warmstone,.018)
    for y in (3.25,7.3,12.2,18.1,25.5):
        x=s*4.62-1.45
        cube('Hall limestone monolithic column',(x,hall_y+y,4.96),(1.20,1.05,9.42),warmalt,.034)
        for z,w,h in ((.23,1.42,.46),(.55,1.30,.16),(9.71,1.44,.42)):
            cube('Hall column plinth-cap',(x,hall_y+y,z),(w,w*.86,h),warmstone,.016)
        for i in range(5):
            u=(i-2)*.184
            cube('Pillar shallow fluting',(x+u,hall_y+y-.529,4.83),(.061,.035,8.15),warmstone,.005)
cube('Hall north wall',(0,hall_y+31.42,4.88),(24,.45,9.76),warmstone,.036)
cube('Hall far barrier',(0,hall_y+22.31,1.45),(23.98,.40,2.9),warmalt,.024)
cube('Hall coffer soffit',(0,hall_y+15.55,10.04),(24,31.32,.28),warmstone,.020)
for i in range(8):
    y=hall_y+1.6+i*4.1
    cube('Hall deep transverse beam',(0,y,9.61),(24,.51,.48),wood,.014)
for x in (-8.2,-4.2,0,4.2,8.2):
    cube('Hall longitudinal batten',(x,hall_y+15,9.70),(.19,30,.13),wood,.015)
    cube('Hall Long Amber Rail',(x,hall_y+15,9.61),(.074,30,.028),light,.005)
for y in (2.4,8.1,14.8,23.0):
    point('Hall high gold bounce','AREA',(1.0,hall_y+y,8.0),710,'FFD7AB',6,(0,hall_y+y+2,0))
point('Hall focus light','AREA',(-7.8,hall_y+12.0,7.7),1350,'FFD6A4',4,(2.1,hall_y+17.6,2))
point('Hall warm cap' ,'AREA',(1.0,hall_y+26.3,5.0),1600,'FFBE79',5,(0,hall_y+10,5))
sc.render.engine='CYCLES';sc.cycles.samples=20;sc.cycles.use_denoising=True
sc.cycles.use_adaptive_sampling=True;sc.cycles.adaptive_threshold=.045
sc.render.resolution_x,sc.render.resolution_y=resolution;sc.render.resolution_percentage=100
sc.cycles.samples=28 if variant=='Hero' else 24
sc.render.threads_mode='FIXED';sc.render.threads=5
sc.render.film_transparent=False;sc.render.image_settings.color_mode='RGB'
sc.view_settings.view_transform='Standard'
# First pass remains linear EXR, with the exact camera offset from one portal plane to the other.
for o in groups['court']:o.hide_render=True
bg.inputs[1].default_value=.19
cam.location=C+O
sc.render.image_settings.file_format='OPEN_EXR';sc.render.image_settings.color_depth='16'
exr=P/'HallPortalPass.exr';sc.render.filepath=str(exr);bpy.ops.render.render(write_still=True)
for o in groups['hall']:o.hide_render=True
for o in groups['court']:o.hide_render=False
bg.inputs[1].default_value=.57
cam.location=C;cam.rotation_euler=rot
stage='court'
pm=bpy.data.materials.new('Portal film: view-matched Cycles hall')
nt=pm.node_tree;nt.nodes.clear()
out=nt.nodes.new('ShaderNodeOutputMaterial');coords=nt.nodes.new('ShaderNodeTexCoord')
im=nt.nodes.new('ShaderNodeTexImage');im.image=bpy.data.images.load(str(exr));im.image.pack();im.extension='EXTEND'
emit=nt.nodes.new('ShaderNodeEmission');emit.inputs['Strength'].default_value=.92
nt.links.new(coords.outputs['Window'],im.inputs['Vector']);nt.links.new(im.outputs['Color'],emit.inputs['Color']);nt.links.new(emit.outputs['Emission'],out.inputs['Surface'])
door=cube('Portal film', (0,portal_y+.002,1.113),(2.056,.008,2.195),pm,0)
door.visible_shadow=False;door.visible_diffuse=False
point('Warm light spills onto courtyard','AREA',(0,portal_y-.082,1.18),167,'FFD0A0',2.15,(0,-5.1,.1))
# Editable render uses local coordinates within its own folder, with the portal pass packed.
sc.view_settings.view_transform='AgX';sc.view_settings.exposure=.33
sc.render.image_settings.file_format='PNG';sc.render.image_settings.color_depth='8'
# This series renders the hall plate and finished capsule, not an unnecessary third pass.
if variant=="Hero":
    bpy.context.view_layer.update()
    safe=[]
    for x in (-1.17,1.17):
        for z in (.0,2.33):
            p=world_to_camera_view(sc,cam,Vector((x,portal_y,z)))
            u,v=p.x*resolution[0],(1-p.y)*resolution[1]
            assert 1490 <= u <= 2350 and 430 <= v <= 810,(u,v)
            safe.append([round(u,2),round(v,2)])
    assert all(o.type != 'FONT' for o in sc.objects)
    proof={'size_px':resolution,'door_corners_px':safe,'safe_area_px':[1490,430,2350,810],'text':'none'}
    (P/'Hero_Framing_QA.json').write_text(json.dumps(proof,indent=2))
    sc.render.filepath="//NULL_SPACE_Library_Hero_3840x1240.png"
    bpy.context.preferences.filepaths.save_version=0
    bpy.ops.wm.save_as_mainfile(filepath=str(P/'NULL_SPACE_Library_Hero.blend'))
    bpy.ops.render.render(write_still=True)
    sys.exit(0)
# Camera-plane typography, triangulated to avoid system font dependency in the .blend.
font=bpy.data.fonts.get('Bfont')
for pick in ['/System/Library/Fonts/Supplemental/DIN Alternate Bold.ttf','/System/Library/Fonts/Supplemental/Arial Bold.ttf']:
    if Path(pick).is_file():
        font=bpy.data.fonts.load(pick);break
def text(t,x,y,cap):
    fd=bpy.data.curves.new(t,'FONT');fd.body=t;fd.size=cap;fd.space_character=1.20
    if font:fd.font=font
    ob=bpy.data.objects.new(t,fd);sc.collection.objects.link(ob);ob.parent=cam;ob.location=(x,y,-1.05);fd.materials.append(iv)
    bpy.context.view_layer.objects.active=ob;bpy.ops.object.select_all(action='DESELECT');ob.select_set(True)
    bpy.ops.object.convert(target='MESH')
    return bpy.context.object
# Fit the two-line horizontal brand and the centered single-line portrait brand optically.
frame=[v*(1.05/-v.z) for v in camd.view_frame(scene=sc)]
left,right=min(v.x for v in frame),max(v.x for v in frame)
bottom,top=min(v.y for v in frame),max(v.y for v in frame)
def px(v):return left+v*(right-left)
def py(v):return bottom+v*(top-bottom)
x0,x1,y0,y1=title_area
words=["NULL SPACE"] if variant=="LibraryCapsule" else ["NULL","SPACE"]
logo=[text(w,0,0,1.0) for w in words]
bbox=lambda o: (min(v.co.x for v in o.data.vertices),max(v.co.x for v in o.data.vertices),
               min(v.co.y for v in o.data.vertices),max(v.co.y for v in o.data.vertices))
bounds=[bbox(o) for o in logo]
line=(py(y1)-py(y0))/len(logo)
s=min((px(x1)-px(x0))/max(q[1]-q[0] for q in bounds),.84*line/max(q[3]-q[2] for q in bounds))
for i,(ob,bb) in enumerate(zip(logo,bounds)):
    cx=(px(x0)+px(x1))*.5 if variant=="LibraryCapsule" else px(x0)
    cy=py(y1)-(i+.5)*line
    ob.scale=(s,s,s)
    ob.location=(cx-(bb[0]+bb[1])*.5*s if variant=="LibraryCapsule" else cx-bb[0]*s,
                 cy-(bb[2]+bb[3])*.5*s,-1.05)
bpy.context.view_layer.update()
for ob in logo:
    for vert in ob.data.vertices:
        v=world_to_camera_view(sc,cam,ob.matrix_world@vert.co)
        assert .025<v.x<.975 and .04<v.y<.965,(variant,v)
if variant!="LibraryCapsule":
    stroke=cube("Wordmark bar",(0,0,0),((px(x1)-px(x0))*.16,.006,.001),mark,0)
    stroke.parent=cam;stroke.location=(px(x0)+(px(x1)-px(x0))*.08,py(min(.92,y1+.056)),-1.049)
sc.render.filepath=f"//NULL_SPACE_{variant}_{resolution[0]}x{resolution[1]}.png"
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(P/f'NULL_SPACE_{variant}_Capsule.blend'))
bpy.ops.render.render(write_still=True)
print('STORE CAPSULE READY')
