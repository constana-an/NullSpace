"""Build the presentation meshes for Sandbox_Impossible_01 from the live layout."""
import json
import math
from pathlib import Path
import random
import sys

import bpy
from mathutils import Vector
from mathutils.bvhtree import BVHTree
import numpy as np


REPO = next((p for p in Path(__file__).resolve().parents if (p/"Assets/_Project/Data/Levels").is_dir()),
            Path("/Users/shijiean/Dev/NullSpace"))
LAYOUT = REPO / "Assets/_Project/Data/Levels/Sandbox_Impossible_01.json"
QA = Path.home() / ".codex/plugins/cache/blender-agent-skills/blender-agent-skills/1.4.0/skills/blender-asset-qa/scripts"
OUT = Path(sys.argv[sys.argv.index("--") + 1]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
SCENE = bpy.context.scene
SCENE.unit_settings.system = "METRIC"
SCENE.unit_settings.scale_length = 1
for item in list(bpy.data.objects):
    bpy.data.objects.remove(item, do_unlink=True)

layout = json.loads(LAYOUT.read_text())
yard, hall = layout["rooms"]
assert (yard["roomId"], hall["roomId"]) == ("Room_Y", "Room_HALL")
rng = random.Random(41)


def xyz(record):
    """Convert Unity room JSON to east, north, up in Blender (same as ch5/ch6)."""
    return record["x"], record["z"], record["y"]


def coll(name):
    result = bpy.data.collections.new(name)
    SCENE.collection.children.link(result)
    return result


collections = {
    "Courtyard": coll("01 | Room_Y / Courtyard"),
    "Shed": coll("02 | Room_Y / Shed"),
    "Hall": coll("03 | Room_HALL / Hall"),
    "ShedFrames": coll("04 | Room_Y / Optional navy frames"),
    "HallFrames": coll("05 | Room_HALL / Optional navy frames"),
}
preview = coll("06 | Blender preview cameras and lights")
anchors = {key: Vector(xyz(hall["position"] if key.startswith("Hall") else yard["position"]))
           for key in collections}
mesh_groups = {key: [] for key in collections}


def linear_rgb(hex_value):
    value = np.array([int(hex_value[i:i+2], 16) for i in (0, 2, 4)]) / 255
    return tuple(np.where(value <= .04045, value / 12.92, ((value + .055) / 1.055) ** 2.4))


def textures():
    """Tileable neutral scans authored procedurally as bitmap base maps."""
    path = OUT / "Textures"
    path.mkdir(exist_ok=True)
    n = 512
    coords = np.fft.fftfreq(n) * n
    frequency = np.hypot(coords[:, None], coords[None, :])
    gen = np.random.default_rng(284)
    white = np.fft.fft2(gen.normal(size=(n, n)))

    def band(low, high):
        result = np.fft.ifft2(white * ((frequency >= low) & (frequency < high))).real
        return np.clip(result / result.std(), -3, 3)

    broad, fine, pores = band(2, 17), band(17, 105), band(105, 226)
    grain = np.sin(np.arange(n)[None, :] * (math.tau * 43 / n) + fine * .31 + broad * .87)
    maps = {
        "Mineral": .86 + broad * .019 + fine * .018 + pores * .012 - .035 * (pores < -1.9),
        "Terrazzo": .83 + broad * .011 + fine * .027 + pores * .023 - .082 * (pores < -1.65),
        "Timber": .83 + broad * .022 + grain * .03 + fine * .013 + pores * .008,
    }
    images = {}
    for name, pixels in maps.items():
        filename = f"T_SH_{name}_Base.png"
        image = bpy.data.images.new(filename, width=n, height=n, alpha=False)
        rgba = np.ones((n, n, 4), dtype=np.float32)
        rgba[:, :, :3] = np.clip(pixels, 0, 1)[:, :, None]
        image.pixels.foreach_set(rgba.ravel())
        image.filepath_raw = str(path / filename)
        image.file_format = "PNG"
        image.save()
        images[name] = bpy.data.images.load(image.filepath_raw, check_existing=False)
        images[name].pack()
        images[name].filepath = "//Textures/" + filename
        bpy.data.images.remove(image)
    return images


images = textures()
palette = {}
materials = {}


def mat(key, color, rough, family=None, metal=0, emission=0):
    name = "M_SH_" + key
    material = bpy.data.materials.new(name)
    material.use_nodes = True
    color_lin = (*linear_rgb(color), 1)
    material.diffuse_color = color_lin
    material.metallic = metal
    material.roughness = rough
    nodes = material.node_tree.nodes
    links = material.node_tree.links
    shader = next(node for node in nodes if node.type == "BSDF_PRINCIPLED")
    shader.inputs["Base Color"].default_value = color_lin
    shader.inputs["Roughness"].default_value = rough
    shader.inputs["Metallic"].default_value = metal
    if emission:
        shader.inputs["Emission Color"].default_value = color_lin
        shader.inputs["Emission Strength"].default_value = emission
    if family:
        image = nodes.new("ShaderNodeTexImage")
        image.image = images[family]
        tint = nodes.new("ShaderNodeMixRGB")
        tint.blend_type = "MULTIPLY"
        tint.inputs[0].default_value = 1
        tint.inputs[2].default_value = color_lin
        links.new(image.outputs["Color"], tint.inputs[1])
        links.new(tint.outputs[0], shader.inputs["Base Color"])
    palette[name] = {"baseColorSRGB": "#" + color, "metallic": metal, "smoothness": round(1-rough, 2),
                     "baseMap": f"Textures/T_SH_{family}_Base.png" if family else None,
                     "emissionMultiplier": emission}
    materials[key] = material


mat("CourtCast", "A6B5B4", .79, "Mineral")
mat("CourtPaving", "879D9E", .83, "Terrazzo")
mat("CourtPavingLight", "95A8A7", .86, "Terrazzo")
mat("CourtPavingDark", "788F90", .86, "Terrazzo")
mat("Graphite", "394A4C", .82, "Mineral")
mat("ShedCast", "ADB7B0", .77, "Mineral")
mat("ShedPanel", "BBC3B8", .8, "Mineral")
mat("HallStone", "C7B699", .76, "Mineral")
mat("HallAshlar", "D2BE9F", .78, "Mineral")
mat("HallStoneDark", "887761", .82, "Mineral")
mat("HallTerrazzo", "96836C", .72, "Terrazzo")
mat("HallTerrazzoLight", "B7A486", .73, "Terrazzo")
mat("HallSlat", "A17E5F", .65, "Timber")
mat("HallSlatDark", "765D4A", .70, "Timber")
mat("Navy", "273A4C", .43)
mat("Bronze", "AD8554", .38, metal=1)
mat("MilkGlass", "FFE8BE", .29, emission=2.4)
mat("ExitInlay", "F9DC9C", .38, emission=.35)


def box_mesh(group, name, parts, bevel=0):
    """Build a mesh from closed boxes with metric, face-aligned tiling UVs."""
    verts, faces, keys = [], [], []
    origin = anchors[group]
    for center, size, key in parts:
        assert min(size) > 0, (name, center, size)
        n = len(verts)
        x, y, z = center
        u, v, w = (value / 2 for value in size)
        verts.extend(((x-u, y-v, z-w), (x+u, y-v, z-w), (x+u, y+v, z-w), (x-u, y+v, z-w),
                      (x-u, y-v, z+w), (x+u, y-v, z+w), (x+u, y+v, z+w), (x-u, y+v, z+w)))
        faces.extend(tuple(n + i for i in face) for face in
                     ((0,3,2,1), (4,5,6,7), (0,1,5,4), (1,2,6,5), (2,3,7,6), (3,0,4,7)))
        keys.extend([key] * 6)
    mesh = bpy.data.meshes.new(name)
    mesh.from_pydata(verts, [], faces)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    collections[group].objects.link(obj)
    obj.location = origin
    mesh_groups[group].append(obj)
    slots = list(dict.fromkeys(keys))
    for key in slots:
        mesh.materials.append(materials[key])
    uv = mesh.uv_layers.new(name="UV0_Tile")
    for poly, key in zip(mesh.polygons, keys):
        poly.material_index = slots.index(key)
        if abs(poly.normal.z) > .5:
            u_axis, v_axis = 0, 1
        elif abs(poly.normal.x) > .5:
            u_axis, v_axis = 1, 2
        else:
            u_axis, v_axis = 0, 2
        for index in poly.loop_indices:
            point = verts[mesh.loops[index].vertex_index]
            repeats = 3 if key.startswith("HallSlat") else 1
            uv.data[index].uv = (point[u_axis]/1.8 * repeats, point[v_axis]/1.8)
    if bevel:
        edge = obj.modifiers.new("Edge highlights", "BEVEL")
        edge.width, edge.segments = bevel, (2 if bevel >= .007 else 1)
        edge.affect = "EDGES"
        edge.harden_normals = True
        weights = obj.modifiers.new("Face-weighted normals", "WEIGHTED_NORMAL")
        weights.keep_sharp = True
    return obj


def fixture_parts(room, prefix, key):
    return [(xyz(item["center"]), xyz(item["size"]), key)
            for item in room["fixtures"] if item["id"].startswith(prefix)]


def box(group, name, center, size, key, bevel=0):
    return box_mesh(group, name, [(center, size, key)], bevel)


def build_courtyard():
    group = "Courtyard"
    width, depth, _ = xyz(yard["size"])
    t = yard["wallThickness"]
    box(group, "Y_Slab", (0, 0, -(t+.018)/2), (width+2*t, depth+2*t, t-.018), "Graphite")
    paving = []
    for i in range(14):
        for j in range(14):
            x, y = (i-6.5)*width/14, (j-6.5)*depth/14
            k = rng.choices(["CourtPaving","CourtPavingLight","CourtPavingDark"], [7,2,1])[0]
            if abs(x) <= .72 and y < -1.8:
                k = "CourtPavingLight"
            elif abs(x) > 8.3 or abs(y) > 8.3:
                k = "CourtPavingDark"
            paving.append(((x,y,-.014), (width/14-.012,depth/14-.012,.028), k))
    box_mesh(group, "Y_RivenPavers", paving, .003)
    edges = []
    for axis in (-1, 1):
        edges += [((axis*10.096,0,-.009), (.2,20.386,.022), "Graphite"),
                  ((0,axis*10.096,-.012), (19.993,.2,.025), "Graphite")]
    box_mesh(group, "Y_SlabPerimeter", edges, .003)
    box_mesh(group, "Y_EnclosureCore", fixture_parts(yard, "Yard_Wall", "CourtCast"), .014)
    wall_parts, copings, sockets = [], [], []
    for (x,y,z), (w,d,h), _ in fixture_parts(yard, "Yard_Wall", "CourtCast"):
        along_x = w > d
        count = 10
        span = w if along_x else d
        step = span/count
        direction = 1 if (y if along_x else x) > 0 else -1
        inner = (y if along_x else x) - direction * ((d if along_x else w)/2)
        for i in range(count):
            start = (i+.5-count/2)*step
            length = step-.024
            facing = inner + direction*.010
            c = (start,facing,.98) if along_x else (facing,start,.98)
            s = (length,.031,1.77) if along_x else (.031,length,1.77)
            wall_parts.append((c,s,"CourtCast" if i % 4 else "CourtPavingLight"))
            if i % 3 == 1:
                v = inner - direction * .016
                for du in (-.58, .58):
                    c = (start+du,v,1.62) if along_x else (v,start+du,1.62)
                    s = (.023,.034,.022) if along_x else (.034,.023,.022)
                    sockets.append((c,s,"Graphite"))
        copings.append(((x,y,2.182), (w-.025 if along_x else w+.025,
                        d+.032 if along_x else d-.028,.066), "Graphite"))
    box_mesh(group, "Y_CastPanels", wall_parts, .012)
    box_mesh(group, "Y_SteelCoping", copings, .008)
    box_mesh(group, "Y_PanelTies", sockets, .004)


def build_shed():
    group = "Shed"
    fixtures = fixture_parts(yard, "Shed_", "ShedCast")
    for index, ((x,y,z), (w,d,h), key) in enumerate(fixtures):
        # Pull the hidden slab joint in by 2 mm to keep the external faces distinct.
        if d < .3 and z > 2.5:
            d -= .004
        box(group, f"S_Core_{index+1:02d}", (x,y,z), (w,d,h), key, .011)
    facades, ties, coping, sockets = [], [], [], []
    for sign in (-1, 1):
        for i in range(6):
            start = (i-2.5)*.6
            for j in range(3):
                facades.append(((sign*1.803,start,.55+j*.98), (.026,.583,.967), "ShedPanel"))
                for yy in (-.15,.15):
                    ties.append(((sign*1.818,start+yy,.76+j*.98),(.009,.020,.020),"Graphite"))
        for sx in (-1, 1):
            for j in range(3):
                facades.append(((sx*1.525,sign*1.803,.463+j*.716),(.51,.026,.697),"ShedPanel"))
            ties.append(((sx*1.58,sign*1.819,1.91),(.021,.009,.021),"Graphite"))
        for i in range(4):
            facades.append((((i-1.5)*.614,sign*1.803,2.69),(.596,.026,.565),"ShedPanel"))
        coping.append(((0,sign*1.79,3.155),(3.626,.065,.075),"Graphite"))
        coping.append(((sign*1.79,0,3.153),(.065,3.503,.071),"Graphite"))
        sockets += [((-.87,sign*1.832,2.47),(.32,.038,.037),"Graphite"),
                    ((-.87,sign*1.854,2.47),(.27,.008,.012),"MilkGlass"),
                    ((1.484,sign*1.832,1.71),(.13,.034,.17),"Navy")]
        for notch in range(1 if sign < 0 else 2):
            sockets.append(((1.461+.046*notch,sign*1.853,1.71),(.016,.009,.091),"Bronze"))
    box_mesh(group, "S_BoardCastFaces", facades, .009)
    box_mesh(group, "S_TieRecesses", ties, .002)
    box_mesh(group, "S_RoofDripEdge", coping, .008)
    box_mesh(group, "S_DoorLampsAndPlates", sockets, .003)


def wall_doors():
    _, depth, _ = xyz(hall["size"])
    for door in hall["doors"]:
        assert door["wall"] in ("North", "South")
        sign = 1 if door["wall"] == "North" else -1
        t = hall["wallThickness"]
        yield (door["socketId"], (door["offset"], sign*(depth+t)/2, door.get("elevation", 0)),
               door.get("width", 2.2), door.get("height", 2.2), door.get("frameThickness", .15), t+.10)


def standing_doors():
    for door in yard["standingDoors"]:
        yield door["id"], xyz(door["center"]), 2.2, 2.2, .15, .2


def door_frames(group, doors):
    for label, (x,y,z), w, h, trim, depth in doors:
        jambs = [((x+side*(w+trim)/2, y, z+(h+trim)/2), (trim-.001, depth, h+trim), "Navy")
                 for side in (-1, 1)]
        head = ((x,y,z+h+trim/2), (w-.001, depth, trim-.001), "Navy")
        box_mesh(group, label+"_Navy", jambs+[head], .006)
        chips = [((x+side*(w/2+.107),y+face*depth*.501,z+.38),(.013,.007,.26),"Bronze")
                 for side in (-1,1) for face in (-1,1)]
        box_mesh(group, label+"_ThresholdWitness", chips, .002)


def build_hall():
    group = "Hall"
    W, D, H = xyz(hall["size"])
    assert (W,D,H) == (24,32,10), "Adapt the hall dressing before rebuilding with new room dimensions."
    t = hall["wallThickness"]
    box(group, "H_FloorSubstrate", (0,0,-(t+.018)/2), (W+2*t,D+2*t,t-.018), "HallStoneDark")
    box(group, "H_ClosedCeiling", (0,0,H+t/2), (W+2*t,D+2*t,t), "HallStone", .008)
    tiles = []
    # Deliberate long lines: the terrazzo provides a readable scale and a quiet central approach.
    x_cuts = [-12.25,-9.5,-6.6,-3.9,-3.72,-1.85,0,1.85,3.72,3.9,6.6,9.5,12.25]
    y_cuts = [-16.25,-14,-10,-6,-2,2,6,10,14,16.25]
    for i,(x1,x2) in enumerate(zip(x_cuts,x_cuts[1:])):
        for j,(y1,y2) in enumerate(zip(y_cuts,y_cuts[1:])):
            key = "HallTerrazzoLight" if abs((x1+x2)/2)<3.72 or (i+2*j)%7==0 else "HallTerrazzo"
            if x2-x1 < .3:
                key = "HallStoneDark"
            tiles.append((((x1+x2)/2,(y1+y2)/2,-.014),(x2-x1-.009,y2-y1-.009,.028),key))
    box_mesh(group, "H_TerrazzoSlabs", tiles, .002)

    longwalls, panels, cornice, straps = [], [], [], []
    for side in (-1,1):
        longwalls.append(((side*(W+t)/2,0,H/2),(t,D-.006,H),"HallStoneDark"))
        for i in range(8):
            y = -14+4*i
            for z, h in ((1.91,3.32),(5.06,2.91),(8.25,3.34)):
                panels.append(((side*(W/2+.004), y,z),(.029,3.967,h),"HallAshlar" if (i+int(z))%5==2 else "HallStone"))
        cornice += [((side*(W/2-.018),0,.22),(.078,D-.028,.34),"HallStoneDark"),
                    ((side*(W/2-.017),0,6.65),(.077,D-.11,.16),"Graphite")]
        for i in range(1,8):
            y=-16+4*i
            straps.append(((side*(W/2-.042),y,7.98),(.057,.043,2.55),"Bronze"))
    box_mesh(group, "H_LongWallCore", longwalls)
    box_mesh(group, "H_LongWallAshlar", panels,.009)
    box_mesh(group, "H_SkirtingAndHighFrieze", cornice,.012)
    box_mesh(group, "H_FriezeTies", straps,.004)

    for label,(x,y,z),w,h,f,_ in wall_doors():
        sides = []
        half = W/2+t
        inner_l, inner_r = x-w/2-f, x+w/2+f
        top = z+h+f
        for start,end in ((-half,inner_l),(inner_r,half)):
            sides.append((((start+end)/2,y,H/2), (end-start-.002,t,H),"HallStone"))
        sides.append(((x,y,(H+top)/2), (w+2*f-.002,t-.003,H-top),"HallStone"))
        box_mesh(group, label+"_WallCore", sides,.003)
        sign = 1 if y>0 else -1
        facing = []
        for side in (-1,1):
            for i in range(4):
                start = 1.39+i*2.65
                facing += [((x+side*(start+1.30),sign*(D/2+.008),zz),(2.60,.033,hh),"HallAshlar")
                           for zz,hh in ((1.46,2.36),(4.10,2.85),(7.65,4.16))]
        box_mesh(group, label+"_Ashlar", facing, .011)
        box(group, label+"_DoorShadowRebate", (x,sign*(D/2-.006),2.403),(2.5,.043,.088),"Bronze",.008)

    plaster_bays, pillar_trims, central_piers = [], [], []
    for (x,y,z),(w,d,h),_ in fixture_parts(hall,"Hall_Col","HallStone"):
        central_piers.append(((x,y,z),(w-.045,d-.045,h+.022),"HallStone"))
        pillar_trims += [((x,y,.27),(w+.024,d+.024,.53),"HallStoneDark"),
                         ((x,y,9.49),(w+.014,d+.014,.53),"HallStoneDark"),
                         ((x,y,1.95),(w+.011,d+.011,.047),"Bronze")]
        for direction in (-1,1):
            # Fluting on the actual column surfaces, in the upper field above arm height.
            for i in range(3):
                plaster_bays += [((x+(i-1)*.248,y+direction*.486,5.50),(.225,.046,6.93),"HallAshlar"),
                                 ((x+direction*.486,y+(i-1)*.248,5.50),(.046,.225,6.93),"HallAshlar")]
    box_mesh(group,"H_ColumnCore",central_piers,.017)
    box_mesh(group,"H_ColumnPlinthsAndNecks",pillar_trims,.015)
    box_mesh(group,"H_ColumnFlutes",plaster_bays,.012)

    (x,y,z),(w,d,h),_ = fixture_parts(hall,"Hall_Barrier","HallStone")[0]
    box(group, "H_BarrierCore",(x,y,z),(w+.012,d,h),"HallStoneDark",.009)
    p = []
    top = z+h/2
    for side in (-1,1):
        for i in range(12):
            p.append(((x+(i-5.5)*2, y+side*(d/2-.006), top/2-.002),
                      (1.982,.036,top-.102), "HallAshlar" if i%3 else "HallStone"))
    box_mesh(group,"H_BarrierAshlar",p,.011)
    box(group,"H_BarrierCoping",(x,y,top-.024),(w+.022,d+.078,.070),"Graphite",.010)
    box(group,"H_BarrierBronzeInlay",(x,y,top+.010),(w-.055,.023,.010),"Bronze",.003)

    timbers, coffers, channel, diffusers = [], [], [], []
    for i in range(9):
        y=-14.9+i*3.725
        timbers.append(((0,y,9.58),(W+.019,.25,.46),"HallSlatDark"))
        if i < 8:
            for x in (-9.5,-5.9,5.9,9.5):
                for offset in (-.24,0,.24):
                    coffers.append(((x+offset,y+1.63,9.81),(.173,3.26,.41),"HallSlat"))
    for x in (-10.3,-3.6,3.6,10.3):
        channel.append(((x,0,9.51),(.19,D+.02,.18),"Graphite"))
        for y in (-12,-4,4,12):
            diffusers.append(((x,y,9.422),(.11,7.63,.017),"MilkGlass"))
    box_mesh(group,"H_CofferCrossbeams",timbers,.011)
    box_mesh(group,"H_CofferSlats",coffers,.010)
    box_mesh(group,"H_LinearLightHousing",channel,.006)
    box_mesh(group,"H_LinearLightDiffusers",diffusers,.004)

    # Preserve the existing goal trigger and its runtime pad/text. The four corners sit outside its footprint.
    gx,gy,_ = xyz(layout["goal"]["center"])
    gw,gd,_ = xyz(layout["goal"]["size"])
    edging, inlay = [], []
    for sx in (-1,1):
        for sy in (-1,1):
            xx,yy=gx+sx*(gw/2+.20),gy+sy*(gd/2+.20)
            edging += [((xx-sx*.21,yy,.005),(.36,.076,.014),"Bronze"),
                        ((xx,yy-sy*.225,.004),(.079,.37,.012),"Bronze")]
            inlay += [((xx-sx*.225,yy,.014),(.24,.024,.009),"ExitInlay"),
                      ((xx,yy-sy*.225,.013),(.024,.24,.009),"ExitInlay")]
    box_mesh(group,"H_GoalCornerEdging",edging,.003)
    box_mesh(group,"H_GoalCornerInlay",inlay,.002)


build_courtyard()
build_shed()
build_hall()
door_frames("ShedFrames", standing_doors())
door_frames("HallFrames", wall_doors())
bpy.context.view_layer.update()

# Prove each portal has a clear 2.2 m square across its complete throat, against evaluated render meshes.
# Side/soffit/floor rays also prove the frame, ceiling and walking surface are nearby.
def verify_openings(groups, definitions):
    depsgraph = bpy.context.evaluated_depsgraph_get()
    verts, faces = [], []
    for group in groups:
        for obj in mesh_groups[group]:
            evaluated = obj.evaluated_get(depsgraph)
            mesh = evaluated.to_mesh()
            start = len(verts)
            verts.extend(obj.matrix_world @ ver.co for ver in mesh.vertices)
            faces.extend(tuple(start+v for v in poly.vertices) for poly in mesh.polygons)
            evaluated.to_mesh_clear()
    tree = BVHTree.FromPolygons(verts, faces)
    records = []
    for name,(x,y,z),w,h,f,d in definitions:
        origin = anchors[groups[0]] + Vector((x,y,z))
        for u in np.linspace(-w/2+.003,w/2-.003,21):
            for v in np.linspace(.003,h-.003,21):
                pos = origin+Vector((u,-d/2-.35,v))
                hit = tree.ray_cast(pos,Vector((0,1,0)),d+.70)[0]
                assert hit is None,(name, tuple(hit), u, v)
        for start,direction,limit in [((0,0,1),(1,0,0),w/2+.022),
                                      ((0,0,1),(-1,0,0),w/2+.022),
                                      ((0,0,1),(0,0,1),h-1+.022),
                                      ((.2,0,.10),(0,0,-1),.12)]:
            hit = tree.ray_cast(origin+Vector(start),Vector(direction),limit)[0]
            assert hit is not None,(name,direction)
        records.append({"door":name,"unityRoomLocalSill":[x,z,y],"clearOpeningM":[w,h],
                        "normalRaysClear":441,"frameAndFloorRaysHit":4})
    return records


door_checks = verify_openings(["Courtyard","Shed","ShedFrames"], standing_doors())
door_checks += verify_openings(["Hall","HallFrames"], wall_doors())


def camera(name, here, target, lens):
    data = bpy.data.cameras.new(name)
    obj = bpy.data.objects.new(name,data)
    preview.objects.link(obj)
    obj.location = here
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()
    data.lens = lens
    data.clip_end = 130
    return obj


def light(name, location, target, strength, color, size, width=None, kind="AREA"):
    data = bpy.data.lights.new(name, kind)
    obj = bpy.data.objects.new(name,data)
    preview.objects.link(obj)
    obj.location = location
    obj.rotation_euler = (Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()
    data.energy, data.color = strength, linear_rgb(color)
    if kind == "AREA":
        if width is not None:
            data.shape, data.size, data.size_y = "RECTANGLE", size, width
        else:
            data.shape, data.size = "DISK", size
    else:
        data.angle = math.radians(.8)
    return obj


cameras = {
    "01_Courtyard": camera("01 | Courtyard, front corner",(-5.45,-7.8,2.04),(.5,.18,1.47),28),
    "02_FrontReveal": camera("02 | Front link, player eye",(-.25,-2.96,1.65),(.02,.2,1.65),17.5),
    "03_Hall": camera("03 | South hall, player eye",(37.25,-13.8,1.65),(38.3,6.5,5.10),24),
    "04_RearLink": camera("04 | Rear link, player eye",(.50,3.70,1.65),(.06,-.10,1.40),21),
    "05_GoalSide": camera("05 | North hall, player eye",(41.2,13.2,1.65),(37.3,7.50,1.51),23),
    "06_LookBack": camera("06 | South hall looking back",(39.5,-12.9,1.65),(37.75,-17,1.52),29),
}
court_lights = [
    light("Y / morning sun",(-8,5,8),(2,1,0),2.8,"FFE5C9",1,kind="SUN"),
    light("Y / sky bounce",(0,-1,11),(0,0,0),1450,"D8EBFF",17),
    light("Y / south film spill",(0,-1.69,1.18),(0,-4,.15),85,"FFE3B4",1.66,1.68),
    light("Y / north film spill",(0,1.69,1.18),(0,4,.15),80,"FFE3B4",1.66,1.68),
]
hall_lights = [
    light("H / upper west graze",(29,-5,8.8),(45,0,4),2800,"FFD6A0",2.5,19),
    light("H / upper north wash",(38,14,9),(38,1,0),1350,"FFE2B5",12,5),
    light("H / north entrance fill",(38,15,4),(38,6,.25),220,"DDEFFF",4.8),
    light("H / south film bounce",(38,-15.99,1.19),(38,-11,.2),105,"C6E6FF",1.7,1.7),
]
for x in (32.5,43.5):
    for y in (-10,0,10):
        hall_lights.append(light("H / coffer bounce",(x,y,8.92),(x,y,.5),470,"FFE7B6",2.8,7.5))


world = bpy.data.worlds.new("SH / Pale open sky")
SCENE.world = world
world.use_nodes = True
nodes, links = world.node_tree.nodes, world.node_tree.links
background = next(node for node in nodes if node.type == "BACKGROUND")
tc = nodes.new("ShaderNodeTexCoord")
sep = nodes.new("ShaderNodeSeparateXYZ")
ramp = nodes.new("ShaderNodeValToRGB")
ramp.color_ramp.elements[0].position = 0
ramp.color_ramp.elements[0].color = (*linear_rgb("BCCFDC"),1)
ramp.color_ramp.elements[1].position = .55
ramp.color_ramp.elements[1].color = (*linear_rgb("628EAD"),1)
links.new(tc.outputs["Normal"],sep.inputs[0])
negate = nodes.new("ShaderNodeMath")
negate.operation = "MULTIPLY"
negate.inputs[1].default_value = -1
links.new(sep.outputs["Z"],negate.inputs[0])
links.new(negate.outputs[0],ramp.inputs[0])
links.new(ramp.outputs[0],background.inputs["Color"])
background.inputs["Strength"].default_value = .45

SCENE.render.engine = "CYCLES"
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "METAL"
    prefs.get_devices()
    for device in prefs.devices:
        device.use = device.type == "METAL"
    if any(dev.use for dev in prefs.devices):
        SCENE.cycles.device = "GPU"
except (RuntimeError, TypeError):
    pass
SCENE.cycles.samples = 36
SCENE.cycles.use_denoising = True
SCENE.cycles.max_bounces = 7
SCENE.cycles.diffuse_bounces = 4
SCENE.render.resolution_x,SCENE.render.resolution_y = 1200,750
SCENE.render.resolution_percentage = 100
SCENE.view_settings.view_transform = "AgX"
SCENE.view_settings.look = "AgX - Medium High Contrast"
SCENE.view_settings.exposure = .65
SCENE.render.image_settings.file_format = "PNG"
SCENE.camera = cameras["01_Courtyard"]
SCENE.render.filepath = "//Previews/01_Courtyard.png"
for screen in bpy.data.screens:
    for area in screen.areas:
        if area.type == "VIEW_3D":
            area.spaces.active.region_3d.view_perspective = "CAMERA"
            area.spaces.active.overlay.show_overlays = False
            area.spaces.active.shading.color_type = "MATERIAL"
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"ShedHall.blend"),relative_remap=False)

