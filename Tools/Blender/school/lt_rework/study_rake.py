"""Room_LT spatial study. For review only. Run from the repository root in Blender."""
import json
import random
import sys
from math import cos, sin, pi, radians
from pathlib import Path

import bpy
from mathutils import Matrix, Vector

dest = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
dest.mkdir(parents=True, exist_ok=False)
level = json.loads(Path("Assets/_Project/Data/Levels/Level_C4_School.json").read_text())
room = next(r for r in level["rooms"] if r["roomId"] == "Room_LT")
assert list(room["size"].values()) == [7.7] * 3
assert room["rotation"]["initialTurns"] == ["X-", "Z+"]
assert [(d["wall"], d["offset"], d.get("elevation", 0)) for d in room["doors"]] == [
    ("North", -2.5, 4.1), ("North", 2., 0)]
assert {(a["wall"], a["offset"], a["size"], a.get("offsetZ", a.get("elevation")))
        for a in room["apertures"]} == {("Ceiling", 2.2875, .6, 1.475), ("East", 3.1125, .6, 4.5)}

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.render.engine = 'CYCLES'
scene.cycles.samples = 8
scene.cycles.use_denoising = True
scene.cycles.max_bounces = 5
scene.render.resolution_x, scene.render.resolution_y = 1280, 800
scene.render.resolution_percentage = 100
scene.render.image_settings.file_format = 'PNG'
scene.view_settings.view_transform = 'AgX'
scene.view_settings.look = 'AgX - Medium High Contrast'
scene.world = bpy.data.worlds.new("Sky")
scene.world.use_nodes = True
sky = scene.world.node_tree.nodes.get('Background')
sky.inputs['Color'].default_value = (.72,.846,1.,1)
sky.inputs['Strength'].default_value = 2.35
scene.view_settings.exposure = -.54
random.seed(44)


def material(name, rgb, rough=.56, metal=0., glow=0., grain=None):
    mat = bpy.data.materials.new(name)
    mat.diffuse_color = (*rgb, 1)
    if not mat.use_nodes:
        mat.use_nodes = True
    nodes, link = mat.node_tree.nodes, mat.node_tree.links.new
    shader = nodes.get("Principled BSDF")
    shader.inputs["Base Color"].default_value = (*rgb, 1)
    shader.inputs["Roughness"].default_value = rough
    shader.inputs["Metallic"].default_value = metal
    if glow:
        shader.inputs["Emission Color"].default_value = (*rgb, 1)
        shader.inputs["Emission Strength"].default_value = glow
    if grain:
        tex = nodes.new("ShaderNodeTexNoise")
        tex.inputs["Scale"].default_value = 1
        tex.inputs["Detail"].default_value = 4
        uv = nodes.new("ShaderNodeTexCoord")
        mul = nodes.new("ShaderNodeVectorMath")
        mul.operation = 'MULTIPLY'
        mul.inputs[1].default_value = grain
        link(uv.outputs["Object"], mul.inputs[0])
        link(mul.outputs[0], tex.inputs[0])
        ramp = nodes.new("ShaderNodeValToRGB")
        for el, factor, at in zip(ramp.color_ramp.elements, (.48, 1.32), (.29, .71)):
            el.position = at
            el.color = (*(v * factor for v in rgb), 1)
        link(tex.outputs["Fac"], ramp.inputs[0])
        link(ramp.outputs[0], shader.inputs["Base Color"])
    return mat


