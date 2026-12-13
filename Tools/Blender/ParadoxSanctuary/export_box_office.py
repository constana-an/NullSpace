"""Blender -b --factory-startup -P export_box_office.py -- <output.fbx>.
Theatre window and the two spillway lamps. Positions below are Unity metres.
"""
import sys
from math import cos, sin, pi
from pathlib import Path

import bpy
import bmesh
from mathutils import Vector

args = sys.argv[sys.argv.index("--") + 1:]
out = Path(args[0]).resolve()
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = 'METRIC'
iron, teal, bronze, brass, gold, wine, trim, recess, copper = (
    '24252b', '245055', '725036', 'bf8640', 'f0c270', '722438', 'd09c55', '121920', '89543a')
points, faces, colors = [], [], []


def shell(loops, tint):
    start = len(points)
    n = len(loops[0])
    for ring in loops:
        for x, y, z in ring:
            points.append((-x, -z, y))
            colors.append(tuple(v / 255 for v in bytes.fromhex(tint)) + (1,))
    faces.append(tuple(range(start, start+n))[::-1])
    for a in range(start, start + n*(len(loops)-1), n):
        for i in range(n):
            j = (i+1) % n
            faces.append((a+i, a+j, a+j+n, a+i+n))
    faces.append(tuple(range(len(points)-n, len(points))))


def box(x, y, z, dx, dy, dz, color):
    shell([[(x+i*dx/2, y+j*dy/2, z+k*dz/2) for i, j in ((1,1),(-1,1),(-1,-1),(1,-1))]
           for k in (-1,1)], color)


def rod(a, b, radius, color, n=10):
    a, b = Vector(a), Vector(b)
    axis = (b-a).normalized()
    u = axis.orthogonal().normalized()*radius
    v = axis.cross(u)
    shell([[p + u*cos(i*2*pi/n) + v*sin(i*2*pi/n) for i in range(n)] for p in (a,b)], color)


def line(pts, r, color):
    for a, b in zip(pts, pts[1:]):
        rod(a, b, r, color, 8)


def arch(x, y, z, r, width, depth, color, begin=0, end=pi, count=28):
    shell([[(x+d, y+w*sin(t), z+w*cos(t)) for d,w in
            ((0,r),(depth,r),(depth,r+width),(0,r+width))]
           for t in [begin+(end-begin)*i/count for i in range(count+1)]], color)


# Stay inside the projecting stone curb (x = -2.235) below head height.
# The window frame spans z=17.32..18.68. The lantern projects at z=17.44.
box(-2.424, 1.929, 18, .068, 1.547, 1.166, recess)
for i in range(11):
    box(-2.384, 1.20+i*.095, 18, .038, .080, 1.135, teal)
for s in (-1,1):
    z = 18+s*.716
    box(-2.448, 1.87, z, .222, 1.93, .148, iron)
    box(-2.331, 1.86, z, .05, 1.77, .073, bronze)
    box(-2.300, 1.86, z, .019, 1.64, .026, brass)
    for y in (1.02,2.69):
        box(-2.358, y, z, .154, .12, .192, brass)
box(-2.393, 1.053, 18, .264, .093, 1.78, bronze)
box(-2.285, 1.074, 18, .068, .040, 1.81, trim)
box(-2.374, 2.238, 18, .060, .086, 1.31, brass)
# Brass fanlight above the drawn shutter.
arch(-2.359, 2.25, 18, .52, .056, .045, brass)
for i in range(1,8):
    t = i*pi/8
    rod((-2.335,2.25,18), (-2.335,2.25+.54*sin(t),18+.54*cos(t)), .013, trim)
rod((-2.36,2.25,18),(-2.286,2.25,18),.107,gold,16)
box(-2.436,2.881,18,.275,.115,1.70,bronze)
box(-2.302,2.924,18,.063,.052,1.82,brass)

# Rain leader with collars, pipe shoe, and a slotted stone drain over the curb.
z = 20.55
rod((-2.413,.25,z),(-2.413,3.5,z),.068,copper,16)
for h in (.35,1.22,2.75,3.37):
    box(-2.525,h,z,.14,.067,.21,iron)
    rod((-2.413,h-.043,z),(-2.413,h+.043,z),.084,bronze,16)
line([(-2.413,.29,z),(-2.373,.226,z),(-2.305,.185,z)],.061,copper)
box(-2.395,.153,z,.298,.018,.78,iron)
for i in range(-5,6):
    box(-2.391,.167,z+i*.064,.253,.014,.026,bronze)

