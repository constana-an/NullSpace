"""Blender 5.2, -b --factory-startup -P court_steps.py -- OUTPUT.fbx [check].
Survey space of Paradox_Sanctuary_V10_3. In Unity (x,y,z) = (-x,z,-y).
UV0 tiles are measured in metres. Each four-unit U band selects a stone finish.
"""
import json
from collections import Counter
import math
import random
import sys
from pathlib import Path

import bpy
import bmesh

bpy.ops.wm.read_factory_settings(use_empty=True)
rng = random.Random(701)
mesh = bmesh.new()
uv = mesh.loops.layers.uv.new('UVMap')
TREAD, END, FACE, BED, BRONZE, PAVING, UPPER, GALLERY, ASHLAR, KEY, BASALT = range(11)
points, polygons, coords = [], [], []


def finish(vertices, radius, role):
    global uv
    faces = {f for v in vertices for f in v.link_faces}
    bmesh.ops.recalc_face_normals(mesh, faces=list(faces))
    # Bevel on the isolated block. A full flat tread remains at the collision height.
    edges = {e for v in vertices for e in v.link_edges}
    bmesh.ops.bevel(mesh, geom=list(edges), offset=radius,
                             segments=2 if role in (TREAD, END, PAVING) and radius>.006 else 1, profile=.5, affect='EDGES')
    faces = list(mesh.faces)
    mesh.normal_update()
    origin = min((v.co for f in faces for v in f.verts), key=lambda q:q.z).copy()
    origin.x = min(v.co.x for f in faces for v in f.verts)
    origin.y = min(v.co.y for f in faces for v in f.verts)
    a, b = rng.uniform(.12, .7), rng.uniform(.1, .9)
    for f in faces:
        axis = max(range(3), key=lambda i:abs(f.normal[i]))
        i, j = [(1,2), (2,0), (0,1)][axis]
        for loop in f.loops:
            p = loop.vert.co - origin
            u = p[i] if f.normal[axis] >= 0 else 3.7 - p[i]
            loop[uv].uv = (4*role + a + u/1.65, b + p[j]/1.65)


    # Accumulate finished parts outside BMesh. Bevel work stays local to one block.
    mesh.verts.index_update()
    base = len(points)
    points.extend(tuple(v.co) for v in mesh.verts)
    for f in faces:
        polygons.append([base+loop.vert.index for loop in f.loops])
        coords.extend(tuple(loop[uv].uv) for loop in f.loops)
    mesh.clear()
    uv = mesh.loops.layers.uv.new('UVMap')


def block(x0,x1,z0,z1,h0,h1,r,role):
    assert min(x1-x0,z1-z0,h1-h0) > 2*r
    verts = bmesh.ops.create_cube(mesh, size=1)['verts']
    for v in verts:
        v.co = (x1 if v.co.x>0 else x0, -z0 if v.co.y>0 else -z1, h1 if v.co.z>0 else h0)
    finish(verts,r,role)


def survey():
    """Read individual stones from the original blend, never the collision model."""
    names = ['SM_PS_Court_Terraces_And_Basin', 'SM_PS_Lower_Passage_And_Piers']
    source = Path(__file__).parent/'V10_3'/'Paradox_Sanctuary_V10_3.blend'
    with bpy.data.libraries.load(str(source), link=False) as (_, assets):
        assets.objects = names.copy()
    stones = []
    for obj in assets.objects:
        bpy.context.collection.objects.link(obj)
        bpy.context.view_layer.update()
        bm = bmesh.new()
        bm.from_mesh(obj.data)
        bm.transform(obj.matrix_world)
        todo = set(bm.verts)
        while todo:
            island = [todo.pop()]
            for v in island:
                for edge in v.link_edges:
                    other = edge.other_vert(v)
                    if other in todo:
                        todo.remove(other)
                        island.append(other)
            if len(island) != 8:
                continue
            (x,X),(nz,ns),(h,H) = [(round(min(v.co[i] for v in island),5),
                                    round(max(v.co[i] for v in island),5)) for i in range(3)]
            z,Z = -ns,-nz
            if obj.name == names[1]:
                if H == -4.5 and h == -4.647:
                    stones.append(('gallery',x,X,z,Z,h,H))
            elif h == 1.353 and H == 1.5 and x > -5.85 and X < 2.03 and z > 6 and Z<12:
                stones.append(('upper',x,X,z,Z,h,H))
            elif h == -4.647 and H == -4.5 and x > 11.98 and X<19 and z>5.88 and Z<11.12:
                stones.append(('lower',x,X,z,Z,h,H))
            elif z == 6.55 and Z == 10.15 and 2 < x < 13.36:
                stones.append(('stair',x,X,z,Z,h,H))
        bm.free()
        bpy.data.objects.remove(obj,do_unlink=True)
    counts = Counter(k[0] for k in stones)
    print("Source stones", counts)
    assert counts == dict(upper=30,lower=30,stair=34,gallery=24), counts
    return sorted(stones)


