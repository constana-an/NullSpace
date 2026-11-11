"""Step 2C concept frame: the last frame of the Level 06 pull-back (EndingDirector, about 300 m out, looking down).

  Blender -b --factory-startup -P Tools/Blender/concepts/ending_exterior_concept.py -- <out.png>

A direction sketch, not the game's assets: same subject and roughly the same camera as S10A_K3_end_300m, with what the
current frame lacks: a city floor (plots, streets, low roofs) instead of a flat plane, long low-sun shadows, towers
with setbacks, slabs and crowns instead of boxes, a paved square and approach round the building, and distance haze
that melts the far field into the sky colour. Two flat bands per surface (lit / shadow), as in SHD_Stylized_Flat.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Vector

OUT = os.path.abspath(sys.argv[sys.argv.index("--") + 1])
random.seed(11)
HAZE = (0.95, 0.72, 0.64)


def toon(name, lit, shade, haze_from=520.0, haze_to=2300.0, haze_max=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    N = nt.nodes.new
    out, emit, diff, to_rgb, ramp = N("ShaderNodeOutputMaterial"), N("ShaderNodeEmission"), N("ShaderNodeBsdfDiffuse"), N("ShaderNodeShaderToRGB"), N("ShaderNodeValToRGB")
    diff.inputs["Color"].default_value = (1, 1, 1, 1)
    nt.links.new(diff.outputs[0], to_rgb.inputs[0])
    nt.links.new(to_rgb.outputs[0], ramp.inputs[0])
    ramp.color_ramp.interpolation = "CONSTANT"
    ramp.color_ramp.elements[0].color = (*[c ** 2.2 for c in shade], 1)
    ramp.color_ramp.elements[1].color = (*[c ** 2.2 for c in lit], 1)
    ramp.color_ramp.elements[1].position = 0.12
    cam = N("ShaderNodeCameraData")
    rng = N("ShaderNodeMapRange")
    rng.inputs["From Min"].default_value, rng.inputs["From Max"].default_value = haze_from, haze_to
    rng.inputs["To Min"].default_value, rng.inputs["To Max"].default_value = 0.0, haze_max
    nt.links.new(cam.outputs["View Distance"], rng.inputs["Value"])
    pw = N("ShaderNodeMath")
    pw.operation = "POWER"
    pw.inputs[1].default_value = 1.3
    nt.links.new(rng.outputs[0], pw.inputs[0])
    mix = N("ShaderNodeMix")
    mix.data_type = "RGBA"
    nt.links.new(pw.outputs[0], mix.inputs["Factor"])
    nt.links.new(ramp.outputs[0], mix.inputs["A"])
    mix.inputs["B"].default_value = (*[c ** 2.2 for c in HAZE], 1)
    nt.links.new(mix.outputs["Result"], emit.inputs["Color"])
    nt.links.new(emit.outputs[0], out.inputs[0])
    return m


class Soup:
    def __init__(self):
        self.v, self.f = [], []

    def box(self, c, s, rot=0.0):
        hx, hy, hz = s[0] / 2, s[1] / 2, s[2] / 2
        b = len(self.v)
        cs, sn = math.cos(rot), math.sin(rot)
        for dz in (-hz, hz):
            for dx, dy in ((-hx, -hy), (hx, -hy), (hx, hy), (-hx, hy)):
                self.v.append((c[0] + dx * cs - dy * sn, c[1] + dx * sn + dy * cs, c[2] + dz))
        self.f += [(b, b + 3, b + 2, b + 1), (b + 4, b + 5, b + 6, b + 7), (b, b + 1, b + 5, b + 4), (b + 1, b + 2, b + 6, b + 5),
                   (b + 2, b + 3, b + 7, b + 6), (b + 3, b, b + 4, b + 7)]

    def build(self, name, material):
        me = bpy.data.meshes.new(name)
        me.from_pydata(self.v, [], self.f)
        me.materials.append(material)
        ob = bpy.data.objects.new(name, me)
        bpy.context.scene.collection.objects.link(ob)
        return ob


def main():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    try:
        sc.render.engine = "BLENDER_EEVEE_NEXT"
    except TypeError:
        sc.render.engine = "BLENDER_EEVEE"
    sc.render.resolution_x, sc.render.resolution_y = 1920, 1080
    sc.view_settings.view_transform = "Standard"
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (*[c ** 2.2 for c in HAZE], 1)
    # the camera sees the haze colour as the sky; the scene itself gets almost no ambient (two clean bands)
    lp = world.node_tree.nodes.new("ShaderNodeLightPath")
    st = world.node_tree.nodes.new("ShaderNodeMapRange")
    st.inputs["To Min"].default_value, st.inputs["To Max"].default_value = 0.02, 1.0
    world.node_tree.links.new(lp.outputs["Is Camera Ray"], st.inputs["Value"])
    world.node_tree.links.new(st.outputs[0], world.node_tree.nodes["Background"].inputs[1])
    sc.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 4.0
    sun.data.angle = math.radians(0.6)
    to_sun = Vector((-0.80, -0.25, 0.42)).normalized()   # low, from the back left: shadows run towards the camera's right
    sun.rotation_euler = (-to_sun).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 36 / (2 * math.tan(math.radians(34)))
    cam.data.clip_start, cam.data.clip_end = 1, 6000
    cam.location = (-150, -520, 400)
    cam.rotation_euler = (Vector((10, 150, 60)) - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()
    sc.collection.objects.link(cam)
    sc.camera = cam

    ground, plaza, low, tower, slab, hero, dark, ivory, red = (Soup() for _ in range(9))
    ground.box((0, 0, -1), (6000, 6000, 2))

    # the square round the building: stepped paving, an approach, rings of paving lines
    W = 64.0
    plaza.box((0, 0, 0.3), (230, 230, 0.6))
    plaza.box((0, 0, 0.8), (150, 150, 0.6))
    for r in (58, 86):
        for sg in (-1, 1):
            dark.box((0, sg * r, 1.15), (2 * r, 0.9, 0.1))
            dark.box((sg * r, 0, 1.15), (0.9, 2 * r, 0.1))
    ivory.box((0, -150, 0.5), (9, 300, 0.8))          # the approach the player walks out on
    for k in range(14):
        ivory.box((0, -45 - k * 20, 1.0), (16, 1.2, 0.2))

    # the building: a cube with a courtyard notch cut from its top front right corner
    hero.box((-W * 0.2, 0, W / 2 + 1), (W * 0.6, W, W))
    hero.box((W * 0.3, W * 0.3, W / 2 + 1), (W * 0.4, W * 0.4, W))
    hero.box((W * 0.3, -W * 0.2, W * 0.14 + 1), (W * 0.4, W * 0.6, W * 0.28))
    for k in range(1, 12):
        z = 1 + k * W / 12
        dark.box((-W * 0.2, -W / 2 - 0.2, z), (W * 0.6 + 0.6, 0.5, 0.35))
        dark.box((-W / 2 - 0.2, 0, z), (0.5, W + 0.6, 0.35))
        for i in range(8):
            dark.box((-W / 2 + 3.5 + i * 4.6, -W / 2 - 0.1, z - 2.8), (1.6, 0.3, 2.6))
        for i in range(13):
            dark.box((-W / 2 - 0.1, -W / 2 + 3.6 + i * 4.7, z - 2.8), (0.3, 1.6, 2.6))
    for k in range(8):
        red.box((W * 0.1 + 0.3, -W * 0.05 + 0.0, W * 0.3 + 3 + k * 5.0), (0.5, 2.0, 2.6))   # the lit stair of red doors
    dark.box((W * 0.3, -W * 0.2, W * 0.28 + 3), (4, 4, 4))                                   # the cube the player came out of

    # towers: stacked setbacks, floor slabs, a crown
    spots = [(-250, 190, 250), (-150, 330, 310), (60, 380, 280), (230, 300, 330), (330, 120, 240), (360, -80, 300), (-330, -20, 210),
             (-400, 250, 360), (150, 560, 420), (-80, 600, 380), (480, 380, 440), (-560, 480, 400), (560, 40, 380), (-520, -260, 300),
             (300, 760, 480), (-300, 820, 500), (700, 620, 520), (40, 900, 540), (-760, 100, 460), (760, -220, 420)]
    for x, y, h in spots:
        h *= 0.6
        w = random.uniform(44, 70)
        d = random.uniform(44, 70)
        rot = random.choice((0, 0, math.radians(8), math.radians(-6)))
        tiers = random.choice((2, 3, 3))
        z0 = 0.0
        for t in range(tiers):
            th = h * (0.55, 0.3, 0.15)[t] if tiers == 3 else h * (0.7, 0.3)[t]
            sc_ = 1.0 - 0.2 * t
            tower.box((x, y, z0 + th / 2), (w * sc_, d * sc_, th), rot)
            n = int(th // 9)
            for k in range(1, n + 1):
                if (k + t) % 2 == 0 or t == 0:
                    slab.box((x, y, z0 + k * th / (n + 1)), (w * sc_ + 2.4, d * sc_ + 2.4, 0.9), rot)
            z0 += th
        tower.box((x, y, z0 + 5), (w * 0.3, d * 0.3, 10), rot)
        slab.box((x, y, z0 + 0.5), (w * (1.0 - 0.2 * (tiers - 1)) + 3, d * (1.0 - 0.2 * (tiers - 1)) + 3, 1.0), rot)
        plaza.box((x, y, 0.4), (w + 30, d + 30, 0.8), rot)

    # the city floor: plots of low roofs between streets, cleared round the building, its approach and the towers
    pitch, street = 46.0, 13.0
    for ix in range(-60, 61):
        for iy in range(-14, 70):
            cx, cy = ix * pitch, iy * pitch
            if abs(cx) < 135 and abs(cy) < 135:
                continue
            if abs(cx) < 22 and cy < 0:
                continue
            if any(abs(cx - x) < 62 and abs(cy - y) < 62 for x, y, _ in spots):
                continue
            if ix % 7 == 0 or iy % 9 == 0:          # avenues
                continue
            if random.random() < 0.12:              # a small square
                plaza.box((cx, cy, 0.3), (pitch - street, pitch - street, 0.6))
                continue
            p = pitch - street
            parts = random.choice((1, 2, 2, 4))
            if parts == 1:
                low.box((cx, cy, 0), (p, p, 2 * random.uniform(5, 16)))
            elif parts == 2:
                a = random.uniform(0.35, 0.65)
                low.box((cx - p * (1 - a) / 2, cy, 0), (p * a - 1, p, 2 * random.uniform(5, 20)))
                low.box((cx + p * a / 2, cy, 0), (p * (1 - a) - 1, p, 2 * random.uniform(4, 12)))
            else:
                for sx in (-1, 1):
                    for sy in (-1, 1):
                        low.box((cx + sx * p / 4, cy + sy * p / 4, 0), (p / 2 - 1.5, p / 2 - 1.5, 2 * random.uniform(4, 22)))

    ground.build("ground", toon("ground", (0.52, 0.41, 0.48), (0.37, 0.29, 0.40)))
    plaza.build("plaza", toon("plaza", (0.74, 0.58, 0.60), (0.46, 0.36, 0.45)))
    low.build("low", toon("low", (0.80, 0.62, 0.62), (0.44, 0.34, 0.44)))
    tower.build("tower", toon("tower", (0.96, 0.80, 0.74), (0.60, 0.45, 0.52)))
    slab.build("slab", toon("slab", (0.99, 0.90, 0.84), (0.42, 0.32, 0.44)))
    hero.build("hero", toon("hero", (0.98, 0.93, 0.88), (0.72, 0.60, 0.64), haze_max=0.5))
    dark.build("dark", toon("dark", (0.20, 0.19, 0.30), (0.14, 0.14, 0.24), haze_max=0.5))
    ivory.build("ivory", toon("ivory", (0.98, 0.95, 0.90), (0.62, 0.52, 0.58)))
    red.build("red", toon("red", (0.89, 0.31, 0.36), (0.89, 0.31, 0.36), haze_max=0.3))
    sc.render.filepath = OUT
    bpy.ops.render.render(write_still=True)


main()
