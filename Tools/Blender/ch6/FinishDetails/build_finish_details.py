"""Build the Snow Inn edge details, water fittings and five quest keepsakes.

Run from the repository with Blender in background mode and pass --repo when
building outside the repository. All outputs are written beside this script.
Coordinates in the model use X east, Y north, Z up.
"""
import argparse
import json
import math
from pathlib import Path
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector


HERE = Path(__file__).resolve().parent
ARGS = argparse.ArgumentParser()
ARGS.add_argument("--repo", type=Path, default=HERE.parents[3])
ARGS.add_argument("--review", type=Path)
ARGS.add_argument("--qa-scripts", type=Path,
                  default=Path.home() / ".codex/plugins/cache/blender-agent-skills/blender-agent-skills/1.4.1/skills/blender-asset-qa/scripts")
opts = ARGS.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
sys.path.insert(0, str(opts.repo / "Tools/Blender/ch6/inn"))
sys.path.insert(0, str(opts.qa_scripts))
import igeom as geo
import qa_check
from review_shots import run as review

REWARDS = (
    ("c6.side.footprints.a", "BellPull", -.476),
    ("c6.side.shoji", "AndonScreen", -.238),
    ("c6.side.snow", "SnowTray", 0),
    ("c6.side.steam", "SteamBowl", .238),
    ("c6.side.footprints.b", "PairedTallies", .476),
)

# Hex colors describe sRGB. Blender's Principled BSDF expects linear values.
PALETTE = {
    "Crust": ("#CBD9E3", .26, 0), "PackedSnow": ("#ADBECB", .33, 0),
    "IceBlue": ("#8CB9CC", .61, 0), "IceSilver": ("#C4DDE6", .52, 0),
    "WetBasalt": ("#202A32", .63, 0), "Basalt": ("#414852", .26, 0),
    "Iron": ("#393E42", .37, .55), "DarkIron": ("#242C31", .22, .35),
    "Bronze": ("#946A39", .47, .72), "BrassEdge": ("#CEAA62", .47, .70),
    "Cedar": ("#8F6449", .28, 0), "CedarCut": ("#AB825B", .24, 0),
    "Paper": ("#DDC395", .28, 0), "Glaze": ("#6E9D8F", .58, 0),
    "Clay": ("#73574B", .23, 0), "Cord": ("#8F4441", .21, 0),
}


def linear(channel):
    c = int(channel, 16) / 255
    return c / 12.92 if c <= .04045 else ((c + .055) / 1.055) ** 2.4


def material(key):
    color, smooth, metal = PALETTE[key]
    rgba = tuple(linear(color[i:i+2]) for i in (1, 3, 5)) + (1,)
    mat = bpy.data.materials.new("M_FD_" + key)
    mat.diffuse_color = rgba
    pbr = next(node for node in mat.node_tree.nodes if node.type == "BSDF_PRINCIPLED")
    pbr.inputs["Base Color"].default_value = rgba
    pbr.inputs["Metallic"].default_value = metal
    pbr.inputs["Roughness"].default_value = 1 - smooth
    return mat


def group(name, room, anchor):
    result = bpy.data.collections.new(name)
    bpy.context.scene.collection.children.link(result)
    groups[name] = (result, room, Vector(anchor))
    return result


def build(collection, buf, bevel=0):
    col, _, anchor = groups[collection]
    mesh = bpy.data.meshes.new(buf.name)
    mesh.from_pydata(buf.verts, [], buf.faces)
    mesh.update()
    index = list(dict.fromkeys(buf.keys))
    for key in index:
        mesh.materials.append(materials[key])
    uv = mesh.uv_layers.new(name="UV0")
    for face, key in zip(mesh.polygons, buf.keys):
        face.material_index = index.index(key)
        axis = max(range(3), key=lambda i: abs(face.normal[i]))
        a, b = ((1, 2), (0, 2), (0, 1))[axis]
        for loop in face.loop_indices:
            p = mesh.vertices[mesh.loops[loop].vertex_index].co
            uv.data[loop].uv = (p[a], p[b])
    obj = bpy.data.objects.new(buf.name, mesh)
    col.objects.link(obj)
    obj.location = anchor
    if bevel:
        mod = obj.modifiers.new("Soft edges", "BEVEL")
        mod.width = bevel
        mod.segments = 2
        mod.harden_normals = True
    return obj


def boxes(collection, name, items, bevel=0):
    buf = geo.Buf(name)
    for center, size, key in items:
        geo.box(buf, center, size, key)
    return build(collection, buf, bevel)


