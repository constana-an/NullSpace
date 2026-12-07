"""C1-F1 建筑零件；坐标参数与 Unity 一致（X 东、Y 高、Z 北）。只导出可见网格。"""
import math
import json
from pathlib import Path
import bpy
from mathutils import Vector

OUT = Path(__file__).resolve().parent
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
scene.view_settings.view_transform = 'Standard'

palette = {
    'Ivory':'#F4E6D5', 'Travertine':'#E1BD9E', 'Peach':'#E4A78F',
    'Salmon':'#CD806F', 'ClayRoof':'#9E514D', 'ClayRib':'#C07663',
    'Navy':'#293149', 'NavyLt':'#454762', 'Brass':'#B89A68',
    'Garden':'#AB9E73', 'Lamp':'#FFE6B3', 'Signal':'#B7453C',
    'Chalk':'#D1AD91', 'Mortar':'#C8A98E',
}
names = {k: 'M_C1F1_' + k for k in palette}
texdir = OUT/'Textures'
texdir.mkdir(exist_ok=True)
fbxdir = OUT/'FBX'
fbxdir.mkdir(exist_ok=True)

# 暖石粉、细划痕与低对比大色差。保持暖色阶，不把每条缝画成描边。
n = 128
im = bpy.data.images.new("T_C1F1_Mineral", width=n, height=n)
pix = []
for y in range(n):
    for x in range(n):
        u, v = math.tau*x/n, math.tau*y/n
        seed = ((x * 73856093) ^ (y * 19349663) ^ 93563) & 0xffff
        grain = 0.937 + .029*math.sin(3*u+2*v) + .012*math.sin(9*u-13*v) + .018*(seed/65535-.5)
        pix += [grain,grain*.998,grain*.992,1.]
im.pixels.foreach_set(pix)
im.filepath_raw = str(texdir/'T_C1F1_Mineral.png')
im.file_format = 'PNG'
im.save()
im.pack()
recipes = {}
mats = {}
for key, code in palette.items():
    m = bpy.data.materials.new(names[key]); m.use_nodes=True
    s = tuple(int(code[i:i+2],16)/255 for i in (1,3,5))
    c = tuple(x / 12.92 if x<=.04045 else ((x+.055)/1.055)**2.4 for x in s)
    m.diffuse_color=(*c,1); p=m.node_tree.nodes.get('Principled BSDF')
    img=m.node_tree.nodes.new('ShaderNodeTexImage'); img.image=im
    m.node_tree.links.new(img.outputs['Color'],p.inputs['Base Color'])
    p.inputs['Roughness'].default_value=.72
    recipes[m.name]={'baseColorSRGB':code,'baseMap':'Textures/T_C1F1_Mineral.png','smoothness':.28}
    mats[key]=m

def box(x,y,z,w,h,d,k):
    return ([(x-w/2,y-h/2,z-d/2),(x+w/2,y-h/2,z-d/2),(x+w/2,y-h/2,z+d/2),(x-w/2,y-h/2,z+d/2),
             (x-w/2,y+h/2,z-d/2),(x+w/2,y+h/2,z-d/2),(x+w/2,y+h/2,z+d/2),(x-w/2,y+h/2,z+d/2)],
            [(0,3,2,1),(4,5,6,7),(0,1,5,4),(1,2,6,5),(2,3,7,6),(3,0,4,7)],k)

def rotate(p, axis, deg):
    t=math.radians(deg); s,c=math.sin(t),math.cos(t)
    x,y,z=p
    return (x,y*c-z*s,y*s+z*c) if axis=='x' else (x*c+z*s,y,-x*s+z*c) if axis=='y' else (x*c-y*s,x*s+y*c,z)

def turn(row,axis,deg,pivot=(0,0,0)):
    vs,fs,k=row
    return [tuple(a+b for a,b in zip(rotate(tuple(a-b for a,b in zip(v,pivot)),axis,deg),pivot)) for v in vs],fs,k

def tube(a,b,w,k,d=None):
    va,vb=Vector(a),Vector(b)
    d=d or w
    base=box(0,0,0,w,(vb-va).length,d,k)
    q=Vector((0,1,0)).rotation_difference((vb-va).normalized())
    return [tuple(q@Vector(p)+(va+vb)/2) for p in base[0]],base[1],k