cream = material("Limewash", (.81, .755, .635))
celadon = material("School green", (.19, .345, .298))
dark = material("Skirting", (.063, .119, .10))
stone = material("Terrazzo", (.47, .43, .355), .41, grain=(160, 160, 160))
light = material("Stone nosing", (.69, .636, .49))
iron = material("Cast iron", (.028, .058, .054), .36, .45)
brass = material("Brushed brass", (.57, .306, .093), .33, .55)
oak = material("Oak", (.47, .203, .061), .38, grain=(74, 3, 54))
ply = material("Bentwood", (.315, .105, .032), .41, grain=(52, 3, 42))
walnut = material("Stained frame", (.153, .059, .028), .39, grain=(27, 23, 3))
glass = material("Diffuse light", (.84, .94, 1.), glow=2.3)
tube = material("Porcelain", (1, .917, .72), glow=3.)
blue = material("X enamel", (.041, .19, .374))
amber = material("Z enamel", (.68, .294, .045))
red = material("Vermilion", (.53, .055, .023))
board = material("Slate", (.021, .080, .058), .85, grain=(4, .9, 3))
chalk = material("Chalk", (.93, .879, .72))
gold = material("Lens", (1., .53, .09), glow=3.)
cache = {}


def add(name, shape, position):
    obj = bpy.data.objects.new(name, shape)
    group.objects.link(obj)
    obj.location = position
    return obj


def section(name):
    global group
    group = bpy.data.collections.new(name)
    scene.collection.children.link(group)


def box(name, p, size, mat, bevel=.008):
    key = (size, mat)
    if key not in cache:
        mesh = bpy.data.meshes.new(name)
        x, y, z = (s / 2 for s in size)
        mesh.from_pydata([(a, b, c) for c in (-z, z) for a, b in
                          [(-x, -y), (x, -y), (x, y), (-x, y)]], [],
                         [(3, 2, 1, 0), (4, 5, 6, 7), (0, 1, 5, 4), (1, 2, 6, 5),
                          (2, 3, 7, 6), (3, 0, 4, 7)])
        mesh.materials.append(mat)
        cache[key] = mesh
    obj = add(name, cache[key], p)
    if bevel:
        mod = obj.modifiers.new("Soft edge", 'BEVEL')
        mod.width, mod.segments = min(min(size) * .4, bevel), 2
        mod.harden_normals = True
    return obj


def stroke(points, mat, radius=.009, loop=False):
    curve = bpy.data.curves.new("Line", 'CURVE')
    curve.dimensions = '3D'
    curve.bevel_depth = radius
    curve.bevel_resolution = 1
    spline = curve.splines.new('POLY')
    spline.points.add(len(points) - 1)
    for pt, pos in zip(spline.points, points):
        pt.co = (*pos, 1)
    spline.use_cyclic_u = loop
    curve.materials.append(mat)
    return add("Line", curve, (0, 0, 0))


def facing(n):
    front = Vector(n)
    up = Vector((0, 0, 1))
    return Matrix([up.cross(front), up, front]).transposed().to_euler()


def label(s, p, n, size, mat):
    data = bpy.data.curves.new(s, 'FONT')
    data.body, data.align_x, data.align_y, data.size = s, 'CENTER', 'CENTER', size
    data.materials.append(mat)
    add(s, data, p).rotation_euler = facing(n)


def disc(p, n, r, mat):
    data = bpy.data.meshes.new("Disc")
    data.from_pydata([(r*cos(i*pi/32), r*sin(i*pi/32), 0) for i in range(64)], [], [tuple(range(64))])
    data.materials.append(mat)
    add("Disc", data, p).rotation_euler = facing(n)


section("01  Shell and corridor returns")
box("Floor", (0, 0, -.075), (7.7, 7.7, .15), stone, 0)
box("Rear", (-3.925, 0, 3.85), (.15, 7.7, 7.7), cream, 0)


def shell(name, d, x0, x1, z0, z1):
    u, v = (x0+x1)/2, (z0+z1)/2
    a, b = x1-x0, z1-z0
    if name == "North":
        box(name, (u, d, v), (a, .15, b), cream, 0)
    elif name == "East":
        box(name, (d, u, v), (.15, a, b), cream, 0)
    else:
        box(name, (u, v, d), (a, b, .15), cream, 0)