def patch(buf, x, y, z, length, width, rise, key):
    """A shallow, closed patch. Its buried edge follows the gritted walking surface."""
    outline = [(-.5,-.14), (-.38,-.4), (-.05,-.5), (.37,-.36), (.5,-.06),
               (.31,.34), (-.07,.5), (-.4,.35)]
    bottom = [(x+a*width, y+b*length, z-.009) for a,b in outline]
    top = [(x+a*width*.83, y+b*length*.86, z+rise*(.60+.22*math.sin(i*1.8)))
           for i,(a,b) in enumerate(outline)]
    center = (x, y, z+rise)
    buf.poly(bottom, key, (0,0,-1))
    for i in range(len(outline)):
        j = (i+1) % len(outline)
        buf.poly([bottom[i], bottom[j], top[j], top[i]], key)
        buf.poly([top[i], top[j], center], key, (0,0,1))


def profile(buf, x, y, rings, key, segs=20, caps=True):
    """Revolve an ordered closed cross section, or cap an open outer profile."""
    rows = [[(x+r*math.cos(i*math.tau/segs), y+r*math.sin(i*math.tau/segs), z)
             for i in range(segs)] for r,z in rings]
    pairs = list(zip(rows, rows[1:]))
    if caps:
        buf.poly(rows[0], key, (0,0,-1))
        buf.poly(rows[-1], key, (0,0,1))
    else:
        pairs.append((rows[-1], rows[0]))
    for low, high in pairs:
        for i in range(segs):
            j = (i+1) % segs
            buf.poly([low[i],low[j],high[j],high[i]], key)


def rod(buf, start, end, radius, key, segments=8):
    start, end = Vector(start), Vector(end)
    delta = end-start
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=segments,
                          radius1=radius, radius2=radius, depth=delta.length)
    rotation = Vector((0,0,1)).rotation_difference(delta.normalized()).to_matrix().to_4x4()
    geo.bm_into(buf, bm, Matrix.Translation((start+end)/2) @ rotation, key)
    bm.free()


def ledge_crest():
    """Use the opening's existing mountain plaque on the player-facing side of the exit."""
    source = next((opts.repo / "Tools/Blender/parts").rglob("SM_SnowInn_MountainGateRearPlaque.blend"))
    collection, _, anchor = groups["LedgeCrest"]
    pose = Matrix.Translation(anchor + Vector((2.823, 0, 2.465))) @ Matrix.Rotation(-math.pi/2, 4, "Z")
    with bpy.data.libraries.load(str(source)) as (src, dst):
        dst.objects = src.objects
    for obj in dst.objects:
        if obj is None or obj.type != "MESH":
            continue
        collection.objects.link(obj)
        obj.name = "LEDGE_InsideCrest_" + obj.name
        obj.matrix_world = pose @ obj.matrix_world


def snow_edges():
    rng = random.Random(601)
    gate = geo.Buf("GATE_PackedSnowAlongFlags")
    for side in (-1, 1):
        for i in range(11):
            x = side*(1.115 + rng.uniform(-.045,.068))
            patch(gate, x, -5.6+i*1.01+rng.uniform(-.13,.13), -.014,
                  rng.uniform(.34,.75), rng.uniform(.22,.47), rng.uniform(.020,.041),
                  "PackedSnow" if i % 3 else "Crust")
    build("GateEdge", gate)

    drip = geo.Buf("YARD_IceUnderSnowEave")
    for side, positions in ((-1,(-1.49,-1.35,-.93,-.44,-.33,.88,1.38)),
                            (1,(-1.54,-1.36,-1.29,-.56,.46,1.02,1.49))):
        for i, offset in enumerate(positions):
            x = side*(.405 + rng.uniform(-.022,.016))
            y = 2+offset
            length = rng.uniform(.075,.204)
            tip = 2.758-length
            profile(drip, x, y, ((.0015,tip),(.007,tip+length*.56),(.013,2.743),(.018,2.773)),
                    "IceBlue" if i%3 else "IceSilver", 8)
    build("YardEdge", drip)

    low = geo.Buf("POND_WetLowWindowSill")
    for i, span in enumerate(((-.91,-.38),(-.31,.31),(.44,.86),(1,1.43),(1.53,1.86))):
        start,end = span
        patch(low, -8.028+i*.006, (start+end)*.5, .842,
              end-start, .129, .0065, "WetBasalt")
    build("PondEdge", low)

    steps = geo.Buf("DESCENT_PackedTreadMargins")
    for run, (y,z) in enumerate(((7.8,0),(3.12,-1.08),(-1.56,-2.16))):
        for i in range(6):
            for side in (-1, 1):
                if (i+run+(side>0))%5 == 0:
                    continue
                patch(steps, side*(1.114+rng.uniform(-.015,.043)), y-(i+.52)*.38, z-i*.18-.008,
                      .20+rng.random()*.108, .14+rng.random()*.11, .022+rng.random()*.019,
                      "PackedSnow" if i%3 else "Crust")
    build("DescentEdge", steps)