report={}
def asset(name, rows, bevel=.006):
    verts=[]; fs=[]; keys=[]
    for vs,faces,k in rows:
        start=len(verts); verts += [(x,z,y) for x,y,z in vs]
        fs += [tuple(start+x for x in f) for f in faces]
        keys += [k]*len(faces)
    mesh=bpy.data.meshes.new(name)
    mesh.from_pydata(verts,[],fs); mesh.update()
    o=bpy.data.objects.new(name,mesh); scene.collection.objects.link(o)
    slots=list(dict.fromkeys(keys))
    for k in slots: mesh.materials.append(mats[k])
    uv=mesh.uv_layers.new(name='UV0_Metric')
    for poly,k in zip(mesh.polygons,keys):
        poly.material_index=slots.index(k)
        axes=(0,1) if abs(poly.normal.z)>.55 else ((1,2) if abs(poly.normal.x)>.55 else (0,2))
        for li in poly.loop_indices:
            pos=verts[mesh.loops[li].vertex_index]
            uv.data[li].uv=tuple(pos[a]/2.1 for a in axes)
    if bevel:
        m=o.modifiers.new('边缘收光','BEVEL')
        m.width=bevel; m.segments=1; m.affect='EDGES'; m.harden_normals=True
        o.modifiers.new('保留大面','WEIGHTED_NORMAL').keep_sharp=True
    bpy.ops.object.select_all(action='DESELECT')
    o.select_set(True); bpy.context.view_layer.objects.active=o
    ev=o.evaluated_get(bpy.context.evaluated_depsgraph_get()).data
    ev.calc_loop_triangles()
    report[name]={'triangles':len(ev.loop_triangles),'materials':[names[k] for k in slots]}
    assert len(ev.loop_triangles)<=3000,(name,len(ev.loop_triangles))
    bpy.ops.export_scene.fbx(filepath=str(fbxdir/f'{name}.fbx'),use_selection=True,object_types={'MESH'},
        use_triangles=True,apply_scale_options='FBX_SCALE_UNITS',axis_forward='-Z',axis_up='Y',bake_space_transform=True,
        mesh_smooth_type='FACE',use_mesh_modifiers=True,bake_anim=False,add_leaf_bones=False,path_mode='COPY',embed_textures=True)
    return o

# 终章。对称屋顶边界和铺地分两个构件；不使用深黑长条。
asset('SM_C1F1_RoofCourtGround',[
    box(0,-.060,0,19.98,.098,19.98,'Mortar'),
    *[box(x,-.015,z,3.96,.026,3.96, ('Ivory','Travertine','Chalk')[(i*2+j+(i^j))%3])
       for i,x in enumerate((-8,-4,0,4,8)) for j,z in enumerate((-8,-4,0,4,8))],
],0)
asset('SM_C1F1_RoofGardenBed',[
    box(7.43,-.010,4.8,4.62,.039,9.53,'Garden'),
    *[box(9.18,.010,z,.52,.012,.77,'Travertine') for z in (1.2,2.2,3.2,4.2,5.2,6.2,7.2,8.2)],
],0)
rim=[]
for s in (-1,1):
    for y,h,w,k in [(-.125,.23,.52,'Peach'),(.13,.19,.47,'Travertine'),(1.19,1.93,.32,'Ivory'),(2.219,.154,.46,'Peach')]:
        rim += [box(0,y,s*9.84,20.04,h,w,k),box(s*9.84,y,0,w,h,19.67-w,k)]
    for x in (-7.4,-3.7,0,3.7,7.4):
        rim += [box(x,1.14,s*9.63,.074,1.91,.078,'Peach')]
asset('SM_C1F1_RoofParapet',rim,.008)
# 比原屋盖略宽，暗红为章内意象；两坡从原有最高点之上开始。
roof=[box(0,3.234,0,3.81,.055,3.81,'ClayRoof')]
for s in (-1,1):
    roof += [turn(box(s*.962,3.457,0,1.94,.079,3.80,'ClayRoof'),'z',-s*12,(s*.962,3.457,0))]
    for z in (-1.66,-1.105,-.552,0,.552,1.105,1.66):
        roof += [turn(box(s*.962,3.510,z,1.89,.028,.045,'ClayRib'),'z',-s*12,(s*.962,3.51,z))]
roof += [box(0,3.689,0,.145,.085,3.86,'ClayRib')]
asset('SM_C1F1_ShedRoofCrown',roof,.006)