for name, hole, top, low, plane in [
    ("North", (-3.60, -1.40, 4.10, 6.30), 7.7, 0, 3.925),
    ("East", (2.8125, 3.4125, 4.2, 4.8), 7.7, 0, 3.925),
    ("Ceiling", (1.9875, 2.5875, 1.175, 1.775), 3.85, -3.85, 7.775)]:
    a, b, c, e = hole
    shell(name, plane, -3.85, a, low, top)
    shell(name, plane, a, b, low, c)
    shell(name, plane, a, b, e, top)
    if name == "North":
        shell(name, plane, b, .9, 0, top)
        shell(name, plane, .9, 3.1, 2.2, top)
        shell(name, plane, 3.1, 3.85, 0, top)
    else:
        shell(name, plane, b, 3.85, low, top)

for x, sill, sign in [(-2.5, 4.1, "LT-1   /   G2-5"), (2., 0., "LT-2   /   G1-6")]:
    for side in [-1, 1]:
        box("Door jamb", (x+side*1.16, 3.83, sill+1.1), (.12, .18, 2.2), walnut)
    box("Lintel", (x, 3.83, sill+2.26), (2.44, .18, .12), walnut)
    h = 3.16 if sill else 2.79
    box("Sign", (x, 3.80, h), (1.43, .055, .43), chalk)
    box("Red header", (x, 3.767, h+.19), (1.43, .014, .049), red)
    label(sign, (x, 3.76, h), (0,-1,0), .165, iron)
    box("Gallery floor", (x, 5.5, sill-.06), (15., 3.4, .12), stone)
    box("Gallery soffit", (x, 5.5, sill+3.23), (15., 3.4, .16), cream)
    for end in (-6.,6.):
        box("Gallery return", (x+end, 5.5, sill+1.6), (.16,3.4,3.2), cream)
    box("Gallery dado", (x, 7., sill+.65), (12., .16, 1.30), celadon)
    box("Gallery glazing", (x, 7., sill+2.3), (12., .12, 2.), glass)
    for j in range(-9,10):
        box("Gallery sash", (x+j*.66, 6.9, sill+2.3), (.065, .08, 2.), cream)
for offset in [-.34, .34]:
    for k in [0,1]:
        u, v = (offset, 0) if k else (0, offset)
        a, b = (.08, .76) if k else (.76, .08)
        box("LTE", (3.85, 3.1125+u, 4.5+v), (.012, a, b), gold)
        box("LTT", (2.2875+u, 1.475+v, 7.66), (a, b, .1), gold)

section("02  Fixed wall linings and light boxes")
# A luminous wall lining, no through openings to the rooms on the south.
for z, height in [(1.97, 3.94), (7.14, 1.12)]:
    box("South", (0, -3.925, z), (7.7, .15, height), cream, 0)
for i in range(5):
    cx = (i-2)*1.54
    for j in ([-1, 0, 1] if i == 4 else [-1, 0]):
        box("Mullion", (cx+.77*j, -3.79, 5.26), (.044 if j == 0 else .09, .13, 2.64), cream)
for h in (3.94, 5.74, 6.56):
    box("Transom", (0, -3.78, h), (7.7, .16, .094), cream)
for x0, x1, side in [(-3.85, 3.85, -1), (-3.85, .78, 1), (3.22, 3.85, 1)]:
    for z, height, mat in [(.72, 1.44, celadon), (1.44, .052, dark), (.09, .18, dark)]:
        box("Dado", ((x0+x1)/2, side*(3.825 if mat == celadon else 3.81), z), (x1-x0, .056, height), mat)
for side in (-1,1):
    for row in range(4):
        for dz, size, mat in [(0, 1.4, celadon), (.7, .047, dark)]:
            box("Stepped dado", (-.9625-row*.825, side*3.799, 1.+.30*row+dz),
                (.825, .055, size), mat)