def water_fittings():
    # Catch snowmelt under the gallery edge. The buried feed emerges in the coping of pool A.
    gutter = [((-3.60,4.48,5.13),(3.05,.265,.067),"Cedar"),
              ((-3.60,4.337,5.198),(3.052,.052,.183),"Iron"),
              ((-3.60,4.617,5.194),(3.054,.081,.172),"Iron")]
    for x in (-5.09,-2.11):
        gutter.append(((x,4.473,5.203),(.064,.232,.164),"CedarCut"))
    for x in (-4.88,-4.29,-2.91,-2.30):
        gutter.append(((x,4.612,5.101),(.048,.379,.054),"DarkIron"))
    boxes("PondWater", "POND_SnowmeltGutter", gutter, .011)
    pipe = geo.Buf("POND_GutterDownpipe")
    rod(pipe, (-3.60,4.48,5.151),(-3.60,4.48,4.985), .058,"Iron",12)
    rod(pipe, (-3.60,4.48,4.993),(-3.60,5.307,4.818), .039,"DarkIron",12)
    rod(pipe, (-3.60,5.305,4.846),(-3.60,5.305,4.694), .049,"Iron",12)
    build("PondWater", pipe)

    spout = [((-3.6,4.135,1.074),(.29,.25,.35),"Basalt"),
             ((-3.6,3.874,1.173),(.219,.58,.077),"WetBasalt")]
    for side in (-1,1):
        spout.append(((-3.6+side*.106,3.873,1.227),(.039,.571,.116),"Basalt"))
    spout.extend([((-3.60,3.633,1.276),(.238,.101,.060),"Iron"),
                  ((-3.60,3.637,1.215),(.149,.103,.026),"DarkIron")])
    boxes("PondWater", "POND_A_StoneFeedSpout", spout, .008)

    # Opposite banks share the same grate pattern. The transfer happens below the deck, away from the hatch.
    for pool, x, sign in (("A",-2.974,-1),("B",2.974,1)):
        frame = []
        for y in (2.359,2.941):
            frame.append(((x,y,.212),(.095,.062,.373),"Iron"))
        for z in (.056,.368):
            frame.append(((x,2.648,z),(.098,.540,.061),"Iron"))
        frame.append(((x-sign*.018,2.648,.212),(.057,.526,.254),"DarkIron"))
        for z in (.111,.180,.249,.318):
            frame.append(((x+sign*.020,2.648,z),(.066,.543,.021),"Iron"))
        boxes("PondWater", f"POND_{pool}_TransferGrille", frame, .007)


def bell_pull():
    shell = geo.Buf("BellPull_HollowBronzeBell")
    profile(shell,0,0,((.084,0),(.081,.013),(.067,.036),(.058,.082),(.049,.109),
                       (.027,.125),(.015,.126),(.015,.111),(.044,.101),(.051,.078),
                       (.06,.033),(.071,.01),(.071,0)), "Bronze", 24, False)
    build("BellPull", shell, .0012)
    trim = geo.Buf("BellPull_CrownAndBand")
    profile(trim,0,0,((.080,.014),(.080,.019),(.076,.024),(.072,.024),(.072,.014)),"BrassEdge",24,False)
    profile(trim,0,0,((.017,.106),(.017,.138),(.025,.142),(.025,.166),(.019,.171)),"CedarCut",16)
    build("BellPull", trim)


def andon_screen():
    frame = [((0,0,.011),(.187,.081,.022),"CedarCut"), ((0,0,.186),(.169,.032,.019),"CedarCut")]
    for x in (-.074,.074):
        frame.append(((x,0,.103),(.019,.034,.170),"Cedar"))
    for x in (-.050,0,.050):
        frame.append(((x,-.008,.101),(.005,.016,.157),"Cedar"))
    for z in (.067,.126):
        frame.append(((0,-.0095,z),(.137,.022,.006),"Cedar"))
    frame.append(((0,.0105,.101),(.149,.018,.158),"Paper"))
    boxes("AndonScreen", "AndonScreen_HinokiLattice", frame, .0017)
    detail = geo.Buf("AndonScreen_Diamond")
    points = [(0,-.019,.146),(.029,-.019,.113),(0,-.019,.081),(-.029,-.019,.113)]
    for start,end in zip(points,points[1:]+points[:1]):
        rod(detail,start,end,.0035,"CedarCut",6)
    build("AndonScreen",detail)