# 外立面薄型导向只沿已有路线，停在顶门净空前。
for name, spans in (
    ('SM_C1F1_FacadePathRise', [(-2.985, (a+b)/2, 10.5, .01, b-a, .115) for a,b in [(10.0,26.2)]]),
    ('SM_C1F1_FacadePathCrown', [(-2.985, 27.7, (a+b)/2, .01, .115, b-a) for a,b in [(-9.2,9.4)]]),
):
    asset(name, [box(*seg, 'Lamp') for seg in spans], 0)

# 花园护栏：贴合已有碰撞，只有竖杆，无可踩横档。模块长边为 Z。
def rail(span,name):
    rows=[]
    for x in (0,):
        rows += [box(x,1.651,0,.141,.064,span-.035,'Navy'),box(x,1.050,0,.27,.094,span-.035,'Travertine')]
    for i in range(round(span/.16)):
        z=-span/2+.078+i*(span-.156)/(round(span/.16)-1)
        major=(i%8==0)
        rows += [box(0,1.387,z,.081 if major else .038,.605,.083 if major else .031,'Navy')]
        if major: rows += [box(0,1.566,z,.088,.055,.091,'Brass')]
    asset(name,rows,0)
rail(9.69,'SM_C1F1_GardenRailLong')
rail(4.59,'SM_C1F1_GardenRailShort')

# 套在生成门框之外；开口、门膜和运行时着色保持原样。
def portal(name, inner, height, number):
    edge=inner/2
    rows=[]
    for s in (-1,1):
        rows += [box(s*(edge+.26),height/2,0,.33,height,.324,'Ivory'),
                 box(s*(edge+.435),height/2,0,.035,height-.26,.368,'Salmon'),
                 box(s*(edge+.25),.18,0,.42,.26,.395,'Navy'),
                 box(s*(edge+.25),height-.105,0,.41,.194,.401,'Travertine')]
    rows += [box(0,height+.133,0,inner+.82,.263,.364,'Ivory'),
             box(0,height+.300,0,inner+1.03,.067,.457,'Salmon'),
             box(0,height+.204,.191,number,.079,.026,'Brass')]
    asset(name,rows,.008)
portal('SM_C1F1_GardenGate',2.33,2.69,1.68)
portal('SM_C1F1_FinalFacadePortal',2.37,2.53,1.13)
portal('SM_C1F1_PenroseExit',2.35,2.52,.81)
asset('SM_C1F1_ExitLandingInlay',[
    box(.40,-.009,0,.79,.018,2.58,'Travertine'),box(.77,.0035,0,.05,.009,2.55,'Brass'),
    *[box(.56,.001,z,.31,.008,.14,'ClayRib') for z in (-.89,-.58,.58,.89)],
],0)

# C 的纵深信息沿 X：灯的小横面指向房间自己的上方，不能遮住 U 的窗。
for s in (-1,1):
    ribs=[]
    for x in (-5.25,-3.75,-2.25,-.75,.75,2.25,3.75,5.25):
        if s==-1 and -5.2<x<1.6: continue
        ribs += [box(x,2.06,s*2.905,.13,3.78,.15,'Travertine'),
                 box(x+.112,2.89,s*2.801,.12,.76,.083,'Navy'),
                 box(x+.17,2.89,s*2.758,.047,.65,.049,'Lamp')]
    ribs += [box(0,3.89,s*2.91,14.74,.13,.13,'Salmon')]
    if s==1:
        ribs += [box(0,.23,2.902,14.72,.305,.06,'Navy'),box(0,.426,2.862,14.74,.037,.046,'Brass')]
    asset('SM_C1F1_ChuteNorth' if s==1 else 'SM_C1F1_ChuteSouth',ribs,.005)
asset('SM_C1F1_TrayCompass',[
    *[box(.6,.004,z,2.06,.008,.034,'Peach') for z in (1.384,3.416)],
    *[box(x,.004,2.4,.034,.008,1.998,'Peach') for x in (-.430,1.630)],
    *[box(.6,.002,z,.34,.010,.14,'Brass') for z in (3.53,3.72,3.91)],
    box(.6,.006,3.678,.047,.008,.549,'Peach'),
],0)
asset('SM_C1F1_PortholeJambs',[
    *[box(.575+s*3.289,1.9,3.937,.19,2.77,.15,'Travertine') for s in (-1,1)],
    box(.575,.506,3.939,6.74,.16,.168,'Navy'),
    box(.575,3.30,3.937,6.76,.156,.15,'Peach'),
    *[box(.575+s*2.875,.570,3.853,.42,.043,.081,'Brass') for s in (-1,1)],
],.007)

