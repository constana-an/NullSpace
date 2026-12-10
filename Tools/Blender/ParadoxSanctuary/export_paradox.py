"""Export V10.3 art and collision for the independent Unity walk test."""
import bpy
import json
import math
import sys
from pathlib import Path
from mathutils import Vector

out=Path(sys.argv[sys.argv.index('--')+1]).resolve()
out.mkdir(parents=True,exist_ok=True)

# These are the surveyed V10.3 main walking line and side routes, in Blender meters.
MAIN=[
 ('Night street',(-3.30,-26.15,0)),('Street steps',(-3.30,-15.04,0)),('Threshold',(-3.30,-11.96,1.5)),
 ('Court turn',(-3.23,-8.24,1.5)),('Court stairs',(2.04,-8.24,1.5)),('Watercourt floor',(13.36,-8.24,-4.5)),
 ('Lower gallery',(18.88,-8.24,-4.5)),('Cistern entrance',(29.62,-8.24,-4.5)),('Cistern exit',(51.28,-8.24,-4.5)),
 ('Service turn',(51.96,-9.69,-4.5)),('Service stair foot',(53.88,-9.69,-4.5)),('First service stair',(53.88,-9.35,-4.5)),
 ('First landing',(53.88,-2.949,-.5)),('First turn',(53.88,-1.63,-.5)),('First crossover',(56.08,-1.63,-.5)),
 ('Second service stair',(56.08,-2.962,-.5)),('Second landing',(56.08,-9.36,3.5)),('Second turn',(56.08,-10.22,3.5)),
 ('Second crossover',(58.42,-10.22,3.5)),('Last service stair',(58.42,-9.36,3.5)),('Service stair head',(58.42,-2.46,7.5)),
 ('Aqueduct turn',(58.42,8.24,7.5)),('Aqueduct east',(75.75,8.24,7.5)),('Nave corner',(75.75,22.88,7.5)),
 ('Nave approach',(81.21,23.24,7.5)),('Nave stairs',(81.21,27.97,7.5)),('Nave landing',(81.21,33.15,10.5)),
 ('Upper nave turn',(81.21,34.03,10.5)),('North arcade',(68.84,34.03,10.5)),('North east',(34.30,34.03,10.5)),
 ('North west',(20.97,34.03,10.5)),('Tower approach',(11.51,34.03,10.5)),('Tower entry turn',(11.51,32.64,10.5)),
 ('Tower stairs foot',(9.56,32.64,10.5)),('First tower stair',(9.56,33.50,10.5)),('First stair head',(9.56,41.08,13.5)),
 ('Middle east',(9.56,43.18,13.5)),('Middle west',(-2.32,43.18,13.5)),('Last tower stair',(-2.32,39.47,13.5)),
 ('Tower top',(-2.32,32.98,16.5)),('Roof turn',(-2.32,32.15,16.5)),('Roof east',(9.60,32.15,16.5)),
 ('Exit approach',(9.60,44.54,16.5)),('Exit threshold',(9.60,47.89,16.5)),
]
INSPECTION=[
 (17.55,-8.24,-4.5),(17.73,-6.46,-4.5),(17.73,-4.54,-4.5),(17.55,-3.43,-4.5),
 (20.50,-3.43,-4.5),(22.35,-.42,-4.5),(26.40,-.42,-4.5),(28.20,-3.43,-4.5),
 (30.68,-3.43,-4.5),(30.68,-8.24,-4.5)
]
OVERLOOK=[(58.42,4.17,7.5),(54.60,4.60,7.5),(53.62,5.215,7.5)]

scene=bpy.context.scene
layer=scene.view_layers['Main Map']
bpy.context.window.view_layer=layer
layer.update()
visual=[o for o in layer.objects if o.type in {'MESH','FONT'} and o.visible_get(view_layer=layer)
        and not o.hide_render and o.name.startswith(('SM_PS_','FT_PS_'))]
assert len(visual)>90, len(visual)
geometry=[o for o in visual if o.type=='MESH']