def snow_tray():
    b = geo.Buf("SnowTray_OpenHopper")
    outline = [(-.073,-.041),(.073,-.041),(.073,.041),(-.073,.041)]
    outer_low = [(x*.75,y*.72,.007) for x,y in outline]
    outer_top = [(x,y,.091) for x,y in outline]
    inner_top = [(x*.82,y*.74,.091) for x,y in outline]
    inner_low = [(x*.63,y*.52,.025) for x,y in outline]
    b.poly(outer_low,"Cedar",(0,0,-1))
    b.poly(inner_low,"CedarCut",(0,0,1))
    for low,high,key in ((outer_low,outer_top,"Cedar"),(outer_top,inner_top,"CedarCut"),
                         (inner_top,inner_low,"Cedar")):
        for i in range(4):
            j=(i+1)%4
            b.poly([low[i],low[j],high[j],high[i]],key)
    build("SnowTray",b,.002)
    boxes("SnowTray","SnowTray_Skids",[((0,y,.004),(.122,.011,.008),"DarkIron") for y in (-.022,.022)],.001)
    handle=geo.Buf("SnowTray_ArchHandle")
    path=[(-.069,0,.073),(-.071,0,.106),(-.047,0,.142),(.047,0,.142),(.071,0,.106),(.069,0,.073)]
    for start,end in zip(path,path[1:]):
        rod(handle,start,end,.006,"Iron")
    build("SnowTray",handle)


def steam_bowl():
    cup = geo.Buf("SteamBowl_GlazedBody")
    profile(cup,0,0,((.044,0),(.050,.011),(.066,.019),(.085,.048),(.088,.069),(.084,.079),(.078,.080),
                    (.075,.065),(.064,.035),(.046,.018),(.036,.018),(.036,0)),"Glaze",24,False)
    build("SteamBowl",cup,.0016)
    lid = geo.Buf("SteamBowl_ClayLidAndKnob")
    profile(lid,0,0,((.075,.071),(.087,.076),(.085,.088),(.065,.101),(.036,.113),(.012,.115)),"Clay",24)
    profile(lid,0,0,((.013,.111),(.014,.119),(.02,.125),(.02,.134),(.012,.141)), "Glaze",16)
    build("SteamBowl",lid,.0015)
    rim = geo.Buf("SteamBowl_WipedGlazeRim")
    profile(rim,0,0,((.085,.064),(.089,.064),(.089,.069),(.085,.073)),"CedarCut",24,False)
    build("SteamBowl",rim)


def tallies():
    buf=geo.Buf("PairedTallies_PressPlateTokens")
    for x, angle in ((-.058,-.24),(.061,.35)):
        rotation=Matrix.Rotation(angle,3,"Z")
        geo.box(buf,(x,0,.008),(.072,.135,.016),"Bronze",rot=rotation)
        for yy in (-.040,.021):
            center=Vector((x,0,.017))+rotation@Vector((0,yy,0))
            geo.box(buf,center,(.052,.008,.005),"BrassEdge",rot=rotation)
    build("PairedTallies",buf,.0010)
    cord=geo.Buf("PairedTallies_BraidedTie")
    path=[(-.053,.046,.016),(-.039,.058,.028),(0,.064,.043),(.036,.061,.029),(.059,.055,.016)]
    for start,end in zip(path,path[1:]):
        rod(cord,start,end,.0048,"Cord")
    build("PairedTallies",cord)


HOST_SURFACES = {
    "GateEdge": "Separate patches sit in the approach flagstone and snowbed.",
    "YardEdge": "Each icicle attaches to the standing door's existing roof.",
    "PondEdge": "Each wet patch sits on the existing low-window sill.",
    "PondWater": "The high gutter and low spout attach to separate parts of the bath; water runs below the deck.",
    "DescentEdge": "Each patch sits on the outside edge of an existing tread.",
}