def write_beds(stones):
    # Unity receives surveyed extents, in its own coordinates, for both replacement meshes.
    def box(x,X,z,Z,h,H):
        return dict(lo=[-X,h,z], hi=[-x,H,Z])
    beds = {kind:[box(*s[1:]) for s in stones if s[0]==kind]
            for kind in ('stair','upper','lower','gallery')}
    out.with_name('Court.courtbed').write_text(json.dumps(beds, separators=(',',':')).replace('},{','},\n{')+'\n')


def landing(stones):
    # Keep all perimeter joints. The last rise belongs to the upper platform.
    for kind,x,X,z,Z,h,H in stones:
        if kind=='stair':
            continue
        if kind=='upper' and X>2.02 and z<10.15:
            if z<6.55:
                block(1.714, X, z,6.544,h,H,.009,END)
            if Z>10.15:
                block(1.714, X,10.156,Z,h,H,.009,END)
            X = 1.706
        role = {'upper':UPPER,'lower':PAVING,'gallery':GALLERY}[kind]
        # Break the very long flags at the gallery mouth into two shorter paving stones.
        if X-x>2:
            block(x,x+1.20,z,Z,h,H,.011,role)
            x += 1.211
        block(x,X,z,Z,h,H,.012,role)


def stairs():
    for row in range(35):
        tread = 11.32/35
        front = 13.36 - tread*(row+1) - .006
        h = -4.5 + (row+1)*6/35
        back = front-tread+.002
        # End blocks run back into the step. The joint pattern alternates on the walking line.
        cuts = [6.55,6.84] + ([7.57,8.48,9.16] if row%2==0 else [7.96,8.82]) + [9.86,10.15]
        for i,(a,b) in enumerate(zip(cuts,cuts[1:])):
            end = i in (0,len(cuts)-2)
            a += .003 if i else 0
            b -= .003 if i<len(cuts)-2 else 0
            block(back,front,a,b,h-.105,h,.012 if end else .009,END if end else TREAD)
            # A shadow groove separates the projecting limestone lip from the lower course.
            block(back+.004,front-.021,a+.001,b-.001,h-6/35+.001,h-.109,.004,END if end else FACE)
        block(back+.001,front-.034,6.565,10.135,h-.110,h-.104,.001,BED)
        # Paired cast bronze fillets, inset in the dark edge blocks. Flush with play tolerance.
        for z in (6.765,9.935):
            block(back+.005,front-.014,z-.011,z+.011,h-.001,h+.0026,.001,BRONZE)
            block(front-.001,front+.0026,z-.011,z+.011,h-.092,h-.013,.001,BRONZE)
            # Bronze curves around the stone nose.
            verts=[]
            for k in range(7):
                angle=k*math.pi/12
                for dz in (-.011,.011):
                    for rad in (.011,.0146):
                        verts.append(mesh.verts.new((front-.012+rad*math.sin(angle),-z+dz,h-.012+rad*math.cos(angle))))
            for k in range(6):
                for l,m in ((0,1),(1,3),(3,2),(2,0)):
                    mesh.faces.new([verts[t] for t in (4*k+l,4*k+m,4*k+4+m,4*k+4+l)])
            for o in (0,24):
                mesh.faces.new([verts[o+t] for t in (0,1,3,2)])
            finish(verts,.00032,BRONZE)
            # Recessed reveal immediately below the nosing.
            block(front-.022,front-.018,z-.010,z+.010,h-.165,h-.115,.0007,BRONZE)


def wedge(upper, depth, a,b, rx,ry, outer, d0,d1, r,role):
    """Dressed ring in the front plane of an arch. Local X is the downhill axis."""
    vs = []
    for d in (depth+d0,depth+d1):
        for ang,dr in ((a,0),(b,0),(b,outer),(a,outer)):
            u = (rx+dr)*math.cos(ang)
            y = (ry+dr)*math.sin(ang)
            pos = (-3.3+u,-d,4.145+y) if upper else (d,-8.33-u,-2.35+y)
            vs.append(mesh.verts.new(pos))
    for indices in [(0,1,2,3),(4,7,6,5),(0,4,5,1),(1,5,6,2),(2,6,7,3),(3,7,4,0)]:
        mesh.faces.new([vs[j] for j in indices])
    finish(vs,r,role)