# Use raw structural surfaces for collision, avoiding optical surfaces and thin details.
solid_names={
 'Street_Paving_And_Stairs','Street_Brick_And_Dressed_Arch','V3_Opera_Portal_Archivolt_And_Street_Trim',
 'Court_Terraces_And_Basin','Court_Two_Storey_Arcades',
 'Lower_Passage_And_Piers','Cistern_Gallery_And_Central_Bay','Cistern_Roof_Slabs',
 'V2_Rock_Passage_Barrel_Vault','V2_Cistern_Vaults_And_Carved_Stones',
 'Service_Switchback_Staircase','V2_Continuous_Service_Stair_Enclosure','V4_Service_Exit_Arch_And_Lanterns',
 'Aqueduct_Voussoirs_And_Piers','Aqueduct_Canal_And_Stone_Deck',
 'Nave_Entry_Ledge_And_Side_Route','Sideways_Nave_Vault_Stone_Rings','Nave_Original_Floor_And_Clerestory',
 'V2_Nave_Cut_Endwall_And_Archivolts','V2_Nave_Interior_And_Gallery','North_High_Arcade',
 'Tower_Landings_And_Stairs','Tower_Outer_Walls','V2_Tower_Interior','Tower_High_Overlook_Bridge',
 'V7_Tower_Open_Exit_Portal','V4_Nave_High_Gallery_Marker_Arch','V4_Original_Gallery_Infill_Rails',
 'V9_Platform_Floor_And_Bearings','V9_Parapet_And_Copper_Handrails','V9_B_Portal_Stonework','V9_A_Court_Flush_Sill',
 'V10_Overlook_Floor','V10_Overlook_Parapet','V10_1_V9_Half_Round_Overflow_Mouth',
 'V10_1_Inverted_Portal_Window_And_Stair','V10_3_Recessed_Overflow_Lining_And_Runnel'
}
collision=[o for o in geometry if o.name.removeprefix('SM_PS_') in solid_names
           or any(t in o.name for t in ('Tower_Masonry','Tower_Shell','Tower_Interior','Tower_Roof','Tower_Crown','Canyon_Cliffs'))]

# Keep transforms and axis samples in the same FBX as the design.
def export(name,items,markers=False):
    axis=[]
    if markers:
        for label,p in [('Origin',(0,0,0)),('X',(1,0,0)),('Y',(0,1,0)),('Z',(0,0,1))]:
            ob=bpy.data.objects.new('PS_Axis_'+label,None)
            scene.collection.objects.link(ob)
            ob.location=p
            axis.append(ob)
    bpy.ops.object.select_all(action='DESELECT')
    for o in [*items,*axis]:
        o.select_set(True)
    layer.objects.active=items[0]
    scene.unit_settings.system='METRIC'
    scene.unit_settings.scale_length=1.0
    layer.update()
    result=bpy.ops.export_scene.fbx(filepath=str(out/name),use_selection=True,axis_forward='-Z',axis_up='Y',
        apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,object_types={'MESH','EMPTY'},
        bake_anim=False,add_leaf_bones=False,mesh_smooth_type='FACE',use_triangles=True,
        use_mesh_modifiers=True,use_tspace=False,path_mode='STRIP')
    assert result=={'FINISHED'},result
    for ob in axis:bpy.data.objects.remove(ob,do_unlink=True)
    print('PARADOX FBX',name,len(items),(out/name).stat().st_size,flush=True)

# Batches are closed stone islands. Remove only the visible bevels from the collider.
for ob in collision:
    for mod in ob.modifiers:
        mod.show_viewport=False
export('ParadoxV103_Collision.fbx',collision)

# Keep a geometric chamfer on the visible asset and omit bevel subdivision in this playtest.
for ob in geometry:
    for mod in ob.modifiers:
        if mod.type=='BEVEL':
            mod.segments=min(1,mod.segments)
        mod.show_viewport=True
layer.update()
for ob in list(visual):
    if ob.type!='FONT':
        continue
    deps=bpy.context.evaluated_depsgraph_get()
    mesh=bpy.data.meshes.new_from_object(ob.evaluated_get(deps),preserve_all_data_layers=True,depsgraph=deps)
    obj=bpy.data.objects.new(ob.name+'_Mesh',mesh)
    scene.collection.objects.link(obj)
    obj.matrix_world=ob.matrix_world.copy()
    visual.remove(ob)
    visual.append(obj)
export('ParadoxV103.fbx',visual,markers=True)

def color_hex(linear):
    def srgb(x):
        x=min(1.,max(0.,x))
        return 12.92*x if x<=.0031308 else 1.055*x**(1/2.4)-.055
    return '#'+''.join(f'{round(255*srgb(v)):02X}' for v in linear[:3])