if "--qa" in sys.argv or "--export" in sys.argv:
    sys.path.insert(0,str(QA))
    import qa_check

    audit = {}
    for label, groups in (("Room_Y",("Courtyard","Shed","ShedFrames")),("Room_HALL",("Hall","HallFrames"))):
        names = [obj.name for group in groups for obj in mesh_groups[group]]
        audit[label] = qa_check.run(objects=names, profile="game", tol=.023)
        print(label, "QA", len(audit[label]["errors"]), "errors", flush=True)
    (OUT/"MeshQA.json").write_text(json.dumps(audit,indent=2)+"\n")

if "--export" in sys.argv:
    assert all(entry["pass"] for entry in audit.values())
    export_root = OUT/"FBX"
    export_root.mkdir(exist_ok=True)
    assets = {}
    for group, objects in mesh_groups.items():
        bpy.ops.object.select_all(action="DESELECT")
        for obj in objects:
            obj.location -= anchors[group]
            obj.select_set(True)
        bpy.context.view_layer.update()
        filename = f"SM_SH_{group}.fbx"
        path = export_root/filename
        bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={"MESH"},
                                apply_scale_options="FBX_SCALE_UNITS", axis_forward="-Z",axis_up="Y",
                                bake_space_transform=True,mesh_smooth_type="FACE",
                                use_mesh_modifiers=True,use_triangles=True,add_leaf_bones=False,
                                bake_anim=False,path_mode="STRIP")
        assert path.stat().st_size > 0
        shapes = {obj.name:audit["Room_HALL" if group.startswith("Hall") else "Room_Y"]["objects"][obj.name]
                  for obj in objects}
        assets[group] = {
            "file":"FBX/"+filename,"roomId":"Room_HALL" if group.startswith("Hall") else "Room_Y",
            "unityRoomLocalPosition":[0,0,0],"unityRoomLocalRotationEuler":[0,0,0],
            "unityRoomPosition":[anchors[group].x,anchors[group].z,anchors[group].y],
            "meshCount":len(shapes),"triangles":sum(m["tris"] for m in shapes.values()),
            "slots":sorted({slot.name for obj in objects for slot in obj.material_slots}),
        }
        for obj in objects:
            obj.location += anchors[group]
    (OUT/"UnityHandoff.json").write_text(json.dumps({
        "levelId":layout["levelId"],"levelSource":str(LAYOUT.relative_to(REPO)),
        "roomLocalFBX":True,"parts":assets,
        "doorClearance":door_checks,"connections":layout["connections"],
        "materialRecipes":palette,
    },indent=2)+"\n")