for side in [-1,1]:
    box("Plinth", (side*3.82, 0, .713), (.06, 7.70, 1.426), celadon)
    box("Top bead", (side*3.791, 0, 1.43), (.057, 7.70, .046), dark)
    for i in [-1,0,1]:
        box("Light tray", (i*2.58, side*2.32, 7.515), (1.56, .24, .1), iron)
        box("Diffuser", (i*2.58, side*2.32, 7.455), (1.44, .19, .04), tube)
    for x in [-1.27, 1.27]:
        box("Rib", (x, 0, 7.59), (.21, 7.7, .22), cream)
    for z in [3.85, 6.91]:
        box("Frieze", (side*3.795, 0, z), (.052, 7.7, .056), amber if z < 6 else light)
        box("Frieze", (0, side*3.79, z), (7.7, .046, .056), blue if z < 6 else light)
    for p, n, mat, axis in [((side*3.76,0,4.54),(-side,0,0),blue,"X"),
                             ((0,side*3.75,4.54),(0,-side,0),amber,"Z")]:
        for depth, radius, m in [(0,.43,mat),(.004,.369,cream),(.006,.353,mat)]:
            disc(Vector(p)+Vector(n)*depth, n, radius, m)
        label(axis, Vector(p)+Vector(n)*.009, n, .34, cream)
box("Blue inlay", (0, 0, .002), (.047, 7.7, .004), blue, 0)
box("Amber inlay", (1.475, 0, .003), (4.75, .044, .004), amber, 0)
for i in range(-4, 5):
    box("Joint", (i*.84, 0, .0006), (.005, 7.7, .001), dark, 0)
    box("Joint", (0, i*.84, .0006), (7.7, .005, .001), dark, 0)

# Absorptive backing, timber battens and a continuous rail behind the last seats.
for y in (-2.23, 2.23):
    width = 2.84
    box("Felt", (-3.824, y, 2.85), (.047, width, 1.46), walnut)
    for i in range(-int(width/.16)+1, int(width/.16)):
        box("Batten", (-3.780, y+i*.08, 2.85), (.048, .058, 1.46), oak)
    for z in (2.14, 3.58):
        box("Sill", (-3.758, y, z), (.094, width+.035, .072), walnut)
    box("Back rail", (-3.686, y, 2.227), (.08, width, .077), walnut, .025)
    for dy in [-.38,.38]:
        box("Bracket", (-3.707, y+width*dy, 2.16), (.104,.036,.096), iron)
for y in (-2.24, 2.24):
    box("Wall lamp", (-3.722, y, 3.23), (.09, 1.37, .127), iron)
    box("Opal shade", (-3.654, y, 3.21), (.075, 1.245, .081), tube)

section("03  Continuous rake, aisle and paired banks")
x = -.90
for step in range(8):
    aisle_run = .90 if step == 7 else (3.85 - .90 - .90) / 7
    h = .15*(step+1)
    box("Aisle", (x-aisle_run/2, 0, h/2), (aisle_run, 1.6, h), stone)
    box("Bullnose", (x-.02, 0, h-.021), (.061, 1.6, .042), light)
    box("Non-slip", (x-.077, 0, h+.001), (.033, 1.59, .003), dark)
    box("Aisle inlay", (x-aisle_run/2, 0, h+.002), (aisle_run, .042, .004), amber)
    x -= aisle_run
