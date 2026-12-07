"""Build the original Null Space Chapter 7 opera house. Coordinates are in metres."""

import json
import math
import os
import sys
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector

out = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
out.mkdir(parents=True, exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
scene.unit_settings.system = "METRIC"
bpy.context.preferences.filepaths.save_version = 0


def collection(name):
    result = bpy.data.collections.new(name)
    scene.collection.children.link(result)
    return result


entry = collection("01 Portico")
foyer = collection("02 Lantern atrium")
house = collection("03 Auditorium")
boxes = collection("04 Galleries")
stage = collection("05 Stage")
service = collection("06 Backstage")
preview = collection("90 Preview rigs")
physics = collection("99 Collision")
areas = (entry, foyer, house, boxes, stage, service)

palette = {
    "Limestone": ("C1AF94", 0, .61, 0),
    "AshTerrazzo": ("777E81", 0, .48, 0),
    "Chalk": ("E0D3B8", 0, .53, 0),
    "Graphite": ("242D37", .12, .57, 0),
    "Midnight": ("183846", .08, .59, 0),
    "PetrolVelvet": ("3B7872", 0, .76, 0),
    "OxidizedCopper": ("557A72", .30, .41, 0),
    "Bronze": ("C3986C", .73, .39, 0),
    "BurnishedBronze": ("E4BC86", .52, .30, 0),
    "BlackOak": ("9F7E63", 0, .57, 0),
    "Opal": ("FFD8A4", .02, .37, 2.8),
    "BlueGlass": ("8AD7E4", .07, .34, 2.0),
    "StageCobalt": ("344B7C", .10, .58, 0),
    "Moss": ("596759", 0, .64, 0),
    "Travertine": ("DDCEB2", 0, .52, 0),
    "PaleStone": ("C9B69D", 0, .70, 0),
    "Cedar": ("A18564", 0, .58, 0),
    "Brocade": ("244359", 0, .84, 0),
    "Mirror": ("D2DED9", 1, .18, 0),
    "Hardware": ("8F979B", .80, .48, 0),
    "Leather": ("786052", 0, .57, 0),
}


def linear(v):
    return v / 12.92 if v < .04045 else ((v + .055) / 1.055) ** 2.4


project = Path(os.environ["C7_PROJECT_ROOT"]) if "C7_PROJECT_ROOT" in os.environ else Path(__file__).resolve().parents[4]
boullee = "Assets/_Project/Art/Textures/Boullee"
snow_inn = "Assets/_Project/Art/Models/Parts/SnowInnC6/Textures"
texture_dir = out / "Textures"
texture_dir.mkdir(exist_ok=True)


def save_pixels(name, rgb):
    h, w, channels = rgb.shape
    assert channels == 3
    image = bpy.data.images.new(name, w, h, alpha=False)
    image.colorspace_settings.name = "Non-Color"
    pixels = np.ones((h, w, 4), dtype=np.float32)
    pixels[:, :, :3] = rgb
    image.pixels.foreach_set(pixels.ravel())
    image.filepath_raw = str(texture_dir / name)
    image.file_format = "PNG"
    image.save()
    bpy.data.images.remove(image)


def convert_packed_normal(stone):
    source = bpy.data.images.load(str(project / boullee / ("TEX_Boullee_" + stone + "_N.png")))
    source.colorspace_settings.name = "Non-Color"
    w, h = source.size
    pixels = np.empty(w * h * 4, dtype=np.float32)
    source.pixels.foreach_get(pixels)
    xy = pixels.reshape(h, w, 4)[:, :, :2]
    signed = xy * 2 - 1
    z = np.sqrt(np.maximum(0, 1 - np.sum(signed * signed, axis=2)))
    rgb = np.dstack((xy, z * .5 + .5))
    save_pixels("T_C7_" + stone + "_N.png", rgb)
    bpy.data.images.remove(source)


def build_surface_maps():
    for stone in ("Ashlar", "Smooth", "Slab"):
        convert_packed_normal(stone)
    size = 512
    v, u = np.mgrid[0:size, 0:size] * (math.tau / size)
    rng = np.random.default_rng(726)
    fibers = np.sin(90 * u + .35 * np.sin(3 * v)) * np.cos(117 * v)
    nap = np.sin(24 * u + 4 * np.sin(2 * v + u))
    mottling = np.sin(4 * u + 3 * v) * np.sin(3 * u - 2 * v)
    shade = np.clip(.87 + .06 * nap + .027 * fibers + .035 * mottling
                    + rng.normal(0, .018, u.shape), 0, 1)
    save_pixels("T_C7_Fabric.png", np.repeat(shade[:, :, None], 3, axis=2))
    relief = .026 * fibers + .023 * nap
    n = np.dstack((.5 + (np.roll(relief, 1, axis=1) - np.roll(relief, -1, axis=1)),
                   .5 + (np.roll(relief, 1, axis=0) - np.roll(relief, -1, axis=0)),
                   np.full(size * size, .997).reshape(size, size)))
    save_pixels("T_C7_Fabric_N.png", n)
    brushed = np.clip(.91 + .035 * np.cos(85 * v + np.cos(3 * u))
                      + .026 * np.sin(11 * v + 2 * u) + rng.normal(0, .014, u.shape), 0, 1)
    save_pixels("T_C7_Brushed.png", np.repeat(brushed[:, :, None], 3, axis=2))


build_surface_maps()
surface_maps = {
    "Limestone": (boullee + "/TEX_Boullee_Ashlar.png", "T_C7_Ashlar_N.png", .54),
    "PaleStone": (boullee + "/TEX_Boullee_Ashlar.png", "T_C7_Ashlar_N.png", .67),
    "Chalk": (boullee + "/TEX_Boullee_Smooth.png", "T_C7_Smooth_N.png", .70),
    "Travertine": (boullee + "/TEX_Boullee_Smooth.png", "T_C7_Smooth_N.png", .73),
    "AshTerrazzo": (boullee + "/TEX_Boullee_Slab.png", "T_C7_Slab_N.png", .58),
    "Graphite": (boullee + "/TEX_Boullee_Dark.png", "", 0),
    "BlackOak": (snow_inn + "/T_PG_Cedar.png", "", 0),
    "Cedar": (snow_inn + "/T_PG_Cedar.png", "", 0),
    "PetrolVelvet": ("T_C7_Fabric.png", "T_C7_Fabric_N.png", .42),
    "Brocade": ("T_C7_Fabric.png", "T_C7_Fabric_N.png", .65),
    "Bronze": ("T_C7_Brushed.png", "", 0),
    "BurnishedBronze": ("T_C7_Brushed.png", "", 0),
    "Moss": (snow_inn + "/T_PG_Plaster.png", "", 0),
}
images = {}


def load_map(name, normal=False):
    if name not in images:
        path = (project / name) if name.startswith("Assets/") else (texture_dir / name)
        image = bpy.data.images.load(str(path), check_existing=True)
        if normal:
            image.colorspace_settings.name = "Non-Color"
        image.pack()
        images[name] = image
    return images[name]


def material(name, specification):
    color, metal, roughness, emission = specification
    rgb = tuple(linear(int(color[i:i + 2], 16) / 255) for i in (0, 2, 4))
    result = bpy.data.materials.new("M_C7_" + name)
    result.diffuse_color = (*rgb, 1)
    shader = next(n for n in result.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = (*rgb, 1)
    shader.inputs["Metallic"].default_value = metal
    shader.inputs["Roughness"].default_value = roughness
    shader.inputs["Emission Color"].default_value = (*rgb, 1)
    shader.inputs["Emission Strength"].default_value = emission
    if name in surface_maps:
        base_name, normal_name, strength = surface_maps[name]
        tree = result.node_tree
        base = tree.nodes.new("ShaderNodeTexImage")
        base.location = (-620, 80)
        base.image = load_map(base_name)
        multiply = tree.nodes.new("ShaderNodeMixRGB")
        multiply.location = (-345, 80)
        multiply.blend_type = "MULTIPLY"
        multiply.inputs[0].default_value = 1
        multiply.inputs[1].default_value = (*rgb, 1)
        tree.links.new(base.outputs["Color"], multiply.inputs[2])
        tree.links.new(multiply.outputs[0], shader.inputs["Base Color"])
        if normal_name:
            texture = tree.nodes.new("ShaderNodeTexImage")
            texture.location = (-620, -180)
            texture.image = load_map(normal_name, normal=True)
            normal = tree.nodes.new("ShaderNodeNormalMap")
            normal.location = (-345, -180)
            normal.inputs["Strength"].default_value = strength
            tree.links.new(texture.outputs["Color"], normal.inputs["Color"])
            tree.links.new(normal.outputs["Normal"], shader.inputs["Normal"])
        if normal_name and base_name.startswith(boullee):
            tree.links.new(base.outputs["Alpha"], shader.inputs["Roughness"])
    if name in {"PetrolVelvet", "Brocade"}:
        shader.inputs["Sheen Weight"].default_value = .23
    return result


materials = {name: material(name, spec) for name, spec in palette.items()}
batches = {}


def batch(area, part, finish):
    key = (area.name[:2], part, finish)
    if key not in batches:
        batches[key] = (area, bmesh.new())
    return batches[key][1]


def block(area, part, finish, center, size, bevel=0, rotation=None, segments=1):
    mesh = batch(area, part, finish)
    verts = bmesh.ops.create_cube(mesh, size=1)["verts"]
    edges = set(edge for vert in verts for edge in vert.link_edges)
    transform = Matrix.Diagonal((*size, 1))
    if rotation is not None:
        transform = rotation @ transform
    bmesh.ops.transform(mesh, matrix=Matrix.Translation(Vector(center)) @ transform, verts=verts)
    if bevel:
        bmesh.ops.bevel(mesh, geom=list(edges), offset=bevel, segments=segments, affect="EDGES")


def beam(area, part, finish, a, b, width, depth, bevel=0):
    start, end = Vector(a), Vector(b)
    delta = end - start
    rot = delta.to_track_quat("Y", "Z").to_matrix().to_4x4()
    block(area, part, finish, (start + end) / 2, (width, delta.length, depth), bevel, rot)


def prism(area, part, finish, points, offset):
    mesh = batch(area, part, finish)
    lower = [mesh.verts.new(p) for p in points]
    upper = [mesh.verts.new(Vector(p) + Vector(offset)) for p in points]
    mesh.faces.new(lower[::-1])
    mesh.faces.new(upper)
    for i, j in zip(range(-1, len(points) - 1), range(len(points))):
        mesh.faces.new((lower[i], lower[j], upper[j], upper[i]))


def solid(area, part, finish, center, size):
    block(area, part, finish, center, size)
    block(physics, area.name[:2] + "_" + part, "Graphite", center, size)


def slab(area, part, finish, x1, x2, y1, y2, z, thickness=.24):
    solid(area, part, finish, ((x1 + x2) / 2, (y1 + y2) / 2, z - thickness / 2),
          (x2 - x1, y2 - y1, thickness))


def wall(area, part, finish, axis, fixed, lo, hi, z, top, doors=(), thick=.30):
    def segment(left, right, bottom, ceiling):
        center = ((left + right) / 2, fixed, (bottom + ceiling) / 2)
        size = (right - left, thick, ceiling - bottom)
        if axis == "x":
            center = (center[1], center[0], center[2])
            size = (size[1], size[0], size[2])
        solid(area, part, finish, center, size)

    start = lo
    for left, right, sill, head in sorted(doors):
        segment(start, left, z, top)
        if sill > z:
            segment(left, right, z, sill)
        segment(left, right, head, top)
        start = right
    segment(start, hi, z, top)


def portal(area, part, center, y, width, bottom, height, finish="Bronze"):
    for sign in (-1, 1):
        block(area, part, finish, (center + sign * (width / 2 + .122), y, bottom + height / 2 - .018),
              (.22, .42, height + .08), .024)
    block(area, part, finish, (center, y, bottom + height + .06), (width + .36, .42, .19), .023)
    block(area, part + "Light", "Opal", (center, y - .211, bottom + height + .045),
          (width * .62, .027, .039), .009)


def guard(area, part, start, end, z):
    a, b = Vector((*start, z)), Vector((*end, z))
    for finish, h, w, d in (("Bronze", 1.07, .10, .10), ("Graphite", .26, .08, .10)):
        beam(area, part, finish, a + Vector((0, 0, h)), b + Vector((0, 0, h)), w, d, .016)
    count = math.ceil((b - a).length / .31)
    for index in range(count):
        p = a.lerp(b, (index + .5) / count)
        block(area, part, "OxidizedCopper", p + Vector((0, 0, .53)), (.053, .053, 1.12), .010)
    beam(physics, area.name[:2] + "_" + part, "Graphite",
         a + Vector((0, 0, .54)), b + Vector((0, 0, .54)), .14, 1.10)


def stairs(area, part, x1, x2, y1, y2, z1, z2, count):
    run = (y2 - y1) / count
    rise = (z2 - z1) / count
    for i in range(count):
        y = y1 + i * run
        z = z1 + (i + 1) * rise
        block(area, part, "Limestone", ((x1 + x2) / 2, y + run / 2, z - .104),
              (x2 - x1, run, .208))
        block(area, part + "Nosings", "Bronze", ((x1 + x2) / 2, y + .024, z + .007),
              (x2 - x1 - .028, .042, .026), .006)
    prism(physics, area.name[:2] + "_" + part, "Graphite",
          [(x1, y1, z1), (x2, y1, z1), (x2, y2, z2), (x1, y2, z2)], (0, 0, -.20))
    for x in (x1 + .06, x2 - .06):
        beam(area, part + "Guard", "Bronze", (x, y1, z1 + 1.03), (x, y2, z2 + 1.03),
             .10, .10, .012)
        for i in range(0, count + 1, 2):
            y = y1 + i * run
            z = z1 + i * rise
            block(area, part + "Guard", "OxidizedCopper", (x, y, z + .53), (.067, .067, 1.05), .010)
        beam(physics, area.name[:2] + "_" + part + "Guard", "Graphite",
             (x, y1, z1 + .51), (x, y2, z2 + .51), .13, 1.05)


fixtures = []


def light(name, p, energy, color, size=3, target=None, engine_range=9):
    kind = "AREA" if target else "POINT"
    data = bpy.data.lights.new(name, kind)
    data.energy = energy
    data.color = color
    if target:
        data.shape = "DISK"
        data.size = size
    else:
        data.shadow_soft_size = size
        fixtures.append({"name": name, "position": p, "color": color,
                         "intensity": round(energy / 165, 2), "range": engine_range})
    obj = bpy.data.objects.new(name, data)
    preview.objects.link(obj)
    obj.location = p
    if target:
        obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z", "Y").to_euler()


def blade(area, part, x, y, z, axis="y", height=1.05, cool=False):
    trim = (.26, .18, height + .18)
    lamp = (.11, .12, height)
    if axis == "x":
        trim = trim[1], trim[0], trim[2]
        lamp = lamp[1], lamp[0], lamp[2]
    block(area, part, "Bronze", (x, y, z), trim, .036)
    if axis == "x":
        x -= math.copysign(.121, x)
    else:
        y -= .121
    block(area, part, "BlueGlass" if cool else "Opal", (x, y, z), lamp, .038)


# An external apron, stepped facade and a low vestibule establish a distinct street silhouette.
slab(entry, "Apron", "AshTerrazzo", -8, 8, -5.0, 0, 0)
slab(entry, "VestibuleFloor", "AshTerrazzo", -6.2, 6.2, 0, 9, 0)
wall(entry, "Facade", "Limestone", "y", .15, -6.2, 6.2, 0, 6.8,
     [(-2.35, 2.35, 0, 3.55)], thick=.55)
portal(entry, "EntryFrame", 0, .13, 4.7, 0, 3.54)
for x in (-6.04, 6.04):
    wall(entry, "LobbySides", "Graphite", "x", x, .43, 8.84, 0, 4.8)
slab(entry, "VestibuleRoof", "Graphite", -6.4, 6.4, -.57, 9.03, 4.96, .36)
for sign in (-1, 1):
    for i in range(5):
        x = sign * (2.83 + i * .67)
        block(entry, "StreetPilasters", "Chalk", (x, -.22, 2.90), (.41, .57, 5.84 - i * .25), .05)
        blade(entry, "MarqueeLamps", x, -.58, 3.75 - i * .27, height=1.7)
    block(entry, "MarqueeCap", "OxidizedCopper", (sign * 4.26, -.71, 4.97),
          (3.77, .54, .27), .045)
    for y in (2.0, 4.6, 7.2):
        blade(entry, "VestibuleLamps", sign * 5.82, y, 2.6, "x")
        light("Vestibule", (sign * 4.9, y, 2.83), 175, (1, .76, .50), .33, engine_range=7)
for i in range(3):
    block(entry, "MarqueeCrown", "Graphite", (0, .04, 5.44 + i * .55),
          (5.2 - .9 * i, .83, .58), .052)
    block(entry, "MarqueeCrown", "Bronze", (0, -.40, 5.68 + i * .55),
          (4.9 - .9 * i, .14, .081), .018)
for x in (-1.78, 1.78):
    block(entry, "VestibuleInlay", "BurnishedBronze", (x, 4.48, .006), (.045, 8.8, .012))

# Atrium and mezzanine: broad central view, two lateral rises and a bridge under a lantern.
slab(foyer, "AtriumFloor", "AshTerrazzo", -10.2, 10.2, 9, 21, 0)
wall(foyer, "AtriumFront", "Graphite", "y", 9.02, -10.20, 10.20, 0, 9.85,
     [(-2.28, 2.28, 0, 3.55)])
portal(foyer, "VestibulePortal", 0, 9.02, 4.56, 0, 3.53)
for sign in (-1, 1):
    wall(foyer, "AtriumSides", "Limestone", "x", sign * 10.05, 9.19, 20.84, 0, 9.72)
    xa, xb = sorted((sign * 5.85, sign * 8.65))
    stairs(foyer, "AtriumStair" + str(sign), xa, xb, 11.15, 17.75, 0, 3, 18)
    xa, xb = sorted((sign * 4.72, sign * 9.89))
    slab(foyer, "AtriumLanding", "BlackOak", xa, xb, 17.75, 21.00, 3)
    for lo, hi in ((4.72, 5.82), (8.68, 9.85)):
        guard(foyer, "LandingRail", (sign * lo, 17.81), (sign * hi, 17.81), 3)
    guard(foyer, "LandingRail", (sign * 4.75, 17.81), (sign * 4.75, 18.96), 3)
    for y in (10.33, 13.33, 16.33, 19.33):
        block(foyer, "AtriumPiers", "Graphite", (sign * 9.64, y, 4.61), (.71, .50, 9.22), .062)
        for dy in (-.16, 0, .16):
            block(foyer, "PierFlutes", "Bronze", (sign * 9.25, y + dy, 4.61), (.11, .046, 8.70), .012)
        blade(foyer, "AtriumSconces", sign * 9.24, y, 3.36, "x", 1.4)
        light("AtriumSide", (sign * 8.83, y, 4.80), 420, (1, .73, .48), .38, engine_range=10)
    for y in (11.83, 14.83, 17.83):
        block(foyer, "LanternClerestory", "OxidizedCopper", (sign * 9.80, y, 7.98),
              (.28, 2.42, 2.18), .042)
        for dy in (-.68, -.34, 0, .34, .68):
            block(foyer, "LanternClerestory", "BlueGlass", (sign * 9.63, y + dy, 8.02),
                  (.09, .22, 1.85), .024)
    for angle in (-1, 1):
        for j in range(3):
            beam(foyer, "TerrazzoInlay", "Bronze",
                 (sign * (1.0 + j * .32), 10.2, .007),
                 (sign * (1.0 + j * .32 + (2.85 if angle == 1 else 0)), 15.08 if angle == 1 else 12.02, .007),
                 .030, .013)
slab(foyer, "AtriumBridge", "BlackOak", -4.72, 4.72, 18.99, 20.86, 3)
for y in (19.03, 20.80):
    guard(foyer, "AtriumBridgeRail", (-4.69, y), (4.69, y), 3)
# The registration counter occupies a side bay clear of both stairs.
solid(foyer, "AttendantDesk", "BlackOak", (-3.88, 11.04, .54), (2.12, .74, 1.08))
block(foyer, "AttendantDesk", "Limestone", (-3.88, 11.04, 1.11), (2.24, .86, .083), .026)
for x in (-4.59, -4.22, -3.85, -3.48, -3.11):
    block(foyer, "AttendantDesk", "Bronze", (x, 10.65, .53), (.09, .075, .94), .012)
slab(foyer, "AtriumOuterRoof", "Graphite", -10.35, 10.35, 8.95, 21.02, 10.23, .48)
for j in range(5):
    y = 10.36 + 2.14 * j
    for sign in (-1, 1):
        beam(foyer, "LanternRibs", "Chalk", (sign * 9.97, y, 8.87), (sign * 3.18, y, 9.69), .26, .34, .026)
    block(foyer, "LanternRibs", "Bronze", (0, y, 9.61), (6.39, .28, .23), .035)
for x in (-2.58, -1.55, -.52, .52, 1.55, 2.58):
    block(foyer, "LanternCrown", "BlueGlass", (x, 15.06, 9.67), (.64, 10.12, .18), .044)
light("AtriumSky", (0, 14.1, 9.15), 3200, (.55, .84, 1), 5, target=(0, 15.7, 1))
light("Lantern", (0, 15.2, 7.9), 710, (.66, .87, 1), 1.03, engine_range=14)
light("AtriumBridge", (0, 18.5, 5.18), 410, (1, .76, .54), .68, engine_range=10)

# A custom copper-and-glass relief gives the atrium its own architectural landmark.
block(foyer, "LanternReliefBackplate", "Graphite", (0, 20.80, 7.24), (9.15, .28, 3.24), .11)
for index in range(-9, 10):
    x = index * .454
    end = 8.58 - .10 * abs(index)
    beam(foyer, "LanternReliefRays", "Bronze",
         (x * .55, 20.61, 5.76 + .065 * abs(index)), (x, 20.61, end), .075, .15, .019)
    block(foyer, "LanternReliefGlass", "BlueGlass", (x, 20.63, end), (.14, .23, .39), .030)
for sign in (-1, 1):
    for offset in (0, .17, .37):
        block(foyer, "LanternReliefBorder", "Bronze", (sign * (4.49 + offset), 20.78, 7.23),
              (.072, .19, 3.08 - offset), .017)
    for x in (5.94, 8.58):
        blade(foyer, "HousePortalSconce", sign * x, 20.74, 6.33, height=1.10)
light("CopperReliefWash", (0, 18.97, 7.69), 460, (.76, .89, 1), .96, engine_range=7)

# Auditorium shell and thresholds. The seating bowl has a wide axial aisle and crossovers.
slab(house, "AuditoriumFloor", "Graphite", -11.1, 11.1, 21, 44.4, 0)
wall(house, "HouseRear", "Limestone", "y", 21.0, -11.10, 11.10, 0, 10.28,
     [(-8.65, -5.95, 2.73, 5.36), (-2.28, 2.28, 0, 2.69), (5.95, 8.65, 2.73, 5.36)])
for x, width, z, h in ((0, 4.56, 0, 2.67), (-7.30, 2.7, 3, 2.34), (7.30, 2.7, 3, 2.34)):
    portal(house, "HouseThreshold", x, 21, width, z, h)
for sign in (-1, 1):
    wall(house, "HouseSides", "Midnight", "x", sign * 10.95, 21.16, 44.42, 0, 10.28)
    for index in range(9):
        y = 23.02 + 2.37 * index
        block(house, "AcousticBlades", "Graphite", (sign * 10.73, y, 4.86),
              (.19, 2.15, 9.66), .052)
        for offset in (-.75, -.50, -.25, 0, .25, .50, .75):
            block(house, "AcousticFlutes", "OxidizedCopper", (sign * 10.61, y + offset, 4.9),
                  (.13, .052, 9.42), .010)
        for z in (1.85, 4.76, 7.72):
            blade(house, "AuditoriumLights", sign * 10.51, y, z, "x", .67)
        if index % 2 == 0:
            light("GalleryLight", (sign * 8.22, y, 4.78), 325, (1, .67, .38), .45, engine_range=8)
            light("HouseWall", (sign * 9.12, y, 2), 180, (1, .68, .48), .4, engine_range=7)
    for x in (1.5, 8.88):
        block(house, "AuditoriumInlay", "Bronze", (sign * x, 32.27, .007),
              (.043, 21.70, .014))
    for row in range(10):
        y = 25.18 + row * 1.50
        for i in range(7):
            x = sign * (2.07 + i * .84)
            block(house, "SeatPedestals", "Graphite", (x, y - .035, .245), (.51, .54, .49), .048)
            block(house, "SeatCushions", "PetrolVelvet", (x, y + .018, .51), (.71, .65, .22), .064, segments=2)
            tilt = Matrix.Rotation(math.radians(-11), 4, "X")
            block(house, "SeatCushions", "PetrolVelvet", (x, y - .32, .80), (.69, .21, .78), .071, tilt, segments=2)
            block(house, "SeatHousings", "BlackOak", (x, y - .44, .81), (.62, .089, .59), .033, tilt, segments=2)
            block(house, "SeatArmrests", "Bronze", (x + sign * .404, y - .014, .65), (.09, .61, .09), .023)
            block(house, "SeatPedestals", "Graphite", (x + sign * .404, y - .11, .34),
                  (.072, .20, .65), .018)
        block(physics, "03_SeatBanks", "Graphite", (sign * 4.63, y - .03, .50), (5.83, .73, 1.0))
slab(house, "HouseRoof", "Graphite", -11.2, 11.2, 21.04, 44.42, 10.47, .31)
for y in (23.15, 26.22, 29.29, 32.36, 35.43, 38.50, 41.57):
    for sign in (-1, 1):
        beam(house, "CeilingFanRibs", "Limestone", (sign * 10.85, y + .87, 8.80),
             (sign * 3.55, y, 10.10), .29, .44, .030)
        beam(house, "CeilingFanLights", "Opal", (sign * 9.95, y + .76, 8.83),
             (sign * 3.66, y + .04, 9.94), .09, .12, .021)
    block(house, "CeilingTie", "Bronze", (0, y, 10.09), (7.12, .31, .21), .029)
for i in range(9):
    y = 30.47 + (i - 4) * .30
    w = 1.9 + (4 - abs(i - 4)) * .46
    z = 8.67 + abs(i - 4) * .14
    block(house, "PendantBlades", "Bronze", (0, y, z), (w, .23, .15), .05)
    block(house, "PendantBlades", "Opal", (0, y, z - .078), (w - .16, .14, .085), .031)
    for sign in (-1, 1):
        block(house, "PendantHangers", "Graphite", (sign * w * .33, y, (z + 10.16) / 2),
              (.035, .035, 10.16 - z), .007)
light("HousePendant", (0, 30.36, 8.49), 1400, (1, .72, .43), 1.1, engine_range=14)
for y in (24.1, 35.7, 40.4):
    light("HouseSoftFill", (0, y, 8.4), 550, (1, .74, .53), 1.05, engine_range=13)

# The lower gallery has a rear crossover. Outer stairs lead to a narrower upper loop.
for sign in (-1, 1):
    inner, outer = sorted((sign * 7.57, sign * 10.79))
    slab(boxes, "LowerGallery", "BlackOak", inner, outer, 21.15, 34.53, 3)
    inner, outer = sorted((sign * 7.57, sign * 8.99))
    slab(boxes, "LowerGallery", "BlackOak", inner, outer, 34.53, 39.80, 3)
    slab(boxes, "LowerHallThreshold", "BlackOak", *sorted((sign * 5.95, sign * 8.65)),
         21.00, 21.15, 3)
    guard(boxes, "LowerGalleryRail", (sign * 7.60, 24.08), (sign * 7.60, 39.73), 3)
    guard(boxes, "LowerGalleryRail", (sign * 7.62, 39.73), (sign * 8.99, 39.73), 3)
    guard(boxes, "LowerPartitionRail", (sign * 8.93, 34.87), (sign * 8.93, 39.73), 3)
    inner, outer = sorted((sign * 9.02, sign * 10.77))
    stairs(boxes, "UpperStair" + str(sign), inner, outer, 34.53, 41.16, 3, 6, 18)
    slab(boxes, "UpperTurn", "BlackOak", *sorted((sign * 7.24, sign * 10.79)), 41.16, 42.80, 6)
    guard(boxes, "UpperTurnRail", (sign * 7.28, 42.74), (sign * 10.77, 42.74), 6)
    guard(boxes, "UpperCrownRail", (sign * 8.90, 24.1), (sign * 8.90, 40.91), 6)
    inner, outer = sorted((sign * 7.24, sign * 8.93))
    slab(boxes, "UpperGallery", "BlackOak", inner, outer, 22.42, 41.16, 6)
    guard(boxes, "UpperGalleryRail", (sign * 7.28, 24.08), (sign * 7.28, 42.74), 6)
    for z, x in ((3, 7.52), (6, 7.19)):
        block(boxes, "GalleryFascias", "OxidizedCopper", (sign * x, (24.08 + (39.8 if z == 3 else 42.80)) / 2, z - .20),
              (.25, (39.8 if z == 3 else 42.80) - 24.13, .38), .038)
        for j in range(7):
            y = 25.08 + j * 2.19
            block(boxes, "GalleryPiers", "Bronze", (sign * (x + .12), y, z + 1.67), (.22, .19, 3.24), .026)
            beam(boxes, "GalleryPierBrackets", "Bronze", (sign * x, y, z + 2.3),
                 (sign * (x + .84), y, z + 2.98), .11, .13, .022)
    for y in (26.24, 28.97, 31.60):
        block(boxes, "BoxBenches", "PetrolVelvet", (sign * 10.25, y, 3.34),
              (.73, 1.41, .69), .077)
        block(physics, "04_BoxBenches", "Graphite", (sign * 10.25, y, 3.33), (.70, 1.37, .68))
for sign in (-1, 1):
    slab(boxes, "LowerDoorApproach", "BlackOak", *sorted((sign * 5.95, sign * 7.57)), 21.15, 22.42, 3)
slab(boxes, "LowerCrossover", "BlackOak", -7.57, 7.57, 22.42, 24.15, 3)
slab(boxes, "UpperCrossover", "BlackOak", -7.24, 7.24, 22.42, 24.15, 6)
for z, x in ((3, 7.55), (6, 7.22)):
    for y in (22.46, 24.10):
        if z == 3 and y < 23:
            guard(boxes, "CrossoverRail", (-5.97, y), (5.97, y), z)
            for side in (-1, 1):
                guard(boxes, "GalleryApproachRail", (side * 5.97, y), (side * 5.97, 21.18), z)
        else:
            guard(boxes, "CrossoverRail", (-x, y), (x, y), z)

# Stage, asymmetric scenic portals and backstage doors. Both wings are accessible.
slab(stage, "StageDeck", "BlackOak", -11.1, 11.1, 44.4, 51.84, .72, .72)
for sign in (-1, 1):
    x1, x2 = sorted((sign * 8.71, sign * 10.74))
    stairs(stage, "StageAccess" + str(sign), x1, x2, 40.80, 44.4, 0, .72, 6)
    wall(stage, "FlyTowerSides", "StageCobalt", "x", sign * 10.95, 44.43, 51.70, .72, 11.78)
    for n in range(4):
        x = sign * (8.07 - .32 * n)
        y = 44.64 + n * .22
        top = 7.45 + n * .42
        block(stage, "Proscenium", "Bronze", (x, y, (.72 + top) / 2), (.33, .54, top - .72), .047)
        beam(stage, "ProsceniumChevrons", "Bronze", (x, y, top),
             (sign * (abs(x) - 1.36), y, top + 1.23), .34, .48, .048)
        beam(stage, "ProsceniumLamps", "Opal", (x - sign * .13, y - .29, 1.19),
             (x - sign * .13, y - .29, top - .14), .054, .055, .014)
        if sign == 1:
            block(stage, "StageValance", "OxidizedCopper", (0, y, top + 1.23),
                  (2 * (abs(x) - 1.36) + .21, .50, .30), .041)
    block(physics, "05_WingCurtains", "Graphite", (sign * 6.83, 46.10, 3.8), (2.18, .44, 6.25))
    blade(stage, "WingLamps", sign * 10.74, 48.40, 2.73, "x")
    light("StageWing", (sign * 9.91, 48.34, 3.39), 370, (1, .74, .48), .43, engine_range=8)
for i, width in enumerate((6.32, 5.11, 3.95, 2.76)):
    y = 47.82 + i * .81
    center = -.89 + .57 * i
    top = 4.97 - .51 * i
    for j in (-1, 1):
        x = center + j * width / 2
        solid(stage, "ScenicFrames", "StageCobalt", (x, y, .72 + top / 2), (.41, .39, top))
        beam(stage, "ScenicEdge", "BlueGlass", (x - .14, y - .211, 1.1),
             (x - .14, y - .211, .61 + top), .058, .05, .013)
    solid(stage, "ScenicFrames", "StageCobalt", (center, y, .72 + top), (width + .42, .44, .39))
solid(stage, "Cyclorama", "Midnight", (0, 50.95, 4.53), (12.1, .27, 7.62))
slab(stage, "FlyTowerRoof", "Graphite", -11.22, 11.22, 44.42, 51.85, 12.10, .34)
light("BlueStage", (0, 45.67, 7.14), 1700, (.41, .68, 1), .91, engine_range=12)
light("Footlights", (0, 43.89, 1.34), 310, (1, .64, .41), .34, engine_range=8)
light("StageBacklight", (1.97, 50.24, 4.04), 590, (.35, .67, 1), .57, engine_range=9)
light("StageSoftbox", (2.4, 43.2, 6.97), 2100, (.42, .62, 1), 4.8, target=(0, 49, 3))

slab(service, "ServiceCrossing", "AshTerrazzo", -11.1, 11.1, 51.84, 56.55, .72)
slab(service, "WorkshopDeck", "AshTerrazzo", -10.5, -.18, 56.55, 61.70, .72)
slab(service, "DressingDeck", "BlackOak", .18, 10.5, 56.55, 61.70, .72)
wall(service, "FlyTowerBack", "Graphite", "y", 51.84, -11.10, 11.10, .72, 11.80,
     [(-9.62, -7.27, .72, 3.15), (7.27, 9.62, .72, 3.15)])
wall(service, "BackstageDoors", "Graphite", "y", 56.55, -11.10, 11.10, .72, 4.90,
     [(-7.3, -4.8, .72, 3.10), (4.8, 7.3, .72, 3.10)])
wall(service, "DressingPartition", "Moss", "x", 0, 56.70, 61.56, .72, 4.90, thick=.36)
wall(service, "BackWall", "Limestone", "y", 61.56, -10.5, 10.5, .72, 4.90)
for sign in (-1, 1):
    wall(service, "ServiceEnds", "Graphite", "x", sign * 10.95, 52.0, 56.40, .72, 4.90)
    wall(service, "DressingShell", "Moss", "x", sign * 10.35, 56.70, 61.41, .72, 4.90)
    portal(service, "WingExit", 8.445 * sign, 51.84, 2.35, .72, 2.43)
    portal(service, "ServicePortal", 6.05 * sign, 56.55, 2.50, .72, 2.37)
    light("WingCrossing", (sign * 6.7, 54.1, 3.35), 330, (1, .74, .47), .57, engine_range=10)
    light("DressingWorkroom", (sign * 5.78, 59.15, 3.7), 315, (1, .84, .61), .42, engine_range=9)
    if sign < 0:
        for x in (2.4, 4.28, 6.16, 8.04):
            blade(service, "DressingLights", sign * x, 61.37, 3.25, height=.72)
    for x in (2.97, 4.85, 6.73, 8.61):
        solid(service, "DressingCounter", "BlackOak", (sign * x, 60.92, 1.25), (1.85, .86, 1.06))
        block(service, "DressingMirror", "OxidizedCopper", (sign * x, 61.35, 2.73),
              (1.49, .15, 1.36), .068)
light("ServiceCenter", (0, 54.3, 3.46), 290, (.73, .83, 1), .52, engine_range=11)
slab(service, "ServiceRoof", "Graphite", -11.14, 11.14, 51.85, 56.68, 5.12, .29)
slab(service, "DressingRoof", "Graphite", -10.54, 10.54, 56.68, 61.7, 5.12, .29)


def round_hardware(area, part, finish, center, radius, depth, axis="z", sides=12):
    mesh = batch(area, part, finish)
    vertices = bmesh.ops.create_cone(mesh, cap_ends=True, cap_tris=False, segments=sides,
                                    radius1=radius, radius2=radius, depth=depth)["verts"]
    rotation = {"x": Matrix.Rotation(math.pi / 2, 4, "Y"),
                "y": Matrix.Rotation(math.pi / 2, 4, "X"),
                "z": Matrix.Identity(4)}[axis]
    bmesh.ops.transform(mesh, matrix=Matrix.Translation(Vector(center)) @ rotation, verts=vertices)


def inlay_ring(area, part, finish, center, rx, ry, width, z, segments=72):
    mesh = batch(area, part, finish)
    loops = []
    for h, outer in ((z - .018, False), (z - .018, True), (z + .012, False), (z + .012, True)):
        a, b = (rx, ry) if outer else (rx - width, ry - width)
        loops.append([mesh.verts.new((center[0] + a * math.cos(math.tau * i / segments),
                                     center[1] + b * math.sin(math.tau * i / segments), h))
                      for i in range(segments)])
    for i in range(segments):
        j = (i + 1) % segments
        for a, b in ((0, 1), (1, 3), (3, 2), (2, 0)):
            mesh.faces.new((loops[a][i], loops[a][j], loops[b][j], loops[b][i]))


def wall_panels():
    # Three facing depths make the stone joints, wainscot and bronze recesses readable under grazing light.
    for sign in (-1, 1):
        for x, width in ((3.96, 2.92), (9.39, 1.21)):
            x *= sign
            block(foyer, "AtriumFacing", "PaleStone", (x, 20.73, 1.31), (width, .37, 2.62), .045)
            block(foyer, "AtriumFacing", "Travertine", (x, 20.515, 1.33),
                  (width - .30, .091, 2.06), .032)
            block(foyer, "WainscotCap", "Chalk", (x, 20.54, 2.65), (width + .08, .34, .12), .028)
            block(foyer, "WainscotCap", "Graphite", (x, 20.53, .18), (width + .04, .31, .22), .038)
            for dx in (-width / 2 + .24, width / 2 - .24):
                block(foyer, "WainscotInlay", "Bronze", (x + dx, 20.455, 1.32), (.034, .055, 1.73), .010)
        for x in (5.88, 8.71):
            block(foyer, "FoyerUpperPilaster", "Travertine", (sign * x, 20.72, 6.32),
                  (.21, .38, 2.42), .018)
            block(foyer, "FoyerUpperPilaster", "Chalk", (sign * x, 20.63, 7.56),
                  (.32, .47, .14), .024)
        for y in (11.83, 14.83, 17.83):
            block(foyer, "ClerestorySill", "Chalk", (sign * 9.66, y, 6.88), (.80, 2.60, .21), .046)
            block(foyer, "ClerestoryCornice", "Travertine", (sign * 9.76, y, 9.1), (.55, 2.56, .23), .045)
            for j in (-1.04, -.51, .51, 1.04):
                block(foyer, "ClerestoryMullions", "Bronze", (sign * 9.48, y + j, 7.99),
                      (.25, .064, 2.12), .011)
            for z in (7.51, 8.63):
                block(foyer, "ClerestoryMullions", "Graphite", (sign * 9.53, y, z),
                      (.19, 2.23, .066), .011)
        for y in (10.33, 13.33, 16.33, 19.33):
            for z in (.22, 3.14, 8.80):
                block(foyer, "AtriumPierBases", "PaleStone", (sign * 9.57, y, z),
                      (.95, .77, .31), .041)
            for z in (4.16, 8.99):
                block(foyer, "AtriumPierCollars", "Bronze", (sign * 9.58, y, z),
                      (.97, .76, .15), .031)
        for x in (2.98, 5.13):
            block(entry, "FacadePlinth", "PaleStone", (sign * x, -.37, .44),
                  (1.67, .80, .87), .059)
        for y in (1.9, 4.56, 7.20):
            block(entry, "VestibuleOakPanels", "BlackOak", (sign * 5.84, y, 1.08),
                  (.28, 2.41, 2.14), .043)
            for dy in (-.83, -.41, 0, .41, .83):
                block(entry, "VestibuleOakPanels", "Cedar", (sign * 5.685, y + dy, 1.08),
                      (.23, .22, 1.76), .025)
        for y, x in ((11.0, 10.13), (16.8, 10.13), (22.8, 11.06), (27.1, 11.06),
                     (31.4, 11.06), (35.7, 11.06), (40.0, 11.06), (47.0, 11.04)):
            area = foyer if y < 21 else house if y < 44.4 else stage
            block(area, "StreetButtresses", "PaleStone", (sign * x, y, 4.19),
                  (.28, 1.06, 8.37), .06)
            block(area, "StreetButtressCaps", "Chalk", (sign * (x - .01), y, 8.40),
                  (.29, 1.23, .25), .048)
    for i, (z, width, depth) in enumerate(((9.39, 19.36, .29), (9.11, 18.86, .58),
                                           (8.98, 18.40, .48))):
        block(foyer, "AtriumEntablature", "Chalk" if i != 1 else "PaleStone",
              (0, 20.735, z), (width, depth, .16), .044)
    for z, w, d in ((4.07, 5.12, .57), (4.23, 5.34, .45), (4.39, 5.47, .58)):
        block(entry, "FacadeLintelCourses", "PaleStone", (0, -.30, z), (w, d, .12), .028)
    for z in (.14, 2.27):
        block(entry, "VestibuleWainscot", "Bronze", (5.72, 4.54, z),
              (.33, 7.81, .09), .014)
        block(entry, "VestibuleWainscot", "Bronze", (-5.72, 4.54, z),
              (.33, 7.81, .09), .014)


def floor_dressing():
    # Solid architectural joints. Bronze strips lie below the top of the bevelled walking finish.
    for i in range(12):
        for j in range(8):
            x = -9.35 + i * 1.70
            y = 9.76 + j * 1.49
            finish = ("Travertine", "Chalk", "Limestone", "Travertine")[(i * 17 + j * 23 + i * j) % 4]
            block(foyer, "AtriumPaving", finish, (x, y, .008), (1.676, 1.458, .041), .013)
    for rx, ry, w, finish in ((2.37, 2.05, .088, "Bronze"), (2.13, 1.81, .035, "Graphite"),
                              (1.96, 1.65, .052, "Bronze"), (1.24, .95, .040, "Graphite")):
        inlay_ring(foyer, "AtriumFloorRings", finish, (0, 15.04), rx, ry, w, .041)
    for i in range(9):
        dy = (i - 4) * .278
        w = .85 + .21 * (4 - abs(i - 4))
        block(foyer, "AtriumFloorMark", "OxidizedCopper", (0, 15.04 + dy, .042),
              (w, .065, .034), .012)
    for x in (-1.47, 1.47):
        block(house, "RunnerSeam", "Bronze", (x, 32.13, .023), (.067, 21.62, .023), .008)
    block(house, "HouseRunner", "Brocade", (0, 32.13, .009), (2.87, 21.62, .037), .013)
    for j in range(42):
        y = 44.51 + (j + .5) * .174
        start = -10.98
        seams = (-7.11, -3.27, .93, 4.52, 8.4) if j % 2 == 0 else (-8.65, -5.05, -1.3, 2.52, 6.63)
        for end in (*seams, 10.98):
            finish = "Cedar" if (j + int(end + 20)) % 6 == 0 else "BlackOak"
            block(stage, "StageBoards", finish, ((start + end) / 2, y, .721),
                  (end - start - .006, .166, .028), .004)
            start = end


def curtain(area, part, x1, x2, base_y, z1, z2, folds, sign):
    across = 64
    down = 12
    mesh = batch(area, part, "Brocade")
    verts = {}
    for face in (0, 1):
        for row in range(down + 1):
            v = row / down
            for i in range(across + 1):
                u = i / across
                phase = math.tau * folds * u
                z = z1 + (z2 - z1) * v + (1 - v) ** 4 * (.030 * math.cos(phase) + .061)
                x = x1 + (x2 - x1) * u + sign * math.sin(math.pi * v) * (.23 + .22 * u)
                wave = .098 * math.sin(phase + .42 * math.sin(3.2 * v)) + .026 * math.sin(phase * 2)
                y = base_y + wave * (.76 + .36 * math.sin(math.pi * v)) + .16 * math.sin(math.pi * v) + face * .052
                verts[face, row, i] = mesh.verts.new((x, y, z))
        for row in range(down):
            for i in range(across):
                mesh.faces.new(tuple(verts[face, r, j] for r, j in (
                    (row, i), (row, i + 1), (row + 1, i + 1), (row + 1, i))))
    for row in (0, down):
        for i in range(across):
            mesh.faces.new((verts[0, row, i], verts[0, row, i + 1],
                            verts[1, row, i + 1], verts[1, row, i]))
    for i in (0, across):
        for row in range(down):
            mesh.faces.new((verts[0, row, i], verts[0, row + 1, i],
                            verts[1, row + 1, i], verts[1, row, i]))


def theater_dressing():
    for sign in (-1, 1):
        for y in (25.24, 28.23, 31.22, 34.21, 37.20):
            for z in (2.61, 5.67):
                block(boxes, "GalleryFasciaCaps", "Bronze", (sign * (7.42 if z < 4 else 7.08), y, z),
                      (.27, 2.77, .115), .021)
                block(boxes, "FasciaInset", "Graphite", (sign * (7.33 if z < 4 else 6.99), y, z + .095),
                      (.065, 2.65, .18), .015)
                for index in range(11):
                    block(boxes, "FasciaGadroons", "BurnishedBronze",
                          (sign * (7.294 if z < 4 else 6.954), y - 1.20 + .24 * index, z + .092),
                          (.076, .051, .145), .016)
        for z in (3.43, 6.42):
            for y in (25.07, 29.45, 33.83, 38.21):
                x = sign * (7.60 if z < 4 else 7.28)
                block(boxes, "GalleryColumnShoes", "Bronze", (x, y, z), (.34, .33, .23), .039)
        x1, x2 = sorted((sign * 5.79, sign * 7.91))
        curtain(stage, "FlyCurtains", x1, x2, 46.11, .74, 7.84, 12, sign)
        block(stage, "CurtainTracks", "Graphite", (sign * 6.85, 46.22, 7.87),
              (2.20, .29, .10), .019)
        for i in range(9):
            round_hardware(stage, "CurtainTrackRunners", "Bronze",
                           (sign * (5.89 + i * .238), 46.20, 7.83), .049, .091)
        for x in (5.77, 7.96):
            block(stage, "WingDado", "Graphite", (sign * x, 47.21, 1.11), (.23, .72, .80), .022)
    for i in range(8):
        y = 23.47 + 2.58 * i
        for sign in (-1, 1):
            for x in (1.77, 5.07):
                block(house, "CeilingAcousticCoffers", "Graphite", (sign * x, y, 10.06),
                      (3.21, 2.18, .32), .093, segments=2)
                for d in (-.87, 0, .87):
                    block(house, "CofferRebates", "OxidizedCopper", (sign * x + d, y, 9.89),
                          (.069, 1.76, .076), .020)


def casework():
    # Case rails, corner brackets and pull handles are modeled as separate fitted pieces.
    for x, y, w, d, h in ((-9.38, 52.93, 1.02, .68, .61), (-10.03, 53.59, .63, .56, .48),
                             (-8.96, 55.79, 1.21, .66, .68), (-9.07, 59.59, 1.35, .80, .73)):
        solid(service, "FlightCases", "BlackOak", (x, y, .72 + h / 2), (w, d, h))
        for z in (.77, .72 + h - .059):
            block(service, "FlightCaseRails", "Hardware", (x, y, z), (w + .018, d + .027, .088), .021)
        for sign in (-1, 1):
            for face in (-1, 1):
                block(service, "FlightCaseCorners", "Hardware",
                      (x + sign * w * .485, y + face * d * .485, .72 + h * .54),
                      (.095, .101, h * .82), .023)
        block(service, "FlightCaseLatch", "Bronze", (x, y + d / 2, .72 + h * .72),
              (.28, .126, .18), .020)
        round_hardware(service, "FlightCaseLatch", "Hardware", (x, y + d / 2 + .086, .72 + h * .72),
                       .051, .075, "y")
    for x in (2.97, 4.85, 6.73, 8.61):
        block(service, "MirrorFrames", "Bronze", (x, 61.27, 2.74), (1.37, .21, 1.29), .060, segments=2)
        block(service, "MirrorPanes", "Mirror", (x, 61.145, 2.745),
              (1.20, .079, 1.11), .036, segments=2)
        for sign in (-1, 1):
            for z in (2.27, 2.56, 2.86, 3.15):
                round_hardware(service, "MirrorLampSockets", "Bronze", (x + sign * .65, 61.19, z),
                               .064, .112, "y")
                round_hardware(service, "MirrorBulbs", "Opal", (x + sign * .65, 61.11, z),
                               .046, .075, "y")
            block(service, "DressingDrawers", "Cedar", (x + sign * .455, 60.48, 1.23),
                  (.84, .141, .31), .031, segments=2)
            block(service, "DrawerPulls", "Bronze", (x + sign * .455, 60.393, 1.24),
                  (.30, .076, .063), .023)
        for dx in (-.21, .21):
            for dy in (-.18, .18):
                block(service, "VanityStools", "BlackOak", (x + dx, 59.83 + dy, .99),
                      (.084, .085, .55), .020)
        block(service, "VanityStoolSeats", "Leather", (x, 59.83, 1.26),
              (.56, .48, .16), .070, segments=2)
        block(physics, "06_VanityStools", "Graphite", (x, 59.83, 1.03), (.53, .46, .66))
    for x in (-2.93, -1.07):
        for y in (60.65, 61.18):
            block(service, "WorkshopRack", "Cedar", (x, y, 1.88), (.14, .14, 2.33), .022)
    for level, z in enumerate((.94, 1.49, 2.03, 2.62)):
        block(service, "WorkshopRack", "BlackOak", (-2, 60.92, z), (2.01, .69, .13), .022)
        for i in range(3):
            height = .21 + .05 * ((level + i) % 3)
            x = -2.57 + i * .55
            block(service, "WorkshopBoxes", "Leather", (x, 60.89, z + .067 + height / 2),
                  (.49, .47, height), .031)
            block(service, "WorkshopBoxes", "Bronze", (x, 60.64, z + .077 + height / 2),
                  (.21, .055, .10), .011)
    block(physics, "06_WorkshopRack", "Graphite", (-2, 60.92, 1.87), (2, .69, 2.34))


wall_panels()
floor_dressing()
theater_dressing()
casework()

def create_objects():
    for (area_number, part, finish), (area, mesh) in batches.items():
        bmesh.ops.recalc_face_normals(mesh, faces=list(mesh.faces))
        uv = mesh.loops.layers.uv.new("UVMap")
        for face in mesh.faces:
            normal_axis = max(range(3), key=lambda axis: abs(face.normal[axis]))
            u, v = tuple(i for i in range(3) if i != normal_axis)
            for loop in face.loops:
                co = loop.vert.co
                scale = (.5, .5)
                if finish in {"Limestone", "PaleStone"}:
                    scale = (1 / 4.8, 1 / 2.4)
                elif finish == "AshTerrazzo":
                    scale = (.25, .25)
                elif finish in {"Cedar", "BlackOak"}:
                    scale = (1.4, .30) if normal_axis != 2 else (.50, 1.9)
                elif finish in {"PetrolVelvet", "Brocade"}:
                    scale = (1.45, 1.45)
                loop[uv].uv = co[u] * scale[0], co[v] * scale[1]
        name = f"{'COL' if area == physics else 'SM'}_{area_number}_{part}_{finish}"
        data = bpy.data.meshes.new(name)
        mesh.to_mesh(data)
        mesh.free()
        assert not data.validate(verbose=False), name
        data.materials.append(materials[finish])
        data.calc_loop_triangles()
        obj = bpy.data.objects.new(name, data)
        area.objects.link(obj)


def camera(name, position, target, lens=24):
    data = bpy.data.cameras.new(name)
    data.lens = lens
    data.clip_start = .045
    data.clip_end = 150
    obj = bpy.data.objects.new(name, data)
    preview.objects.link(obj)
    obj.location = position
    obj.rotation_euler = (Vector(target) - obj.location).to_track_quat("-Z", "Y").to_euler()
    return obj


create_objects()
cameras = [
    camera("Atrium", (1.12, 9.65, 1.70), (0, 18.8, 3.84), 16),
    camera("Auditorium", (0, 23.21, 1.82), (0, 40.27, 4.69), 19),
    camera("Gallery", (8.03, 26.72, 4.60), (-1.5, 43.80, 4.6), 22),
    camera("Dressing", (6.16, 57.24, 2.37), (5.48, 61.05, 2.34), 22),
    camera("StallsDetail", (2.02, 24.67, 1.84), (6.4, 29.83, 1.62), 34),
    camera("Backstage", (-7.18, 54.27, 2.39), (7.25, 54.96, 2.56), 21),
    camera("Facade", (8.0, -11.5, 4.15), (0, 6.1, 4.3), 27),
]
light("ExteriorSky", (0, -7.5, 14), 4200, (.59, .73, 1), 10, target=(0, 4, 2.8))
light("Canopy", (0, -.68, 4.49), 320, (1, .72, .42), .49, engine_range=8)
world = bpy.data.worlds.new("Opera house blue hour")
scene.world = world
background = next(node for node in world.node_tree.nodes if node.type == "BACKGROUND")
background.inputs[0].default_value = (.15, .21, .31, 1)
background.inputs[1].default_value = .43

visible = [obj for area in areas for obj in area.objects]
colliders = list(physics.objects)
scene.camera = cameras[0]
scene.render.engine = "CYCLES"
scene.cycles.samples = 24
scene.cycles.use_denoising = True
scene.render.resolution_x = 1280
scene.render.resolution_y = 720
scene.render.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "AgX"

physics.hide_render = True
physics.hide_viewport = True
bpy.ops.wm.save_as_mainfile(filepath=str(out / "C7_LanternOpera.blend"))


def fbx(name, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    result = bpy.ops.export_scene.fbx(
        filepath=str(out / name), use_selection=True, object_types={"MESH"},
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
        axis_forward="-Z", axis_up="Y", add_leaf_bones=False, mesh_smooth_type="FACE",
        use_triangles=True,
    )
    assert result == {"FINISHED"} and (out / name).stat().st_size > 0


fbx("C7_LanternOpera.fbx", visible)
physics.hide_viewport = False
bpy.context.view_layer.update()
fbx("C7_LanternOpera_Collision.fbx", colliders)
physics.hide_viewport = True
stats = {
    "mesh_objects": len(visible),
    "triangles": sum(len(obj.data.loop_triangles) for obj in visible),
    "collision_meshes": len(colliders),
    "collision_triangles": sum(len(obj.data.loop_triangles) for obj in colliders),
    "bounds": [[round(min(v.co[i] for obj in visible for v in obj.data.vertices), 3),
                round(max(v.co[i] for obj in visible for v in obj.data.vertices), 3)] for i in range(3)],
    "materials": len({obj.data.materials[0].name for obj in visible}),
}
project_data = {
    "materials": [{"name": "M_C7_" + name, "color": spec[0], "metallic": spec[1],
                   "smoothness": 1 - spec[2], "emission": spec[3],
                   "baseMap": surface_maps.get(name, ("", "", 0))[0],
                   "normalMap": surface_maps.get(name, ("", "", 0))[1],
                   "normalStrength": surface_maps.get(name, ("", "", 0))[2]}
                  for name, spec in palette.items()],
    "lights": fixtures,
}
(out / "Stats.json").write_text(json.dumps(stats, indent=2) + "\n")
(out / "SceneData.json").write_text(json.dumps(project_data, indent=2) + "\n")
print("C7_OPERA_STATS", stats, flush=True)
if "--render" in sys.argv:
    (out / "Previews").mkdir(exist_ok=True)
    for obj in cameras:
        scene.camera = obj
        scene.render.filepath = str(out / "Previews" / (obj.name + ".png"))
        bpy.ops.render.render(write_still=True)
