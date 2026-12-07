"""Refine the reusable central curtain while retaining its paired motion nodes."""

import argparse
import math
from pathlib import Path
import sys

import bmesh
import bpy
from mathutils import Vector

VELVET = "M_C7R_RightCurtainVelvet"
BRAID = "M_C7R_RightCurtainBraid"
TOP = 6.98


def finishes(library):
    names = (VELVET, BRAID)
    missing = [name for name in names if name not in bpy.data.materials]
    if missing:
        with bpy.data.libraries.load(str(library), link=False) as (source, target):
            assert set(missing) <= set(source.materials)
            target.materials = missing
    return tuple(bpy.data.materials[name] for name in names)


def cloth_point(u, v, sign, opened):
    side_phase = .34 if sign > 0 else -.29
    if opened:
        waist = math.exp(-((v-.378)/.125)**2)
        shoulder = math.sin(math.pi*v)**2
        # Compress the lower bundle where it passes inside the curved balcony front.
        return_clearance = .182*math.exp(-((v-.292)/.111)**4)
        width = .585-.17*waist+.033*math.cos(math.pi*v)-return_clearance
        inner = 6.663+.15*waist+.031*shoulder
        phase = (math.tau*(5.65*u+.105*math.sin(6*u+side_phase)
                           +.055*math.sin(14*u-.82*v))
                 +.37*math.sin(4.6*v+5*u)+.17*side_phase)
        x = inner+width*u+.006*math.sin(phase*.73)*shoulder
        amplitude = (.106-.046*waist+.016*math.cos(math.pi*v))*(.88+.20*math.cos(7*u+.34))
        y = .973+amplitude*(math.cos(phase)+.19*math.cos(2*phase-.52))
        z = .013+TOP*v+(1-v)**14*(.029+.025*math.cos(phase-.5)+.009*u)
    else:
        seam = math.exp(-(u/.028)**2)
        phase = (math.tau*(12.9*u+.16*math.sin(8*u+side_phase)
                          +.087*math.sin(19*u-.58*v))
                 +.28*math.sin(4.9*v+6.7*u))
        weight = 1+.22*math.sin(11*u+side_phase)+.09*math.cos(u*19)
        width = 6.65-.032*math.sin(math.pi*v)**2
        x = .004+width*u
        amplitude = (.077+.058*math.sin(math.pi*v*.80)**1.3)*weight*(1-.8*seam)
        y = amplitude*(math.cos(phase)+.22*math.cos(2*phase+.33))-.020*seam
        z = .008+TOP*v+(1-v)**14*(.016+.016*math.cos(phase-.21))
    return Vector((sign*x,y,z))


def shell(obj, mat, sign, opened):
    columns, rows = (84,35) if opened else (126,30)
    width = [.0,.0035,.0065,*[i/columns for i in range(1,columns)],.994,.997,1.]
    height = [.0,.0027,.0057,.0105,.0165,.023,*[i/rows for i in range(1,rows+1)]]
    w,h = len(width),len(height)
    bm = bmesh.new()
    layer = bm.loops.layers.uv.verify()
    lightmap = bm.loops.layers.uv.new("UV2_Lightmap")
    strips = []
    coordinates = {}
    for back in (False,True):
        grid = []
        for v in height:
            row = []
            for u in width:
                p = cloth_point(u,v,sign,opened)
                # The turned hem adds two soft creases where the lower layers are sewn together.
                roll = .012*math.exp(-((v-.006)/.0036)**2)+.006*math.exp(-((v-.018)/.0031)**2)
                binding = .006*math.exp(-(min(u,1-u)/.009)**2)
                p.y += .027+roll+binding if back else -roll-binding
                vert = bm.verts.new(p)
                coordinates[vert] = (u,v,back)
                row.append(vert)
            grid.append(row)
        strips.append(grid)
        for i in range(h-1):
            for j in range(w-1):
                bm.faces.new((grid[i][j],grid[i][j+1],grid[i+1][j+1],grid[i+1][j]))
    a,b = strips
    for i in (0,h-1):
        for j in range(w-1):
            bm.faces.new((a[i][j],a[i][j+1],b[i][j+1],b[i][j]))
    for j in (0,w-1):
        for i in range(h-1):
            bm.faces.new((a[i][j],b[i][j],b[i+1][j],a[i+1][j]))
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    spacing = 4.7 if opened else 13.2
    for face in bm.faces:
        face.smooth = True
        constant_u = len({coordinates[vert][0] for vert in face.verts})==1
        constant_v = len({coordinates[vert][1] for vert in face.verts})==1
        for loop in face.loops:
            u,v,back = coordinates[loop.vert]
            loop[layer].uv = (loop.vert.co.y*2.5 if constant_u else u*spacing,
                              loop.vert.co.y*2.5 if constant_v else v*14.4)
            if constant_u:
                loop[lightmap].uv = (.04+.22*u+.18*v,.018+.026*back)
            elif constant_v:
                loop[lightmap].uv = (.55+.22*v+.18*u,.018+.026*back)
            else:
                loop[lightmap].uv = (.028+.501*back+.443*u,.075+.889*v)
    mesh = bpy.data.meshes.new(obj.name+"_Cloth")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    old = obj.data
    obj.data = mesh
    if old.users==0:
        bpy.data.meshes.remove(old)