# A double-sided, harp-shaped theatre sign on a cantilevered iron bracket.
z = 19.45
box(-2.472,3.04,z,.187,1.33,.203,iron)
box(-2.362,3.10,z,.05,1.18,.102,bronze)
box(-1.501,3.527,z,1.86,.081,.077,iron)
box(-1.507,3.578,z,1.794,.025,.083,brass)
rod((-2.4,2.878,z),(-1.796,3.514,z),.038,bronze)
rod((-.617,3.456,z),(-.617,3.65,z),.063,brass)
x,y=-1.235,2.881
for s in (-1,1):
    xx=x+s*.299
    rod((xx,3.19,z),(xx,3.529,z),.023,brass)
def disc(rad, depth, tint):
    rod((x,y,z-depth),(x,y,z+depth),rad,tint,32)
disc(.514,.043,iron)
disc(.478,.058,brass)
disc(.444,.069,teal)
disc(.393,.076,recess)
disc(.376,.082,wine)
for s in (-1,1):
    def motif(coords,r):
        line([(x+i, y+j, z+s*.097) for i,j in coords],r,gold)
    for k in (-1,1):
        motif([(k*.144,.19),(k*.235,.24),(k*.186,.114),(k*.214,-.062),
               (k*.168,-.156),(k*.085,-.191),(0,-.196)],.022)
    motif([(-.172,.11),(.172,.11)],.018)
    motif([(-.107,-.244),(.107,-.244)],.024)
    for k in (-1,0,1):
        motif([(k*.074,-.178),(k*.074,.116)],.011)
    for i in range(8):
        a=i*pi/4
        xx,yy=x+.417*cos(a),y+.417*sin(a)
        rod((xx,yy,z+s*.068),(xx,yy,z+s*.086),.017,gold,8)

enamel = bpy.data.materials.new('Box office enamel')


def bake(name):
    bpy.ops.object.select_all(action='DESELECT')
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(points, [], faces)
    mesh.update()
    bm = bmesh.new()
    bm.from_mesh(mesh)
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    assert all(e.is_manifold for e in bm.edges)
    assert all(f.calc_area()>1e-8 for f in bm.faces)
    assert all(p[0] >= 2.235 for p in points if p[2] < 2.3)
    bm.to_mesh(mesh)
    bm.free()
    paint = mesh.color_attributes.new(name='Finish', type='BYTE_COLOR', domain='POINT')
    for attr, color in zip(paint.data, colors):
        attr.color_srgb = color
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    bpy.context.view_layer.objects.active = obj
    obj.select_set(True)
    mesh.materials.append(enamel)
    # Keep an unwrap for further painting. The player reads the Finish colour layer.
    bpy.ops.object.mode_set(mode='EDIT')
    bpy.ops.mesh.select_all(action='SELECT')
    bpy.ops.uv.smart_project(angle_limit=0.93, island_margin=0.002, scale_to_bounds=True)
    bpy.ops.object.mode_set(mode='OBJECT')
    mesh.calc_loop_triangles()
    print(name, len(points), 'vertices', len(mesh.loop_triangles), 'triangles', flush=True)
    points.clear()
    faces.clear()
    colors.clear()


bake('Lyre')


# The two stone springers face the open basin. The lamps project over water,
# mounted to the outer faces, well above the walking deck at y=1.50.
def pendant(x):
    z = -9.54
    box(x, 4.98, -10.21, .265, .88, .19, iron)
    box(x, 5.01, -10.109, .169, .75, .044, bronze)
    rod((x, 4.68, -10.16), (x, 5.30, z), .048, bronze)
    box(x, 5.32, -9.863, .135, .112, .85, iron)
    box(x, 5.38, -9.851, .109, .035, .82, brass)
    rod((x, 5.096, z), (x, 5.483, z), .068, brass)
    # Patinated eight-sided cap and fluted opal glass.
    def shade(section, color):
        shell([[(x+r*cos(a*pi/4), y, z+r*sin(a*pi/4)) for a in range(8)]
               for y,r in section], color)
    shade([(5.18,.062),(5.046,.212),(4.966,.386),(4.91,.38)],teal)
    shade([(4.935,.399),(4.884,.395)],brass)
    shade([(4.899,.291),(4.32,.229),(4.19,.137)],'fff0ce')
    for i in range(8):
        c,s = cos(i*pi/4),sin(i*pi/4)
        rod((x+c*.301,4.905,z+s*.301),(x+c*.228,4.281,z+s*.228),.025,iron,6)
    shade([(4.321,.259),(4.264,.274),(4.098,.112),(4.012,.055)],bronze)
    shade([(4.314,.284),(4.272,.285)],brass)
    rod((x,4.06,z),(x,3.921,z),.069,brass)


for pier in (-7.15, 2.75):
    pendant(pier)
bake('Spillway lamps')
assert bpy.ops.export_scene.fbx(filepath=str(out), axis_forward='-Z', axis_up='Y',
    apply_scale_options='FBX_SCALE_ALL', bake_space_transform=True, object_types={'MESH'},
    bake_anim=False, add_leaf_bones=False, use_triangles=True, colors_type='SRGB',
    path_mode='STRIP') == {'FINISHED'}