def export_all():
    folder = HERE / "FBX"
    folder.mkdir(exist_ok=True)
    entries = {}
    asset_qa = {}
    layer = bpy.context.view_layer
    bpy.ops.object.select_all(action="DESELECT")
    for name,(collection,room,anchor) in groups.items():
        objects = list(collection.objects)
        for obj in objects:
            obj.location -= anchor
            obj.select_set(True)
        layer.objects.active = objects[0]
        layer.update()
        blend_opts = dict(use_selection=True, object_types={"MESH"}, use_mesh_modifiers=True,
                          global_scale=1, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
                          axis_forward="-Z", axis_up="Y", bake_space_transform=True, use_triangles=True,
                          add_leaf_bones=False, mesh_smooth_type="FACE", bake_anim=False, path_mode="STRIP")
        filename = "SM_FD_" + name + ".fbx"
        artifact = folder / filename
        bpy.ops.export_scene.fbx(filepath=str(artifact), **blend_opts)
        if artifact.stat().st_size == 0:
            raise ValueError(f"Empty FBX: {artifact}")
        depsgraph = bpy.context.evaluated_depsgraph_get()
        tris = 0
        points = []
        for obj in objects:
            ev = obj.evaluated_get(depsgraph)
            mesh = ev.to_mesh()
            mesh.calc_loop_triangles()
            tris += len(mesh.loop_triangles)
            points.extend(tuple(ev.matrix_world @ Vector(p)) for p in ev.bound_box)
            ev.to_mesh_clear()
        width, depth, height = [(max(values)-min(values)) for values in zip(*points)]
        entries[name] = {"file": "FBX/"+filename, "room": room, "unityDimensions": [round(width,4),round(height,4),round(depth,4)],
                         "meshCount": len(objects), "triangles": tris}
        report = qa_check.run(objects=[obj.name for obj in objects], profile="game", eps=.0006, tol=.025)
        if name in HOST_SURFACES:
            separated = [e for e in report["errors"] if e.startswith("floating/detached part")]
            if separated:
                report["expectedSeparateIslands"] = {"reason": HOST_SURFACES[name], "findings": separated}
                report["errors"] = [e for e in report["errors"] if e not in separated]
                report["pass"] = not report["errors"]
        asset_qa[name] = report
        for obj in objects:
            obj.location += anchor
            obj.select_set(False)
        layer.update()
    return entries, asset_qa


bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.context.scene.unit_settings.system = "METRIC"
materials = {key:material(key) for key in PALETTE}
groups = {}
group("GateEdge", "Room_GATE", (0,-40,0))
group("YardEdge", "Room_YARD", (0,0,0))
group("PondEdge", "Room_POND", (0,40,0))
group("PondWater", "Room_POND", (0,40,0))
group("DescentEdge", "Room_DESCENT", (-40,140,0))
group("LedgeCrest", "Room_LEDGE", (-13.5,40.5,1.6))
for _,name,offset in REWARDS:
    group(name,"Room_LEDGE",(-13.5-2.01+offset,40.5-1.91,1.6+.378))

snow_edges()
water_fittings()
ledge_crest()
bell_pull()
andon_screen()
snow_tray()
steam_bowl()
tallies()
entries, asset_qa = export_all()
(HERE / "MeshQA.json").write_text(json.dumps(asset_qa,indent=2)+"\n")
for egg,name,offset in REWARDS:
    entries[name].update({"eggId": egg, "eggLook": "EggLook_"+egg, "displayLook": "EggDisplayLook_"+egg,
                          "ledgePositionUnityLocal": [round(-2.01+offset,3),.378,-1.91]})
borrowed_recipes = json.loads((opts.repo / "Tools/Blender/ch6/PondToMountainGate/UnityHandoff.json").read_text())["materialRecipes"]
recipes = {"M_FD_"+key:{"baseColorSRGB":col,"smoothness":smooth,"metallic":metal}
           for key,(col,smooth,metal) in PALETTE.items()}
for obj in groups["LedgeCrest"][0].objects:
    for slot in obj.material_slots:
        name = slot.material.name.split(".")[0]
        if name in borrowed_recipes:
            recipes[slot.material.name] = borrowed_recipes[name]
(HERE / "UnityHandoff.json").write_text(json.dumps({"parts": entries, "materialRecipes": recipes,
                                                      "unityLocalYawDegrees": 180},indent=2)+"\n")
bpy.context.preferences.filepaths.save_version = 0
bpy.ops.wm.save_as_mainfile(filepath=str(HERE / "SnowInnFinishDetails.blend"))
if opts.review:
    opts.review.mkdir(exist_ok=True, parents=True)
    names = [obj.name for _,name,_ in REWARDS for obj in groups[name][0].objects]
    for mode in ("material","wire"):
        review(objects=names, mode=mode, out=str(opts.review / f"Rewards_{mode}.png"),
               views=["front","three_quarter"], res=512)
