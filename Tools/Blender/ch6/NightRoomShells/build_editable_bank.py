"""Assemble independent Blender scenes from the project's compiled FBX and packed EXR atlases."""
from pathlib import Path
import argparse,json,sys,bpy
from mathutils import Vector
parser=argparse.ArgumentParser()
parser.add_argument('--compiled',type=Path,required=True);parser.add_argument('--out',type=Path,required=True)
p=parser.parse_args(sys.argv[sys.argv.index('--')+1:])
bpy.ops.wm.read_factory_settings(use_empty=True)
records={}
for name in ('Room_GUESTC','Room_NOMON','Room_CLOSET','Room_HALL','Room_UP','Room_BVEST'):
    folder=p.compiled/name
    data=json.loads((folder/'manifest.json').read_text())
    sc=bpy.data.scenes.new(name);bpy.context.window.scene=sc;sc.unit_settings.system='METRIC'
    assert bpy.ops.import_scene.fbx(filepath=str(folder/'Room.fbx'))=={'FINISHED'}
    shell=next(o for o in sc.objects if o.name.startswith('Shell') and o.type=='MESH')
    shell.name=name+'_EditableShell'
    for o in list(sc.objects):
        if o!=shell and o.name.startswith('Axis_'):
            o.hide_render=True;o.hide_set(True)
    mesh=shell.data
    assert len(mesh.vertices)>0 and len(mesh.uv_layers)>0
    color=next(iter(mesh.color_attributes)).name
    uv=mesh.uv_layers.get('Light') or mesh.uv_layers[-1]
    m=bpy.data.materials.new('View_'+name);m.diffuse_color=(.65,.46,.28,1)
    n=m.node_tree;n.nodes.clear()
    out=n.nodes.new('ShaderNodeOutputMaterial')
    emiss=n.nodes.new('ShaderNodeEmission')
    uvn=n.nodes.new('ShaderNodeUVMap');uvn.uv_map=uv.name
    img=n.nodes.new('ShaderNodeTexImage');img.image=bpy.data.images.load(str(folder/'Light.exr'),check_existing=False)
    img.image.name=name+'_PackedBakedLight';img.image.colorspace_settings.name='Linear Rec.709';img.image.pack()
    col=n.nodes.new('ShaderNodeVertexColor');col.layer_name=color
    soft=n.nodes.new('ShaderNodeMixRGB');soft.blend_type='ADD';soft.inputs[0].default_value=1.0
    soft.inputs[2].default_value=(.13,.13,.17,1)
    mul=n.nodes.new('ShaderNodeMixRGB');mul.blend_type='MULTIPLY';mul.inputs[0].default_value=1.0
    n.links.new(uvn.outputs[0],img.inputs[0]);n.links.new(img.outputs[0],soft.inputs[1]);n.links.new(soft.outputs[0],mul.inputs[2])
    n.links.new(col.outputs['Color'],mul.inputs[1]);n.links.new(mul.outputs[0],emiss.inputs[0]);n.links.new(emiss.outputs[0],out.inputs[0])
    mesh.materials.clear();mesh.materials.append(m)
    bpy.context.scene.world=bpy.data.worlds.new(name+'_World')
    records[name]={'vertices':len(mesh.vertices),'lightmap':list(img.image.size),'packed':bool(img.image.packed_file)}
bpy.context.window.scene=bpy.data.scenes['Room_GUESTC']
for scr in bpy.data.screens:
    for a in scr.areas:
        if a.type=='VIEW_3D':
            v=a.spaces.active
            v.region_3d.view_distance=9.0;v.region_3d.view_location=Vector((0,0,1.18))
            v.region_3d.view_perspective='PERSP';v.shading.type='MATERIAL'
bpy.context.preferences.filepaths.save_version=0
bpy.ops.wm.save_as_mainfile(filepath=str(p.out/'SnowInn_BakedRooms_Editable.blend'))
(p.out/'EditableBankQA.json').write_text(json.dumps(records,indent=2)+'\n')
print(json.dumps(records))