if "--render" in sys.argv:
    # Preview replica of the existing Unity goal pad. Only the architectural corner inlays are exported.
    gx,gy,_ = xyz(layout["goal"]["center"])
    gw,gd,_ = xyz(layout["goal"]["size"])
    goal_preview = box("Hall", "Preview_RuntimeGoalPad", (gx,gy,.023), (gw*.92,gd*.92,.053), "Graphite", .025)
    plate = bpy.data.curves.new("Preview_RuntimeGoalLabel", "FONT")
    plate.body, plate.align_x, plate.size, plate.extrude = "EXIT", "CENTER", .58, .0006
    letters = bpy.data.objects.new("Preview_RuntimeGoalLabel", plate)
    preview.objects.link(letters)
    letters.location = anchors["Hall"]+Vector((gx,gy-.25,.055))
    letters.rotation_euler.z = math.pi
    plate.materials.append(materials["ExitInlay"])
    preview_dir = OUT/"Previews"
    preview_dir.mkdir(exist_ok=True)
    if "--quick" in sys.argv:
        SCENE.render.resolution_percentage = 57
        SCENE.cycles.samples = 10
    sources = {name:anchors["Shed"]+Vector(pos) for name,pos,*_ in standing_doors()}
    targets = {name:anchors["Hall"]+Vector(pos) for name,pos,*_ in wall_doors()}
    all_y = mesh_groups["Courtyard"]+mesh_groups["Shed"]+mesh_groups["ShedFrames"]
    all_h = mesh_groups["Hall"]+mesh_groups["HallFrames"]+[letters]

    def show(objects,lights):
        visible = set(objects+lights)
        for obj in all_y+all_h+court_lights+hall_lights:
            obj.hide_render = obj not in visible

    def render(path):
        SCENE.render.filepath = str(path)
        assert bpy.ops.render.render(write_still=True) == {"FINISHED"}

    for shot, cam in cameras.items():
        SCENE.camera = cam
        outside = shot.startswith(("01","02","04"))
        if shot.startswith(("01","02","04","06")):
            rear = shot.startswith("04")
            a,b = ("SHED_N","Socket_HALL_02") if rear else ("SHED_S","Socket_HALL_01")
            origin, dest = (sources[a],targets[b]) if outside else (targets[b],sources[a])
            real_location = cam.location.copy()
            cam.location += dest-origin
            if outside:
                show([o for o in all_h if not o.name.startswith(b)],hall_lights)
            else:
                show(mesh_groups["Courtyard"]+[o for o in mesh_groups["Shed"] if "Core" not in o.name]
                     + [o for o in mesh_groups["ShedFrames"] if not o.name.startswith(a)],court_lights)
            old_path = SCENE.render.image_settings.file_format
            SCENE.render.image_settings.file_format = "OPEN_EXR"
            SCENE.render.image_settings.color_depth = "32"
            pass_path = preview_dir/f".LinkedView_{shot}.exr"
            render(pass_path)
            SCENE.render.image_settings.file_format = old_path
            SCENE.render.image_settings.color_depth = "8"
            cam.location = real_location
            mat_ref = bpy.data.materials.new("Preview-only linked image")
            mat_ref.use_nodes = True
            n,l = mat_ref.node_tree.nodes,mat_ref.node_tree.links
            n.clear()
            tc = n.new("ShaderNodeTexCoord")
            im = n.new("ShaderNodeTexImage")
            im.image = bpy.data.images.load(str(pass_path),check_existing=False)
            im.extension = "EXTEND"
            em = n.new("ShaderNodeEmission")
            out = n.new("ShaderNodeOutputMaterial")
            l.new(tc.outputs["Window"],im.inputs["Vector"])
            l.new(im.outputs["Color"],em.inputs[0])
            l.new(em.outputs[0],out.inputs["Surface"])
            x,y,z = origin
            panel = bpy.data.meshes.new("Preview-only composition")
            panel.from_pydata([(x-1.1,y,z),(x+1.1,y,z),(x+1.1,y,z+2.2),(x-1.1,y,z+2.2)],[],[(0,1,2,3)])
            membrane = bpy.data.objects.new("Preview-only composition",panel)
            preview.objects.link(membrane)
            panel.materials.append(mat_ref)
            membrane.visible_shadow = membrane.visible_diffuse = membrane.visible_glossy = False
        show(all_y if outside else all_h,court_lights if outside else hall_lights)
        render(preview_dir/(shot+".png"))
        if shot.startswith(("01","02","04","06")):
            bpy.data.objects.remove(membrane,do_unlink=True)
            bpy.data.images.remove(im.image)
            pass_path.unlink()

