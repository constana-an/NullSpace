"""Export only the approved LT furniture and wall liners from the Blender study.
Bake short-range visibility in room space. Unity reads one indexed mesh, in metres.
"""
import math
from pathlib import Path
import struct
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree

dest = Path(sys.argv[sys.argv.index("--")+1])
obj_names = {"Dado", "Stepped dado", "Felt", "Batten", "Sill", "Back rail", "Bracket",
             "Wall lamp", "Opal shade", "Speaker cabinet", "Speaker slot", "Badge"}
bevel = {"Writing surface","Shaped back","Top rail","Seat","Bullnose","Desk lip","Back rail"}
wood = {"Oak","Bentwood","Stained frame"}
materials = {m.name:tuple(m.diffuse_color[:3]) for m in bpy.data.materials}
materials.update({"Opal":(.93,.935,.83), "Sash":(.72,.625,.45), "Frost":(.48,.615,.69)})
surfaces = []
counts = {}


def polygon(verts, normal, mat):
    surfaces.append((verts, normal, mat))


def panel(center, u, v, mat):
    p, a, b = Vector(center), Vector(u)*.5, Vector(v)*.5
    polygon([p-a-b, p+a-b, p+a+b, p-a+b], a.cross(b).normalized(), mat)


def overlays():
    # Light boxes are flush with a solid wall. Leave the central lamp and both dynamic discs clear.
    for side in (-1,1):
        for i in range(3):
            x = side*(1.34+.94*i)
            panel((x,-3.827,5.35),(-.94,0,0),(0,0,2.28),"Stained frame")
            for j in (-1,1):
                for h, height in [(5.00,1.45),(6.095,.64)]:
                    panel((x+j*.219,-3.816,h),(-.405,0,0),(0,0,height),"Frost")
            panel((x,-3.807,4.20),(-.937,0,0),(0,0,.066),"Sash")
        # A narrow band of green plaster on the front and the rear wall.
        for wall in (-1,1):
            x = 3.846 if wall==1 else -3.831
            for y,h,w in [(.669,1.338,"School green"), (1.372,.060,"Skirting"),(.076,.125,"Skirting")]:
                panel((x,side*2.11,y),(0,-wall*3.40,0),(0,0,h),w)
    # A small analogue clock, above the board, away from the moving axis line.
    for radius, x, mat in [(.305,3.806,"Cast iron"),(.275,3.802,"Chalk")]:
        for i in range(48):
            def edge(j):
                t = -math.tau*j/48
                return Vector((x,.10+radius*math.cos(t),3.036+radius*math.sin(t)))
            polygon([Vector((x,.10,3.036)),edge(i),edge(i+1)],Vector((-1,0,0)),mat)
    for i in range(14):
        t = (i if i<12 else [4.9,1.4][i-12])*math.pi/6
        length, pos = (.044,.237) if i<12 else ((.208,.104) if i==12 else (.143,.0715))
        direction = Vector((0,math.cos(t),math.sin(t)))
        panel(Vector((3.797-(i*.0002),.10,3.036))+pos*direction,
              direction*length,(0,.019*math.sin(t),-.019*math.cos(t)),"Cast iron")


objects = []
for group in bpy.context.scene.collection.children:
    for obj in group.objects:
        key = obj.name.split('.')[0]
        if not (group.name.startswith('03 ') or key in obj_names):
            continue
        # The shell already owns colour-changing axis lines. No static orange replacement.
        if key in ("Aisle inlay","Disc"):
            continue
        if key in ("Dado","Stepped dado"):
            # Avoid overshooting the cube, and clear the actual opening trims.
            obj.location.y = math.copysign((3.827 if key=="Dado" else 3.814) - (.005 if obj.active_material.name=="Skirting" else 0), obj.location.y)
        for m in list(obj.modifiers):
            if key in bevel:
                m.segments = 1
            else:
                obj.modifiers.remove(m)
        objects.append(obj)

bpy.context.view_layer.update()
deps = bpy.context.evaluated_depsgraph_get()
for obj in objects:
    key = obj.name.split('.')[0]
    counts[key] = counts.get(key,0)+1
    ev = obj.evaluated_get(deps)
    mesh = ev.to_mesh()
    mat = mesh.materials[0].name
    world = obj.matrix_world
    rot = world.to_3x3().inverted().transposed()
    for p in mesh.polygons:
        pts = [world @ mesh.vertices[k].co for k in p.vertices]
        # Back and front become floor/ceiling. Limit painted relief to a few centimetres.
        if key in ("Wall lamp","Opal shade","Felt","Batten","Sill","Back rail","Bracket"):
            for pt in pts:
                pt.x = -3.85+(pt.x+3.85)*.26
        if key in ("Speaker cabinet","Speaker slot","Badge"):
            for pt in pts:
                pt.x = 3.85+(pt.x-3.85)*.22
        if key in ("Dado","Stepped dado"):
            for pt in pts:
                pt.y = max(-3.848,min(3.848,pt.y))
        if p.area < 1e-9:
            continue
        normal = (rot @ p.normal).normalized()
        if obj.type=='FONT' and normal.dot(-obj.location) < 0:
            normal.negate()
            pts.reverse()
        polygon(pts,normal,mat)
    ev.to_mesh_clear()
assert counts["Seat"] == 32 and counts["Aisle"] == 8
overlays()
verts, faces = [], []
for pts, _, _ in surfaces:
    faces.append(list(range(len(verts),len(verts)+len(pts))))
    verts.extend(pts)
tree = BVHTree.FromPolygons(verts,faces)
samples = []
for i in range(12):
    t = i*2.39996
    h = math.sqrt((i+.5)/12)
    r = math.sqrt(1-h*h)
    samples.append((r*math.cos(t),r*math.sin(t),h))


def shade(p,n,mid):
    forward = n.orthogonal().normalized()
    side = n.cross(forward)
    origin = p+n*.005+(mid-p)*.047
    shade = 0
    for a,b,c in samples:
        dist = tree.ray_cast(origin,forward*a+side*b+n*c,.53)[3]
        if dist is not None:
            shade += 1-dist/.53
    return max(.29,1.-shade*.059)


stream = bytearray()
indices = []
index = 0
for points,n,mat in surfaces:
    mid = sum(points,Vector())/len(points)
    c = materials[mat]
    kind = 1 if mat in wood else 2 if mat=='Terrazzo' else 3 if mat in ('Frost','Porcelain') else 0
    for p in points:
        occ = 1 if kind==3 else shade(p,n,mid)
        stream.extend(struct.pack('<10f',p.x,p.z,p.y,n.x,n.z,n.y,*[v*occ for v in c],kind))
    for j in range(1,len(points)-1):
        indices.extend((index,index+j+1,index+j))
    index += len(points)
assert index < 65535 and all(abs(p.x)<=3.851 and abs(p.y)<=3.851 and -.001<=p.z<=7.7 for p in verts)
with dest.open('xb') as f:
    f.write(struct.pack('<II',index,len(indices)))
    f.write(stream)
    f.write(struct.pack('<%dH'%len(indices),*indices))
print("LT",index,"vertices",len(indices)//3,"triangles", dest.stat().st_size,"bytes",counts)