for row in range(4):
    x, h = -.55-row*.825, .30*(row+1)
    for s in [-1,1]:
        y = 2.325*s
        box("Tier", (x-.4125, y, h/2), (.825, 3.05, h), stone)
        box("Kerb", (x-.40, .819*s, h+.017), (.80, .038, .066), light)
        box("Plinth", (x-.04, y, h+.065), (.088, 2.96, .13), walnut)
        box("Desk apron", (x-.065, y, h+.433), (.052, 2.925, .595), ply)
        box("Desk lip", (x-.031, y, h+.675), (.037, 2.96, .053), walnut)
        box("Writing surface", (x-.16, y, h+.722), (.34, 2.986, .056), oak, .018)
        box("Pencil strip", (x-.032, y, h+.757), (.042, 2.963, .017), walnut)
        for j in range(5):
            cy = s*(.869+j*.725)
            box("Upright", (x-.115, cy, h+.348), (.157, .047, .696), iron)
            box("Apron rib", (x-.034, cy, h+.392), (.052, .039, .559), walnut)
            box("Foot", (x-.17, cy, h+.017), (.302, .08, .034), iron)
        box("Row plate", (x-.178, .82*s, h+.556), (.241, .017, .179), brass)
        label(chr(65+row), (x-.178, .808*s, h+.556), (0,-s,0), .158, iron)
        for j in range(4):
            cy = s*(1.2315+j*.725)
            box("Footplate", (x-.559, cy, h+.018), (.29, .24, .036), iron)
            box("Standard", (x-.583, cy, h+.236), (.072, .121, .458), iron)
            box("Seat", (x-.53, cy, h+.455), (.358, .535, .055), ply, .026)
            box("Seat facing", (x-.528, cy, h+.483), (.336, .509, .022), oak)
            for a in [-.21,.21]:
                box("Support", (x-.687, cy+a, h+.613), (.034, .042, .389), iron).rotation_euler.y = -.15
            box("Shaped back", (x-.713, cy, h+.766), (.046, .55, .279), oak, .022).rotation_euler.y = -.15
            box("Top rail", (x-.738, cy, h+.891), (.056, .554, .048), ply, .02)
            for a in [-.21,.21]:
                disc((x-.683, cy+a, h+.739), (1,0,0), .012, brass)
            if random.random() < .235:
                angle = random.uniform(-.17,.17)
                cover = random.choice((red, blue, celadon, walnut))
                for dh, th, mat in [(.002,.004,cover),(.013,.018,chalk),(.024,.004,cover)]:
                    box("Workbook", (x-.178, cy, h+.75+dh), (.224,.164,th), mat).rotation_euler.z = angle
                box("Name slip", (x-.131, cy, h+.777), (.043, .09, .002), chalk).rotation_euler.z = angle

section("04  Optics lecture")
box("Panelling", (3.746, .1, 1.35), (.105, 4.79, 2.70), walnut)
for i in range(8):
    box("Panel", (3.68, -1.946+i*.585, .48), (.065,.546,.801), ply)
for i in (-1, 0, 1):
    y = .10+i*1.54
    box("Chalkboard", (3.648, y, 1.756), (.083, 1.52, 1.603), board)
    circle = [(3.598, y+.478*cos(j*pi/52), 1.76+.478*sin(j*pi/52)) for j in range(104)]
    stroke(circle, chalk, .006, True)
    stroke([(3.59, y-.64, 1.76), (3.59, y+.64, 1.76)], chalk, .003)
    stroke([(3.59, y-.16, 1.206), (3.59, y+.16, 2.314)], chalk, .004)
    stroke([circle[j] for j in (41-i*7, 86, 14+i*5, 41-i*7)], light, .008)
    for j in (41-i*7,86,14+i*5):
        disc(circle[j], (-1,0,0), .022, chalk)
    label(("I","II","III")[i+1], (3.59, y+.61, 2.388), (-1,0,0), .127, chalk)
for z in [.915, 2.591]:
    box("Frame", (3.623,.1,z), (.131,4.784,.077), oak)
box("Ledge", (3.489, .1, .904), (.159,4.717,.043), walnut)
box("Eraser", (3.486, 1.29, .96), (.084,.212,.066), oak)
box("Task light", (3.485, .1, 2.774), (.215, 4.52, .068), iron)
box("Strip", (3.49,.1,2.729), (.123,4.31,.034), tube)
for y in [-1.9, 2.1]:
    box("Arm", (3.68, y, 2.78), (.38,.05,.04), iron)