if "--review" in sys.argv:
    if "--render" in sys.argv:
        mesh_groups["Hall"].remove(goal_preview)
    sys.path.insert(0,str(QA))
    import review_shots

    for label, groups in (("CourtyardShed",("Courtyard","Shed","ShedFrames")),("Hall",("Hall","HallFrames"))):
        names = [obj.name for group in groups for obj in mesh_groups[group]]
        review_shots.run(objects=names,out=str(OUT/f"QA_{label}_angles.png"),mode="random",
                         views=["front","three_quarter"],res=440)
    review_shots.run(objects=[o.name for o in mesh_groups["ShedFrames"] if o.name.startswith("SHED_S")],
                     out=str(OUT/"QA_Frames_wire.png"),mode="wire",views=["front","three_quarter"],res=440)

if "--export" in sys.argv:
    def signature(obj):
        graph = bpy.context.evaluated_depsgraph_get()
        evaluated = obj.evaluated_get(graph)
        mesh = evaluated.to_mesh()
        mesh.calc_loop_triangles()
        points = np.array([evaluated.matrix_world @ v.co for v in mesh.vertices])
        result = (len(mesh.loop_triangles), points.min(axis=0), points.max(axis=0),
                  {slot.material.name.split(".")[0] for slot in evaluated.material_slots})
        evaluated.to_mesh_clear()
        return result

    roundtrip = {}
    for group, asset in assets.items():
        bpy.context.view_layer.update()
        objects = [o for o in mesh_groups[group] if not o.name.startswith("Preview_")]
        expected = {ob.name:signature(ob) for ob in objects}
        before = set(bpy.data.objects)
        bpy.ops.import_scene.fbx(filepath=str(OUT/asset["file"]))
        bpy.context.view_layer.update()
        imported = [ob for ob in bpy.data.objects if ob not in before and ob.type=="MESH"]
        assert len(imported) == len(expected), (group, len(imported), len(expected))
        max_error = 0
        triangle_count = 0
        for ob in imported:
            name = ob.name.split(".")[0]
            got, lo, hi, slots = signature(ob)
            count, expected_lo, expected_hi, expected_slots = expected[name]
            offset = np.array(anchors[group])
            max_error = max(max_error,float(np.abs(lo-(expected_lo-offset)).max()),
                            float(np.abs(hi-(expected_hi-offset)).max()))
            # FBX importer preserves surface slots and evaluated triangle count.
            assert got == count and slots == expected_slots,(name,got,count,slots,expected_slots)
            triangle_count += got
        assert max_error < .0001,(group,max_error)
        roundtrip[group] = {"meshCount":len(imported),"triangles":triangle_count,
                            "maxLocalBoundsErrorM":max_error}
        for ob in imported:
            bpy.data.objects.remove(ob,do_unlink=True)
    (OUT/"FBXRoundtrip.json").write_text(json.dumps(roundtrip,indent=2)+"\n")