finishes=[]
some=[]
bsdfs={}
for m in sorted({m for o in visual for m in o.data.materials if m},key=lambda m:m.name):
    bs=next((n for n in m.node_tree.nodes if n.type=='BSDF_PRINCIPLED'),None) if m.use_nodes else None
    color=list(bs.inputs['Base Color'].default_value) if bs else list(m.diffuse_color)
    metal=bs.inputs['Metallic'].default_value if bs else 0
    rough=bs.inputs['Roughness'].default_value if bs else .63
    level=bs.inputs['Emission Strength'].default_value if bs else 0
    em=bs.inputs['Emission Color'].default_value if bs else color
    shader_kind='water' if any(n in m.name.lower() for n in ('water','cascade','basin','falling','linked_open_channel','ripple'))         and not any(n in m.name.lower() for n in ('stone','stain','waterline','growth','coat','foam')) else 'stone'
    opacity=.80 if shader_kind=='water' else 1.
    if 'cascade' in m.name.lower():
        opacity=.88
        color=[.24,.50,.54,1]
    texture=bs is not None and bs.inputs['Base Color'].is_linked and 'cascade' not in m.name.lower()
    if texture:
        some.append(m)
        bsdfs[m.name]=bs
    finishes.append({'name':m.name,'color':color_hex(color),'texture':m.name if texture else '',
        'metallic':round(metal,3),'smoothness':round(1-rough,3),'emissionColor':color_hex(em),
        'emission':round(level,3),'opacity':opacity,'kind':shader_kind})

fixtures=[]
for ob in layer.objects:
    if ob.type!='LIGHT' or not ob.visible_get(view_layer=layer) or ob.hide_render or ob.data.energy<=5:
        continue
    light=ob.data
    pos=ob.matrix_world.translation
    forward=ob.matrix_world.to_quaternion()@Vector((0,0,-1))
    fixtures.append({'name':ob.name,'kind':light.type.lower(),'power':light.energy,
        'position':list(pos),'color':list(light.color),'forward':list(forward),
        'size':max(getattr(light,'size',0),getattr(light,'shadow_soft_size',0),.25),'spotSize':getattr(light,'spot_size',1.2)})
metadata={'source':'Paradox_Sanctuary_V10_3.blend','finishes':finishes,'lights':fixtures,
          'route':[{'name':name,'point':list(pos)} for name,pos in MAIN],
          'inspection':[{'point':list(p)} for p in INSPECTION],
          'overlook':[{'point':list(p)} for p in OVERLOOK],
          'modelObjects':len(visual),'collisionObjects':len(collision),'protectedElevationRange':21}
(out/'SceneData.json').write_text(json.dumps(metadata,indent=2,ensure_ascii=False))
print('PARADOX INVENTORY',len(visual),len(collision),len(finishes),len(fixtures),flush=True)

# Flatten each linked Base Color into a reusable texture swatch in one emission render.
# Hand-authored Blender colors and albedo drive URP Lit on the corresponding FBX slots.
oldscene=scene
atlas=bpy.data.scenes.new('Paradox material atlas')
side=math.ceil(math.sqrt(len(some)))
size=160
unit=2.0
lookup=[]
for idx,source in enumerate(some):
    x=idx%side
    y=side-1-idx//side
    m=source.copy()
    n=m.node_tree.nodes
    l=m.node_tree.links
    origin=next(node for node in n if node.type=='OUTPUT_MATERIAL')
    bs=next(node for node in n if node.type=='BSDF_PRINCIPLED')
    emission=n.new('ShaderNodeEmission')
    l.new(bs.inputs['Base Color'].links[0].from_socket,emission.inputs['Color'])
    l.new(emission.outputs[0],origin.inputs['Surface'])
    mesh=bpy.data.meshes.new(source.name+'_BakePlane')
    mesh.from_pydata([(0,0,0),(unit,0,0),(unit,unit,0),(0,unit,0)],[],[(0,1,2,3)])
    uvs=mesh.uv_layers.new()
    for i,uv in enumerate(((0,0),(1,0),(1,1),(0,1))):uvs.data[i].uv=uv
    obj=bpy.data.objects.new(mesh.name,mesh)
    atlas.collection.objects.link(obj)
    mesh.materials.append(m)
    obj.location=(x*unit,y*unit,0)
    lookup.append({'name':source.name,'column':x,'row':idx//side})
cam=bpy.data.cameras.new('AtlasCamera')
ob=bpy.data.objects.new(cam.name,cam)
atlas.collection.objects.link(ob)
atlas.camera=ob
cam.type='ORTHO'
cam.ortho_scale=side*unit
ob.location=(side*unit*.5,side*unit*.5,10)
ob.rotation_euler=(0,0,0)
atlas.render.engine='CYCLES'
atlas.cycles.samples=1
atlas.cycles.use_denoising=False
atlas.render.resolution_x=atlas.render.resolution_y=size*side
atlas.render.resolution_percentage=100
atlas.render.image_settings.file_format='PNG'
atlas.render.image_settings.color_mode='RGB'
atlas.view_settings.view_transform='Standard'
atlas.view_settings.look='None'
atlas.render.filepath=str(out/'Paradox_Albedo_Atlas.png')
(out/'Atlas.json').write_text(json.dumps({'tile':size,'lookup':lookup},indent=2))
bpy.ops.render.render(scene=atlas.name,write_still=True)
print('PARADOX TEXTURES',len(lookup),flush=True)