def mesh_part(collection, parent, name, bm, mat):
    bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
    mesh = bpy.data.meshes.new(name+"_Mesh")
    bm.to_mesh(mesh)
    bm.free()
    mesh.materials.append(mat)
    obj = bpy.data.objects.new(name,mesh)
    collection.objects.link(obj)
    obj.parent = parent
    return obj


def decorate(collection, parent, side, sign, braid, cord):
    bm = bmesh.new()
    samples = [cloth_point(i/48,.378,sign,True) for i in range(49)]
    left,right = min(p.x for p in samples),max(p.x for p in samples)
    front,back = min(p.y for p in samples),max(p.y for p in samples)+.027
    radius_x = (right-left)/2+.024
    radius_y = (back-front)/2+.012
    centre = Vector(((left+right)/2,(front+back)/2,TOP*.378))
    for offset in (-.024,.020):
        path = [centre+Vector((sign*radius_x*math.sin(a),-radius_y*math.cos(a),
                               offset+.020*math.sin(a-.41)+.008*math.cos(2*a)))
                for a in (math.tau*i/96 for i in range(96))]
        cord(bm,path,.014,sides=10,closed=True)
    knot = centre+Vector((sign*.117,-.125,-.035))
    for direction,drop in ((-1,.20),(1,.145)):
        path=[knot+Vector((sign*direction*(.071*t+.022*math.sin(t*math.pi)),
                           -.036*math.sin(t*math.pi*.76),-drop*t))
              for t in (i/26 for i in range(27))]
        cord(bm,path,.011,sides=8,guide=(1,0,0))
    trim = mesh_part(collection,parent,"Curtain_Binding_"+side,bm,braid)
    for frame, hidden in ((1,True),(50,False)):
        trim.hide_render = hidden
        trim.keyframe_insert(data_path="hide_render",frame=frame)


def track_returns(collection, root, iron, cord):
    bm = bmesh.new()
    for sign in (-1,1):
        # Behind the visible pelmet, the carrier route swings into the side pocket.
        route = [Vector((sign*(6.58+.70*t),1.02*(t*t*(3-2*t)),7.07))
                 for t in (i/32 for i in range(33))]
        cord(bm,route,.033,sides=8,aspect=.75)
        terminal = [Vector((sign*7.28,1.02,7.07)),Vector((sign*7.28,1.02,7.20))]
        cord(bm,terminal,.028,sides=8,guide=(1,0,0))
    return mesh_part(collection,root,"CurtainTrackReturns",bm,iron)


def refine(collection, library):
    sys.path.insert(0,str(library.parent))
    sys.path.insert(0,str(library.parent.parent/"OperaPuzzleKit"))
    from c7_asset_pipeline import lightmap
    from right_curtain import cord

    scene = bpy.context.scene
    scene.frame_set(1)
    velvet,braid = finishes(library)
    for obj in tuple(collection.objects):
        if obj.name.startswith(("GatheringCord","Tassel","Curtain_Binding_","CurtainTrackReturns")):
            bpy.data.objects.remove(obj,do_unlink=True)
    track = collection.objects["CurtainTrack"]
    for side,sign in (("Left",-1),("Right",1)):
        for state in ("Closed","Open"):
            panel = collection.objects["Curtain_"+state+"_"+side]
            shell(panel,velvet,sign,state=="Open")
        decorate(collection,collection.objects["Open_"+side+"_State"],side,sign,braid,cord)
    track_returns(collection,track.parent,track.data.materials[0],cord)
    for obj in collection.objects:
        if obj.type=="MESH" and len(obj.data.uv_layers)==1:
            lightmap(obj.data)
    scene.frame_set(1)
    bpy.context.view_layer.update()


def export(output, library):
    # Match props2's normal FBX contract: a single root at the origin with frame-1 transforms.
    collection = bpy.data.collections["MainCurtain_VIS"]
    refine(collection,library)
    output.mkdir(parents=True,exist_ok=True)
    bpy.context.preferences.filepaths.save_version = 0
    bpy.ops.wm.save_as_mainfile(filepath=str(output/"C7_Props2.blend"),compress=True)
    from c7_asset_pipeline import export_pack

    root = bpy.data.objects["ROOT_MainCurtain"]
    report = export_pack(output,{"SM_C7_MainCurtain":(root,list(collection.objects))})
    assert report["SM_C7_MainCurtain"]["通过"],report
    print("CENTRAL_CURTAIN_OUTPUT",output/"export/SM_C7_MainCurtain.fbx",flush=True)


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--output",type=Path,required=True)
    parser.add_argument("--opera",type=Path,required=True)
    args = parser.parse_args(sys.argv[sys.argv.index("--")+1:])
    export(args.output,args.opera)