def curb(span,name):
    asset(name,[box(0,.116,0,span,.231,.197,'NavyLt'),
        box(0,.240,0,span-.018,.017,.184,'Travertine'),
        *[box(x,.250,0,.081,.004,.117,'Brass') for x in (-span/2+.22,0,span/2-.22)]
    ],0)
curb(5.10,'SM_C1F1_CurbShort')
curb(8.00,'SM_C1F1_CurbLong')
# 小房间靠墙表面收口，无伸进走道的家具。
def service(name,key):
    asset(name,[box(0,2.15,0,3.55,2.96,.104,'Ivory'),
        box(0,.57,.048,3.58,.437,.112,'Navy'),
        box(0,3.66,.083,3.86,.137,.112,'Peach'),
        *[box(x,2.24,.038,.038,2.15,.073,'Brass') for x in (-1.33,0,1.33)],
        box(0,2.82,.101,1.64,.49,.137,key),
        *[box(x,2.82,.172,.079,.36,.031,'Lamp') for x in (-.59,.59)]
    ],.008)
service('SM_C1F1_PlateServiceWall','Salmon')
service('SM_C1F1_MaintenanceWall','NavyLt')
service('SM_C1F1_ExitAlcove','ClayRib')
asset('SM_C1F1_AccessPlaque',[
    box(0,0,0,1.95,.39,.101,'Navy'),
    box(0,0,.051,1.78,.27,.024,'Ivory'),
    *[box(x,0,.043,.075,.114,.028,'Brass') for x in (-.94,.94)],
],0)

(OUT/'Materials.json').write_text(json.dumps({'materialRecipes':recipes},indent=2)+'\n')
(OUT/'BuildReport.json').write_text(json.dumps(report,indent=2)+'\n')
# Blender 源文件用物件陈列视图；导出在陈列位移之前，FBX 仍用关卡原点。
scene["origin_note"] = "FBX uses the authored placement origin. Saved object locations only arrange the source file."
groups = {
    '01_楼顶庭院': ('Roof','Shed','FinalFacade','FacadePath'),
    '02_花园围栏': ('Garden','GardenGate'),
    '03_滑道机关': ('Chute','Tray','Porthole'),
    '04_楼梯与门牌': ('Curb','PlateService','Maintenance','ExitAlcove','Access','Penrose','ExitLanding'),
}
assets=sorted((o for o in scene.objects if o.type=='MESH' and o.name.startswith('SM_C1F1_')),key=lambda o:o.name)
for i,(name,prefs) in enumerate(groups.items()):
    col=bpy.data.collections.new(name)
    scene.collection.children.link(col)
    members=[o for o in assets if o.name[len('SM_C1F1_'):].startswith(prefs) and o.users_collection[0]==scene.collection]
    for j,o in enumerate(members):
        old=o.users_collection[0]; col.objects.link(o); old.objects.unlink(o)
        corners=list(o.bound_box)
        x0,x1=min(p[0] for p in corners),max(p[0] for p in corners)
        y0,y1=min(p[1] for p in corners),max(p[1] for p in corners)
        z0=min(p[2] for p in corners)
        o["fbx_origin"]=[0.,0.,0.]
        o.location=(24*(j%8)-(x0+x1)*.5,34*i+24*(j//8)-(y0+y1)*.5,-z0)
assert all(o.users_collection[0]!=scene.collection for o in assets), [o.name for o in assets if o.users_collection[0]==scene.collection]
bpy.ops.object.select_all(action='DESELECT')
for w in bpy.data.workspaces:
    for screen in w.screens:
        for area in screen.areas:
            if area.type=='VIEW_3D':
                area.spaces.active.region_3d.view_location=(84,50,0)
                area.spaces.active.region_3d.view_distance=153
                area.spaces.active.region_3d.view_rotation=__import__('mathutils').Euler((math.radians(55),0,math.radians(-15)),'XYZ').to_quaternion()
                area.spaces.active.shading.color_type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/'C1_F1_NewBeats.blend'),compress=True)