def ring(upper,depth,rx,ry,n):
    # The stone keys are deeper at the crown. The bronze bead is broken at the joints.
    for i in range(n):
        a,b = math.pi*i/n+.0016, math.pi*(i+1)/n-.0016
        key = i==n//2
        width = .385 if upper else .261
        projection = (.16 if upper else .105) + (.072 if key else 0)
        wedge(upper,depth,a,b,rx,ry,width+(.092 if key else 0),-projection,.035,.009,
              KEY if key else ASHLAR)
        wedge(upper,depth,a+.0025,b-.0025,rx-.041,ry-.041,.048,-projection-.017,.024,.005,BASALT)
        wedge(upper,depth,a+.005,b-.005,rx+.018,ry+.018,.019,-projection-.007,-projection+.007,.002,BRONZE)
        if not key:
            wedge(upper,depth,a+.003,b-.003,rx+width-.049,ry+width-.049,.061,-projection-.023,.004,.006,KEY)
        else:
            # Relief on the centre voussoir echoes the twin strips on the treads.
            for sign in (-1,1):
                mid=math.pi/2+sign*.024
                wedge(upper,depth,mid-.006,mid+.006,rx+.086,ry+.086,width-.054,
                      -projection-.012,-projection+.01,.002,BRONZE)


def upper_gate():
    ring(True,11.56,2.218,2.218,25)
    for x in (-5.785,-.815):
        for w,z,y,Y,role in [(.55,11.35,1.488,1.61,BASALT),(.527,11.363,1.607,1.728,KEY),
                            (.433,11.395,1.725,1.82,ASHLAR),(.42,11.42,3.83,3.965,BASALT),
                            (.51,11.372,3.955,4.043,KEY),(.513,11.36,4.038,4.066,BRONZE),
                            (.53,11.345,4.064,4.148,KEY)]:
            block(x-w,x+w,z,11.64,y,Y,.004 if role==BRONZE else .011,role)
        for i in range(4):
            y=1.812+i*.507
            block(x-.34,x+.34,11.43,11.607,y,y+.499,.011,ASHLAR)
            for dx in (-.253,.253):
                block(x+dx-.041,x+dx+.041,11.405,11.45,y,y+.498,.007,KEY)
        for dx in (-.197,.197):
            block(x+dx-.009,x+dx+.009,11.421,11.435,1.79,3.84,.002,BRONZE)
    # Bronze sill and stone shoulders at the turn to the stairs.
    for i in range(4):
        x=-5.27+i*.985
        block(x,x+.978,11.566,11.753,1.495,1.504,.003,BASALT)
        for z in (11.591,11.728):
            block(x+.007,x+.970,z-.009,z+.009,1.501,1.508,.0015,BRONZE)
    for w,y,Y,role in [(.307,1.49,1.571,BASALT),(.286,1.568,1.612,KEY),
                       (.279,1.611,1.634,BRONZE),(.272,1.63,1.74,ASHLAR)]:
        block(.952-w,.952+w,6.63-w,6.63+w,y,Y,.006,role)
    for y in (1.75,2.29):
        block(.761,1.139,6.44,6.82,y,y+.037,.005,BRONZE)
    # Return the fascia over the two exposed ends of the landing bed.
    for a,b in ((6.034,6.541),(10.158,11.065),(11.074,11.987)):
        block(1.99,2.123,a,b,.866,1.312,.012,ASHLAR)
        block(1.985,2.157,a,b,1.305,1.386,.009,BASALT)
        block(1.98,2.177,a,b,1.38,1.483,.01,KEY)
    for z in (6.765,9.935):
        for i in range(2):
            block(1.16-i*.47,1.62-i*.47,z-.011,z+.011,1.497,1.503,.001,BRONZE)


