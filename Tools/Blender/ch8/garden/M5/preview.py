"""Independent Cycles previews of the saved study, model garden and upper precinct."""
import bpy,sys
from mathutils import Vector
from pathlib import Path
d=Path(sys.argv[sys.argv.index('--')+2])
bpy.ops.wm.open_mainfile(filepath=str(d/'Garden_V5_M5.blend'))
for scene,shot,key in [('01 Study','study','study_render'),('01 Study','mini','tray_render'),('01 Study','detail','detail_render'),('02 Summit','approach','pagoda_render'),('02 Summit',None,'island_render')]:
    if '-island' in sys.argv and shot:continue
    sc=bpy.data.scenes[scene];bpy.context.window.scene=sc
    if shot=='detail':
        bpy.ops.object.camera_add(location=(21.958,20.199,9.273))
        c=bpy.context.object;sc.camera=c
        c.rotation_euler=(Vector((21.349,21.018,8.949))-c.location).to_track_quat('-Z','Y').to_euler()
        c.data.lens=31
    elif shot:sc.camera=bpy.data.objects[shot]
    else:
        bpy.ops.object.camera_add(location=(61,12,47))
        c=bpy.context.object;sc.camera=c
        c.rotation_euler=(Vector((23.4,49,11))-c.location).to_track_quat('-Z','Y').to_euler()
        c.data.type='ORTHO';c.data.ortho_scale=101
        import bmesh
        # Bring back the summit island alone, leaving the cloud plane and distant peaks out.
        src=bpy.data.objects['SM_C8_M5_I04_CloudSea_inkstone']
        me=src.data.copy();bm=bmesh.new();bm.from_mesh(me)
        seen=set();drop=[]
        for v in bm.verts:
            if v in seen:continue
            stack=[v];seen.add(v);part=[]
            while stack:
                a=stack.pop();part.append(a)
                for edge in a.link_edges:
                    w=edge.other_vert(a)
                    if w not in seen:stack.append(w);seen.add(w)
            center=sum((a.co for a in part),Vector())/len(part)
            if abs(center.x-23.4)>9 or abs(center.y-69.5)>9:drop.extend(part)
        bmesh.ops.delete(bm,geom=drop,context='VERTS');bm.to_mesh(me);bm.free()
        sc.collection.objects.link(bpy.data.objects.new("Summit rock",me))
        for g in sc.view_layers[0].layer_collection.children:
            if g.name not in ('Study','Garden','Summit','Peak','Window','Turns','Banks','Shore','Bamboo','Slider','Joined','Ring'):g.exclude=True
    sc.render.filepath=str(d/'review'/(key+'.png'))
    sc.cycles.samples=6;sc.cycles.device='CPU';sc.cycles.use_denoising=True
    sc.render.resolution_x=1600;sc.render.resolution_y=900
    bpy.ops.render.render(write_still=True,scene=scene)