for x, r, m in [(3.78,.351,iron),(3.771,.32,cream)]:
    disc((x,.1,3.308), (-1,0,0), r, m)
for i in range(12):
    a = pi*i/6
    stroke([(3.76, .1+r*cos(a), 3.308+r*sin(a)) for r in (.25,.294)], iron,.01)
stroke([(3.748,-.129,3.403), (3.748,.1,3.308),(3.748,.19,3.442)], iron,.016)
box("Rostrum", (3.025,-.85,.49), (.474,1.132,.98), walnut)
box("Front", (2.785,-.85,.51), (.057,1.045,.792), oak)
box("Rostrum rim", (3.025,-.85,1.012), (.55,1.2,.076), oak)
box("Rostrum foot", (3.025,-.85,.063), (.55,1.2,.126), iron)
disc((2.748,-.85,.573),(-1,0,0),.168,iron)
label("LT", (2.742,-.85,.573),(-1,0,0),.158,brass)

# Keep speakers clear of the board and socket.
for y in (-2.88, 3.03):
    box("Speaker cabinet", (3.733, y, 2.45), (.204, .42, .655), walnut)
    for i in range(12):
        box("Speaker slot", (3.623, y, 2.213+.043*i), (.017,.352,.027), iron)
    box("Badge", (3.612, y, 2.161), (.014,.095,.028), brass)

section("05  Study lighting and eye positions")


def lamp(kind, pos, direction, power, color, width):
    source = bpy.data.lights.new(kind, kind)
    source.energy = power
    source.color = color
    if kind == 'AREA':
        source.shape = 'RECTANGLE'
        source.size, source.size_y = width
    else:
        source.angle = radians(width)
    add(kind, source, pos).rotation_euler = Vector(direction).to_track_quat('-Z', 'Y').to_euler()


lamp('SUN', (0,-5,7), (-.365, 1, -.91), 11, (1,.76,.475), 1.2)
lamp('AREA', (0,-3.68,5.2), (0,1,-.63), 215, (.69,.845,1), (6.9,2.4))
lamp('AREA', (0,0,7.25), (0,0,-1), 285, (1,.935,.79), (5,5))
lamp('AREA', (3.36,.10,2.688), (.24,0,-1), 37, (1,.89,.68), (.12,4.25))
for y in (-2.24, 2.24):
    lamp('AREA', (-3.58,y,3.16), (.29,0,-1), 10, (1,.79,.50), (.12,1.18))

views = [
    ("rake", (3.39, .044, 1.65), (-2.8, -.026, 1.72), 16, (0,0,1)),
    ("across", (1.58, -3.33, 1.65), (-1.79, .49, 1.77), 18, (0,0,1)),
    ("front", (-3.37, -.18, 2.85), (3.41, .22, 1.76), 18, (0,0,1)),
    ("entry", (-2.2, 3.18, 4.94), (-1.22, -1.16, 2.96), 14.66, (1,0,0)),
    ("turned", (-2.2, .38, 3.85), (-1.52, 3.85, 3.52), 14.66, (1,0,0)),
]
cameras = []
for name, eye, target, mm, vertical in views:
    lens = bpy.data.cameras.new(name)
    lens.lens = mm
    camera = add(name, lens, eye)
    back = (Vector(eye)-Vector(target)).normalized()
    right = Vector(vertical).cross(back).normalized()
    camera.rotation_euler = Matrix([right, back.cross(right), back]).transposed().to_euler()
    cameras.append(camera)
scene.camera = cameras[0]
bpy.ops.wm.save_as_mainfile(filepath=str(dest/"Lecture.blend"), compress=True)
if "--model-only" not in sys.argv:
    for camera in cameras:
        scene.camera = camera
        scene.render.filepath = str(dest/(camera.name+".png"))
        bpy.ops.render.render(write_still=True)