def gallery():
    # Four piers and three bays. Preserve clear headroom and the inspection sign on the left.
    for j,offset in enumerate((0,3.12,6.26,9.42)):
        x=18.93+offset
        ring(False,x,1.549,1.082,19)
        for z in (6.651,10.009):
            for w,dx,y,Y,role in [(.27,-.107,-4.516,-4.387,BASALT),(.252,-.09,-4.393,-4.276,KEY),
                                 (.236,-.05,-4.28,-4.21,ASHLAR),(.262,-.071,-2.58,-2.491,BASALT),
                                 (.267,-.082,-2.493,-2.455,BRONZE),(.305,-.10,-2.459,-2.363,KEY)]:
                block(x+dx,x+.573+(w-.25)*.1,z-w,z+w,y,Y,.004 if role==BRONZE else .006,role)
            for i in range(4):
                h=-4.22+i*.414
                block(x-.047,x+.164,z-.173,z+.173,h,h+.406,.010,ASHLAR)
                block(x-.065,x-.041,z-.064,z+.064,h+.002,h+.399,.004,BASALT)
            block(x-.072,x-.059,z-.011,z+.011,-4.225,-2.562,.002,BRONZE)
        for i in range(4):
            z=6.891+i*.72
            block(x+.022,x+.236,z,z+.714,-4.515,-4.497,.004,BASALT)
            for dx in (.051,.205):
                block(x+dx-.009,x+dx+.009,z+.006,z+.71,-4.501,-4.493,.001,BRONZE)
        if j<3:
            # Raised water table on the lamp side. The opposite wall stays open at the grilles.
            for i in range(3):
                a=x+.55+i*.855
                block(a,a+.849,9.863,10.001,-4.515,-4.32,.012,BASALT)
                block(a,a+.849,9.854,9.985,-4.327,-4.267,.008,KEY)
    for left,right in ((20.926,22.146),(23.576,24.806),(26.166,27.476)):
        block(left-.027,right+.027,6.822,6.928,-3.546,-3.378,.011,ASHLAR)
        block(left-.047,right+.047,6.829,6.943,-3.397,-3.34,.008,KEY)
        block(left,right,6.916,6.936,-3.516,-3.49,.003,BRONZE)
        for x in (left+.102,right-.102):
            block(x-.076,x+.076,6.847,6.895,-4.503,-3.521,.007,BASALT)
            for y in (-4.354,-3.681):
                block(x-.044,x+.044,6.89,6.912,y-.044,y+.044,.008,BRONZE)
        block(left+.084,right-.084,6.785,6.855,-4.226,-4.197,.004,BRONZE)
        block(left,right,6.792,6.919,-4.508,-4.445,.009,BASALT)
    for x in (20.85,24.56,27.72):
        for h in (-2.811,-2.513):
            block(x-.167,x+.167,9.561,9.878,h,h+.027,.003,BRONZE)
        for dx in (-.079,.079):
            block(x+dx-.008,x+dx+.008,9.571,9.589,-2.817,-2.478,.002,BRONZE)


def audit(obj, heights=None):
    bm=bmesh.new()
    bm.from_mesh(obj.data)
    assert all(e.is_manifold and e.is_contiguous for e in bm.edges)
    assert all(f.calc_area()>1e-10 for f in bm.faces)
    assert bm.calc_volume(signed=True)>0
    layer=bm.loops.layers.uv.active
    assert layer
    for f in bm.faces:
        bands={math.floor(l[layer].uv.x/4) for l in f.loops}
        assert len(bands)==1 and 0<=next(iter(bands))<=10, (bands,str(f))
        uvs=[loop[layer].uv.copy() for loop in f.loops]
        assert abs(sum(a.x*b.y-b.x*a.y for a,b in zip(uvs,uvs[1:]+uvs[:1])))>1e-12
    points=[obj.matrix_world@v.co for v in bm.verts]
    if heights is None:
        heights = [-4.5+(i+1)*6/35 for i in range(35)]
    for h in heights:
        assert sum(abs(p.z-h)<.0001 for p in points)>=20
    print("QA",obj.name,len(bm.verts),len(bm.faces),"volume",bm.calc_volume(),"bounds",
          [(min(p[j] for p in points),max(p[j] for p in points)) for j in range(3)])
    bm.free()


if __name__ == '__main__':
    args = sys.argv[sys.argv.index('--')+1:]
    out = Path(args[0]).resolve()

    if len(args)>1 and args[1]=='check':
        bpy.ops.import_scene.fbx(filepath=str(out))
        audit(next(o for o in bpy.context.scene.objects if o.type=='MESH'))
    else:
        stones = survey()
        landing(stones)
        stairs()
        upper_gate()
        gallery()
        write_beds(stones)
        data=bpy.data.meshes.new('Court courses')
        data.from_pydata(points,[],polygons)
        layer=data.uv_layers.new(name='UVMap')
        assert len(data.loops)==len(coords)
        for loop,coord in zip(layer.data,coords):
            loop.uv=coord
        data.update()
        obj=bpy.data.objects.new('Court courses',data)
        bpy.context.collection.objects.link(obj)
        data.materials.append(bpy.data.materials.new('Watercourt limestone'))
        audit(obj)
        bpy.context.scene.unit_settings.system='METRIC'
        assert bpy.ops.export_scene.fbx(filepath=str(out),axis_forward='-Z',axis_up='Y',
            apply_scale_options='FBX_SCALE_ALL',bake_space_transform=True,object_types={'MESH'},
            bake_anim=False,add_leaf_bones=False,use_triangles=True,path_mode='STRIP')=={'FINISHED'}
