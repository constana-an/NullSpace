"""Diffuse sky irradiance only. Dynamic props, water, sunlight and lamps are excluded."""
from pathlib import Path
import sys,bpy,json,numpy as np,hashlib
root,d=map(Path,sys.argv[-2:])
src=d/'Garden_V5_M6.blend'
bpy.ops.wm.open_mainfile(filepath=str(src))
inv=json.loads((d/'Inventory.json').read_text())
s=bpy.context.scene
for c in s.view_layers[0].layer_collection.children:c.exclude=False
for c in bpy.data.collections:c.hide_render=False
s.render.engine='CYCLES';s.cycles.samples=12;s.cycles.use_denoising=False
s.cycles.max_bounces=1
s.render.image_settings.file_format='OPEN_EXR'
s.render.image_settings.color_depth='16';s.render.image_settings.color_mode='RGB'
s.render.image_settings.exr_codec='ZIP'
s.world=bpy.data.worlds.new('M6 skylight')
s.world.use_nodes=True
sky=s.world.node_tree.nodes.get('Background')
mat=bpy.data.materials.new('Irradiance only');mat.use_nodes=True
tree=mat.node_tree;node=tree.nodes.new('ShaderNodeTexImage')
tree.nodes.active=node
bpy.context.view_layer.update()
bpy.ops.object.select_all(action='DESELECT')
targets={}
for o in s.objects:o.hide_render=True
for e in inv['meshes']:
    if not e['atlas']:continue
    o=bpy.data.objects[e['name']]
    o.data.materials.clear();o.data.materials.append(mat)
    o.data.uv_layers.active_index=1;o.data.uv_layers[1].active_render=True
    targets[o]=e['atlas']
stats={}
def zone(p):return p if p in ('Outer','Night','Valley','Peak') else 'Main'
for page,a in inv['atlas'].items():
    for o,name in targets.items():
        o.hide_render=zone(name)!=zone(page)
        o.select_set(name==page)
        if name==page:bpy.context.view_layer.objects.active=o
    rgb={'Night':(.041,.084,.181),'Valley':(.63,.69,.61)}.get(page,(.46,.525,.565))
    sky.inputs[0].default_value=(*rgb,1)
    n=a['edge']
    img=bpy.data.images.new(page,width=n,height=n,alpha=False,float_buffer=True)
    img.colorspace_settings.name='Non-Color';node.image=img
    assert 'FINISHED' in bpy.ops.object.bake(type='DIFFUSE',pass_filter={'DIRECT'},margin=2,margin_type='EXTEND',use_clear=True,uv_layer='Lightmap')
    array=np.empty(n*n*4,dtype=np.float32);img.pixels.foreach_get(array)
    light=array.reshape((-1,4))[:,:3]
    assert np.isfinite(light).all() and light.max()>.005 and light.std()>.0001
    # A constant fill models the bounce under deep roofs. The sun stays fully dynamic.
    light[:]=np.minimum(light,rgb)*.67+np.array(rgb)*.33
    img.pixels.foreach_set(array);img.update()
    file=d/'art'/('Irradiance_'+page+'.exr')
    img.save_render(str(file),scene=s)
    stats[page]=dict(**a,min=float(light.min()),max=float(light.max()),sha256=hashlib.sha256(file.read_bytes()).hexdigest())
    print(page,stats[page],flush=True)
    node.image=None;bpy.data.images.remove(img)
def sha(path):return hashlib.sha256(path.read_bytes()).hexdigest()
(d/'review/light.json').write_text(json.dumps(dict(source=sha(src),script=sha(Path(__file__)),pages=stats),indent=2))
files=sorted(f for f in (d/'art').iterdir() if f.suffix in ('.json','.exr','.fbx') and f.name!='Hashes.json')
(d/'art/Hashes.json').write_text(json.dumps(dict(files=[dict(name=f.name,hash=sha(f)) for f in files]),indent=2))
