"""Collider-free blank plates and C1/C2 micro-detail kit. Local -Y faces the viewer."""
import sys, json, math
from pathlib import Path
import bpy, bmesh
from mathutils import Vector

root=Path(sys.argv[sys.argv.index("--")+1]).resolve()
root.mkdir(exist_ok=True,parents=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.preferences.filepaths.save_version=0
sc=bpy.context.scene
sc.name="NULL SPACE / Wayfinding and Art_v2 Details"
sc.unit_settings.system="METRIC"
def srgb(h):
    def linear(x): return x/12.92 if x<=.04045 else ((x+.055)/1.055)**2.4
    return tuple(linear(int(h[i:i+2],16)/255) for i in (0,2,4))+(1,)
def material(name,hexcode,metal=0):
    m=bpy.data.materials.new("M_NSW_"+name)
    m.diffuse_color=srgb(hexcode)
    p=next(n for n in m.node_tree.nodes if n.type=="BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value=m.diffuse_color
    p.inputs["Metallic"].default_value=metal
    p.inputs["Roughness"].default_value=.58 if metal else .78
    return m
navy=material("Navy","1F2A3C")
blue=material("Slate","4C5773")
ivory=material("Ivory","F1E5D2")
concrete=material("WarmConcrete","AD9A94")
salmon=material("Peach","E5A38E")
dark=material("Recess","252431")
iron=material("Iron","505361",.42)
bronze=material("Bronze","A17C4A",.57)
paper=material("Paper","E6D9C6")
enamel=material("Enamel","EFEBDD")
green=material("ForestHeader","405B53")
stone=material("Limestone","B3AA9C")
cedar=material("DarkCedar","4A3226")
grain=material("CedarEndgrain","795544")
opal=material("Opal","F6D9B3")
pale=next(n for n in opal.node_tree.nodes if n.type=="BSDF_PRINCIPLED")
pale.inputs["Emission Color"].default_value=opal.diffuse_color
pale.inputs["Emission Strength"].default_value=.3

objects=[]
assembly=[]
def opts(o,n,m):
    o.name=n
    o.data.materials.append(m)
    assembly.append(o)
    return o
def box(n,x,z,w,h,mat,front=.03,back=0,bevel=.004):
    bpy.ops.mesh.primitive_cube_add(size=1,location=(x,-(front+back)/2,z))
    o=opts(bpy.context.object,n,mat)
    o.dimensions=(w,front-back,h)
    bpy.ops.object.transform_apply(location=False,rotation=False,scale=True)
    if bevel:
        b=o.modifiers.new("Beveled edges","BEVEL")
        b.width=min(bevel,(front-back)*.44,w*.15,h*.15)
        b.segments=2
        bpy.ops.object.modifier_apply(modifier=b.name)
    return o
def bolt(n,x,y,z,r,depth,mat,vertices=8,axis="Y"):
    bpy.ops.mesh.primitive_cylinder_add(vertices=vertices, radius=r,depth=depth, location=(x,y,z))
    o=opts(bpy.context.object,n,mat)
    if axis=="Y":
        o.rotation_euler.x=math.pi/2
    return o
def face(w,h,m,front=.048,bevel=.008):
    box("Face",0,0,w,h,m,front=front,bevel=bevel)
def screws(w,h,m,front):
    for x in (-w*.476,w*.476):
        for z in (-h*.21,h*.21):
            box("Fastener",x,z,.012,.012,m,front=front+.012,back=front-.008,bevel=0)
def line(z,w,m,depth,height=.007,x=0):
    box("InsetLine",x,z,w,height,m,front=depth+.003,back=depth-.001,bevel=.0006)
def end(name, dims, use, textfield=None):
    bpy.ops.object.select_all(action="DESELECT")
    for o in assembly:
        o.select_set(True)
    bpy.context.view_layer.objects.active=assembly[0]
    bpy.ops.object.join()
    o=bpy.context.object
    o.name=name
    bpy.context.scene.cursor.location=(0,0,0)
    bpy.ops.object.origin_set(type="ORIGIN_CURSOR")
    bpy.ops.object.transform_apply(location=False,rotation=True,scale=True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(island_margin=.017)
    bpy.ops.object.mode_set(mode="OBJECT")
    bm=bmesh.new()
    bm.from_mesh(o.data)
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges),name
    assert min(f.calc_area() for f in bm.faces)>1e-9,name
    bmesh.ops.triangulate(bm,faces=list(bm.faces))
    bm.to_mesh(o.data)
    bm.free()
    o.asset_mark()
    o["suggested_use"]=use
    if textfield:
        o["text_window_width_m"],o["text_window_height_m"]=textfield
        o["keep_runtime_text"]=True
    bpy.context.view_layer.update()
    assert abs(o.dimensions.x-dims[0])<.001 and abs(o.dimensions.z-dims[1])<.001
    objects.append(o)
    assembly.clear()

# Nonsemantic accent is intentionally never Signal Red.
face(1.04,.40,navy,.037)
box("CeramicInset",0,0,.957,.315,ivory,.047,.031,.004)
line(.119,.75,blue,.047,.012)
line(-.117,.75,blue,.047)
screws(1.04,.40,iron,.037)
end("SM_NSW_C1_ArchitecturalPlate",(1.04,.40),"C1, engraved architectural tag; live navy text",(.75,.21))

face(.94,.43,iron,.045)
box("UtilityBacker",0,0,.83,.34,navy,.058,.038,.005)
line(.133,.78,bronze,.057,.017)
for i in range(3):
    box("MaintenanceMark",-.33+i*.048,-.12,.025,.016,concrete,.061,.056,.002)
screws(.94,.43,bronze,.045)
end("SM_NSW_C2_PressedUtilityPlate",(.94,.43),"C2, parcel and service route plates; live ivory text",(.68,.205))

face(.76,.44,dark,.027,.003)
box("HeavyPaper",-.006,.003,.695,.374,paper,.034,.023,.0014)
box("UpperFold",.26,.137,.15,.068,ivory,.040,.029,.002)
line(-.142,.57,concrete,.034,.005)
end("SM_NSW_C3_FoldedPaperPlate",(.76,.44),"C3 Paper; live charcoal text",(.54,.21))

face(.88,.39,enamel,.023)
box("Header",0,.169,.836,.027,green,.032,.017,.002)
screws(.88,.39,iron,.024)
end("SM_NSW_C4_EnamelWayfinding",(.88,.39),"C4 secondary directional sign; keep existing classroom system and exit signs",(.68,.19))

face(1.22,.44,stone,.044,.015)
box("InsetLetterBed",0,0,1.138,.356,navy,.049,.041,.008)
line(.14,.96,bronze,.048,.006)
line(-.14,.96,bronze,.048,.006)
end("SM_NSW_C5_StoneAndBronzePlaque",(1.22,.44),"C5, monument secondary gallery and utility entrances; live ivory text",(.94,.25))

face(.44,.60,cedar,.024,.007)
box("CedarLip",0,.272,.43,.041,grain,.043,.020,.005)
box("CedarFoot",0,-.276,.418,.038,grain,.035,.019,.004)
end("SM_NSW_C6_CedarTag",(.44,.60),"C6 existing side-jamb footprint (0.44 x 0.60 m); live ivory name and link text",(.38,.45))

face(1.45,.23,navy,.105,.014)
box("OpalDiffuser",0,0,1.28,.143,opal,.123,.101,.013)
for x in (-.676,.676):
    bolt("Retainer",x,-.105,0,.014,.018,iron)
end("SM_NSW_ArtV2_RecessedWallLamp",(1.45,.23),"Mount above eye line, 0.123 m projection. Add engine light only if needed.")

face(.68,.28,navy,.027,.006)
box("DarkReturn",0,0,.585,.194,dark,.035,.020,.006)
for i in range(5):
    box("Louver",-0.006,.063-i*.031,.55,.012,iron,.050,.029,.003)
screws(.68,.28,iron,.026)
end("SM_NSW_ArtV2_ReturnVent",(.68,.28),"Mount flush above eye line, 0.048 m projection; no collision.")

face(1.80,.098,concrete,.022,.004)
box("ServiceSpine",0,0,1.74,.034,navy,.038,.021,.006)
for x in (-.73,-.25,.25,.73):
    box("Clip",x,0,.047,.072,iron,.050,.025,.004)
end("SM_NSW_ArtV2_ServiceConduit",(1.80,.098),"Repeat by 1.80 m on inactive walls. Never use Signal Red and never cross doors.")

face(1.80,.031,concrete,.004,.0012)
line(0,1.748,blue,.004,.008)
end("SM_NSW_ArtV2_FloorJoint",(1.80,.031),"Rotate 90 degrees onto floor. Maximum thickness 7 mm, visual only; do not cross puzzle markings.")

qa={}
for o in objects:
    bpy.ops.object.select_all(action="DESELECT")
    o.select_set(True)
    bpy.context.view_layer.objects.active=o
    o.data.calc_loop_triangles()
    expected=len(o.data.loop_triangles)
    path=root/(o.name+".fbx")
    bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,use_triangles=True,object_types={"MESH"},axis_forward="-Z",axis_up="Y",apply_unit_scale=True,apply_scale_options="FBX_SCALE_UNITS",bake_space_transform=True,bake_anim=False)
    prior=set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=str(path))
    new=set(bpy.data.objects)-prior
    assert len(new)==1
    rt=new.pop()
    bpy.context.view_layer.update()
    rt.data.calc_loop_triangles()
    assert len(rt.data.loop_triangles)==expected
    assert all(abs(a-b)<.001 for a,b in zip(sorted(o.dimensions),sorted(rt.dimensions)))
    assert len(o.data.materials)==len(rt.data.materials)
    qa[o.name]={"dimensions_WDH_m":list(o.dimensions),"triangles":expected,"material_slots":len(o.data.materials),
                "use":o["suggested_use"],"text_window_m":[o["text_window_width_m"],o["text_window_height_m"]] if o.get("keep_runtime_text") else None}
    bpy.data.objects.remove(rt,do_unlink=True)
bpy.ops.wm.save_as_mainfile(filepath=str(root/"Wayfinding_ArtV2.blend"))
(root/"WayfindingQA.json").write_text(json.dumps(qa,indent=2))
print("WAYFINDING VERIFIED",len(objects))
