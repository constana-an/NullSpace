"""Video-based model of the collaboration's opera house, in metres."""

import json
import math
import sys
from collections import defaultdict
from pathlib import Path

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.geometry import tessellate_polygon

sys.path.insert(0, str(Path(__file__).resolve().parent))
import landing_surfaces
import stage_surfaces
import box_fascia
import right_curtain
import moon_scenery
import green_salon
import scenery_store
import backstage_finish
import fly_rig
import chapter_finish
import close_pit
import close_stair
import room_finish
import transition_finish
import box_interior
import ticket_office
import buffet_seating
import right_wing_work
import open_seat_numbers
import opera_rake
import upper_box_seats
import box_samples
import final_details
import entry_finish
import backstage_lighting

ARGS = sys.argv[sys.argv.index("--") + 1:]
OUT = Path(ARGS[0]).resolve()
OUT.mkdir(parents=True, exist_ok=True)
TEX = OUT / "Textures"
TEX.mkdir(exist_ok=True)
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
SOURCE = Path(__file__).resolve().parent
sculpture_library = SOURCE / "C7_LandingSculpture.blend"
if not sculpture_library.is_file():
    raise FileNotFoundError(f"Missing landing sculpture library: {sculpture_library}")
scene.unit_settings.system = "METRIC"
bpy.context.preferences.filepaths.save_version = 0


def collection(name):
    obj = bpy.data.collections.new(name)
    scene.collection.children.link(obj)
    return obj


fo = collection("01_GrandFoyer")
ga = collection("02_FoyerMezzanine")
hh = collection("03_Stalls")
bo = collection("04_PrivateBoxes")
ro = collection("05_Vault")
st = collection("06_Stage")
se = collection("07_SalonsAndService")
pu = collection("08_PublicAmenities")
street = collection("09_StreetBeyondGate")
an = collection("10_EastPublicAnnex")
ks = collection("11_SceneryStore")
gr = collection("12_GalleryAmenities")
pa = collection("13_CirculationFinish")
ph = collection("99_Collision")
look = collection("90_Preview")
zones = (fo, ga, hh, bo, ro, st, se, pu, street, an, ks, gr, pa)

palette = {
    "Ivory": ("C4AB81", 0, .58, "", 0),
    "Plaster": ("8C9180", 0, .73, "Plaster", 0),
    "Lime": ("CEC2A9", 0, .48, "Lime", 0),
    "Floor": ("CBC4B5", 0, .36, "Stone", 0),
    "StairStone": ("B9AB98", 0, .57, "CourtStone", .015),
    "PatinatedTrim": ("8B6641", .44, .53, "Gold", .012),
    "Black": ("201A1D", 0, .5, "", 0),
    "Brass": ("C29660", .59, .37, "Gold", 0),
    "Gold": ("DDB679", .48, .39, "Gold", 0),
    "Marble": ("A1694D", 0, .30, "Marble", 0),
    "Wood": ("9E5D3F", 0, .42, "Wood", 0),
    "Red": ("791124", 0, .75, "Velvet", 0),
    "Curtain": ("B32C42", 0, .77, "Velvet", 0),
    "ValanceVelvet": ("A54746", 0, .79, "Damask", .02),
    "ValanceShadow": ("692932", 0, .82, "Velvet", .008),
    "StageWood": ("A06B48", 0, .61, "StageOak", .065),
    "Parquet": ("96664C", 0, .59, "Parquet", .072),
    "Crimson": ("9E1E38", 0, .72, "Velvet", 0),
    "Damask": ("E4BCB5", 0, .74, "Damask", 0),
    "Green": ("FFFFFF", 0, .73, "GreenWall", 0),
    "DressingWallpaper": ("FFFFFF", 0, .73, "DressingWallpaper", 0),
    "Carpet": ("8B3640", 0, .83, "Carpet", 0),
    "RunnerVelvet": ("EBD6C3", 0, .87, "StallsRunner", .032),
    "GalleryWalnut": ("82604A", 0, .52, "Wood", .018),
    "GalleryPaint": ("777B70", 0, .71, "Plaster", .020),
    "GalleryMirror": ("AAB6B1", .41, .31, "DressingGlass", .092),
    "Clerestory": ("CBC2A3", 0, .47, "Window", .22),
    "WorkOak": ("75553F", 0, .55, "Wood", .083),
    "PitFelt": ("332229", 0, .86, "Velvet", .075),
    "ScorePaper": ("E6D4A0", 0, .72, "Plaster", .16),
    "MirrorGlass": ("ACB7B3", .51, .17, "DressingGlass", .22),
    "VanityMirrorPane": ("EBE9E0", 1, .085, "", 0),
    "VanityOpal": ("FFF0DA", 0, .49, "", .82),
    "CallBaize": ("44544B", 0, .89, "ScenicLinen", 0),
    "CallInk": ("292320", 0, .84, "", 0),

    "Porcelain": ("DAD1B2", 0, .26, "Lime", .045),
    "ServiceTiles": ("DDD5BD", 0, .39, "ServiceTiles", .037),
    "ExteriorStone": ("B0AFA8", 0, .73, "CourtStone", .021),
    "StreetBrick": ("746D6F", 0, .77, "CourtStone", .012),
    "StreetSlate": ("384559", .02, .66, "CourtStone", .024),
    "StreetPaving": ("575F6D", 0, .64, "CourtStone", .013),
    "StreetGlass": ("CF9B59", .10, .46, "Window", .62),
    "StreetDarkGlass": ("303949", .08, .50, "Window", .11),
    "CloakBlue": ("535F63", 0, .83, "Velvet", .045),
    "CloakBrown": ("94714C", 0, .83, "Velvet", .045),
    "Lamp": ("FFE3B0", 0, .26, "", 3.1),
    "Crystal": ("7492A6", .59, .21, "", .06),
    "CutGlass": ("A1B9CB", .51, .17, "", .19),
    "ChandelierFlame": ("FFEBC0", 0, .33, "", 1.60),
    "ScenicGlass": ("9FAD91", .05, .56, "ScenicGlass", .21),
    "ScenicIron": ("565E67", .43, .49, "Plaster", .07),
    "FlyMask": ("303C43", 0, .83, "Plaster", .095),
    "ApronOak": ("99603F", 0, .43, "Wood", .105),
    "DomeFresco": ("FFFFFF", 0, .72, "DomeFresco", .68),
    "VaultMoulding": ("C7AB7D", .21, .56, "Gold", .045),
    "CarvedOak": ("A77946", 0, .53, "Gold", .048),
    "ReliefLeaf": ("D1A871", .28, .46, "Gold", .045),
    "Enamel": ("283D44", .33, .40, "Plaster", .10),
    "CapitalIvory": ("CDB58E", 0, .63, "Lime", .045),
    "SilkGold": ("C59A52", .43, .46, "Gold", .10),
    "Sky": ("FFFFFF", 0, .79, "Backdrop", 1.18),
    "Fresco": ("FFFFFF", 0, .72, "Fresco", .19),
    "Painting": ("FFFFFF", 0, .65, "Painting", .12),
}


palette.update(landing_surfaces.FINISHES)
palette.update(stage_surfaces.FINISHES)
palette.update(box_fascia.FINISHES)
palette.update(right_curtain.FINISHES)
palette.update(moon_scenery.FINISHES)
palette.update(green_salon.FINISHES)
palette.update(scenery_store.FINISHES)
palette.update(backstage_finish.FINISHES)
palette.update(room_finish.FINISHES)
palette.update(transition_finish.FINISHES)
palette.update(box_interior.FINISHES)
palette.update(ticket_office.FINISHES)
palette.update(buffet_seating.FINISHES)
palette.update(right_wing_work.FINISHES)
palette.update(entry_finish.COFFER_FINISH)
palette[open_seat_numbers.FINISH] = open_seat_numbers.MATERIAL
palette["FinalTicketGlass"] = ("BBCECA", 0, .26, "", 0)
emission_textures = {**moon_scenery.EMISSION_TEXTURES, **transition_finish.EMISSION_TEXTURES}
palette.update(fly_rig.FINISHES)
normal_strength = {**landing_surfaces.NORMAL_STRENGTH, **stage_surfaces.NORMAL_STRENGTH,
                   **box_fascia.NORMAL_STRENGTH, **right_curtain.NORMAL_STRENGTH,
                   **moon_scenery.NORMAL_STRENGTH, **green_salon.NORMAL_STRENGTH}
palette["RehearsalScore"] = close_pit.FINISH
palette["HandrailWalnut"] = close_stair.FINISH
normal_strength["HandrailWalnut"] = close_stair.NORMAL_STRENGTH
normal_strength.update(room_finish.NORMAL_STRENGTH)
normal_strength.update(box_interior.NORMAL_STRENGTH)
normal_strength.update(ticket_office.NORMAL_STRENGTH)
normal_strength.update(buffet_seating.NORMAL_STRENGTH)
palette["LandingLamp"] = ("FFE1A7", 0, .28, "", 1.45)


def linear(c):
    return c / 12.92 if c < .04045 else ((c + .055) / 1.055) ** 2.4


def bitmap(name, values):
    if values.ndim == 2:
        values = np.repeat(values[:, :, None], 3, axis=2)
    height, width = values.shape[:2]
    pixels = np.ones((height, width, 4), dtype=np.float32)
    channels = values.shape[2]
    pixels[:, :, :channels] = np.clip(values, 0, 1)
    img = bpy.data.images.new("T_Opera_" + name, width, height, alpha=channels == 4)
    img.alpha_mode = "CHANNEL_PACKED"
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(pixels.ravel())
    img.filepath_raw = str(TEX / ("T_Opera_" + name + ".png"))
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def texture_set():
    res = 512
    t, s = np.mgrid[0:res, 0:res] * (math.tau / res)
    random = np.random.default_rng(72)
    fine = random.normal(0, .029, s.shape)
    flow = np.sin(s + np.sin(t * 2) * .36 + .23 * np.sin(3 * t + 2 * s))
    flow += .36 * np.sin(4 * s - 3 * t) + .23 * np.sin(9 * t + 7 * s)
    mottle = .06 * np.sin(3 * s + 2 * t) * np.sin(2 * s - 4 * t) + .046 * np.cos(7 * t - 11 * s)
    marble = np.exp(-abs(flow - .21) * 16) + .48 * np.exp(-abs(flow + .52) * 28)
    base = .23 + .145 * (flow + 1) + fine
    bitmap("Marble", np.dstack((base + .59 * marble, base * .75 + .49 * marble,
                               base * .63 + .33 * marble)))
    marble_lite = .91 + .036 * mottle - .15 * np.exp(-abs(flow) * 26) + fine * .34
    bitmap("Stone", marble_lite)
    ky, kx = np.meshgrid(np.fft.fftfreq(res), np.fft.fftfreq(res), indexing="ij")
    speck = random.normal(0, 1, s.shape)
    raw = np.fft.fft2(speck)
    mottled_plaster = np.fft.ifft2(raw * np.exp(-4000 * (kx*kx + ky*ky))).real
    mottled_plaster /= mottled_plaster.std()
    bitmap("Plaster", .92 + .029 * mottled_plaster + fine * .47)
    bitmap("Lime", .94 + .017 * mottled_plaster + fine * .31)
    fine_mineral = .009*np.sin(59*t-41*s) + .006*np.cos(97*s+63*t)
    grain = .84 + .013*mottled_plaster + fine_mineral + fine*.36
    bitmap("CourtStone", np.dstack((grain,grain*.986,grain*.973)))
    wood = np.sin(41 * s + .52 * np.sin(2 * t) + .35 * np.sin(3 * t + s * 4))
    wood += .31 * np.sin(87 * s + 3 * np.sin(t + s))
    timber = .70 + .085 * wood + .08 * np.sin(8 * s) + fine
    bitmap("Wood", np.dstack((timber, timber * .85, timber * .75)))
    # Fine oak grain runs along the stage planks with staggered end joints.
    anisotropic = np.fft.ifft2(raw * np.exp(-(1850*kx*kx + 22*ky*ky))).real
    anisotropic /= anisotropic.std()
    board = t * (6 / math.tau)
    lane = np.floor(board)
    between = np.minimum(board-lane, lane+1-board)
    end = (s/math.tau + lane*.381966) % 1
    stage_tone = .73 + .027*anisotropic + fine*.32 + .05*np.sin(lane*7.7)
    stage_tone -= .16*np.exp(-between*34)
    stage_tone -= .12*np.exp(-np.minimum(end,1-end)*180)
    bitmap("StageOak", np.dstack((stage_tone,stage_tone*.92,stage_tone*.83)))

    # Alternating chevrons read at room scale with thin gaps between short boards.
    run = s*(4/math.tau)
    column = np.floor(run)
    phase = run-column
    diagonal = t*(9/math.tau) + 2.25*np.minimum(phase,1-phase)*2
    slat = np.floor(diagonal)
    inset = np.minimum(diagonal-slat, slat+1-diagonal)
    parquet = .74 + .047*np.sin(slat*4.81+column*2.31) + .020*anisotropic + fine*.28
    parquet -= .22*np.exp(-inset*34) + .08*np.exp(-np.minimum(phase,1-phase)*62)
    bitmap("Parquet", np.dstack((parquet,parquet*.91,parquet*.82)))
    velvet = np.sin(s * 140 + np.sin(t * 6) * .4) * np.cos(t * 139)
    bitmap("Velvet", .87 + .04 * velvet + .037 * np.cos(s * 17 + t * 6) + fine * .54)
    v2 = np.sin(t * 2)
    leaflet = np.cos(3 * s + 2 * v2) * np.cos(5 * t) + .55 * np.cos(5 * s - 3.3 * v2)
    ornament = np.exp(-((leaflet - .81) * 3.5) ** 2)
    floral = .45 + .38 * ornament + .09 * np.cos(2 * s) * np.cos(3 * t) + fine
    bitmap("Damask", np.dstack((floral + .13, floral + .07, floral)))
    rug = .49 + .34 * ornament + mottle + fine + .05 * velvet
    bitmap("Carpet", np.dstack((rug * 1.04, rug * .94, rug * .83)))

    # One length of the runner repeats along the route, with selvedges across its width.
    u,v=s/math.tau,t/math.tau
    pattern=np.zeros_like(u)
    for center_u,center_v,size in ((.5,.25,1),(.5,.75,1),(.23,.5,.62),(.77,.5,.62),
                                  (.23,0,.62),(.77,0,.62),(.23,1,.62),(.77,1,.62)):
        dx=(u-center_u)/(.143*size)
        dy=(v-center_v)/(.152*size)
        distance=np.hypot(dx,dy)
        angle=np.arctan2(dy,dx)
        petal=.69+.24*np.cos(8*angle)
        floral=np.exp(-((distance-petal)*12)**2)+.35*np.exp(-(distance*6)**2)
        outer=.70*np.exp(-((distance-1.14)*25)**2)
        pattern=np.maximum(pattern,floral+outer)
    edge=np.abs(u-.5)
    braid=(.45+.55*np.cos(36*math.tau*v + 35*np.abs(edge-.426)))
    trim=.87*np.exp(-((edge-.342)*135)**2)+.39*np.exp(-((edge-.470)*175)**2)
    trim+=.89*np.exp(-((edge-.417)*52)**2)*braid**2
    small=.3*np.maximum(np.cos(16*math.tau*u)*np.cos(10*math.tau*v)-.64,0)
    motif=np.clip(np.maximum(pattern*(edge<.335)+small,trim),0,1)[...,None]
    red=np.array([.435,.123,.174])+(fine*.43+.018*velvet)[...,None]
    gold_fibre=np.array([.829,.561,.343])
    bitmap("StallsRunner", red*(1-motif)+gold_fibre*motif)
    bitmap("Gold", .85 + mottle + fine + .018 * np.sin(89 * s + np.sin(2 * t)))
    bitmap("Window", .87 + .05 * np.sin(2 * s - t) + .062 * np.cos(3 * t) + fine * .24)
    mirror = .24 + .14*np.sin(t*.36) + .073*np.cos(t+s*.4)
    bitmap("DressingGlass", np.dstack((mirror*.86,mirror*.95,mirror+fine*.11)))
    a, b = s/math.pi, t/math.pi
    parity = (np.floor(a)+np.floor(b)) % 2
    gap = np.minimum(np.abs(a-np.rint(a)),np.abs(b-np.rint(b)))
    joints = .42*np.exp(-gap*105)
    stone_tiles = .82-.22*parity+.055*mottled_plaster/3+fine*.34-joints
    bitmap("ServiceTiles", np.dstack((stone_tiles,stone_tiles*.98,stone_tiles*.91)))


texture_set()
close_pit.manuscript(bitmap)
close_stair.maps(bitmap)
room_finish.maps(bitmap)
transition_finish.maps(bitmap)
box_interior.maps(bitmap)
ticket_office.maps(bitmap)
buffet_seating.maps(bitmap)
right_wing_work.maps(bitmap)
open_seat_numbers.maps(bitmap)
landing_surfaces.maps(bitmap)
stage_surfaces.maps(bitmap)
box_fascia.maps(bitmap)
right_curtain.maps(bitmap)
moon_scenery.maps(bitmap)
# The sculpture master and Cycles bakes are authored by build_landing_sculpture.py.
with bpy.data.libraries.load(str(sculpture_library),link=False) as (sculpture_source,sculpture_game):
    sculpture_game.meshes = ["C7_LandingSculpture_Game"]
    sculpture_game.images = ["T_Opera_LandingSculpture"+suffix for suffix in ("","_N","_Mask")]
landing_sculpture = sculpture_game.meshes[0]
for image in sculpture_game.images:
    if not image or not image.packed_file:
        raise RuntimeError("Landing sculpture texture is missing from its Blender library.")
    (TEX/(image.name+".png")).write_bytes(image.packed_file.data)
attachments = {}
if len(ARGS) > 1 and not ARGS[1].startswith("--"):
    source = Path(ARGS[1])
    for name in ("Backdrop", "Fresco", "Painting", "GreenWall", "Damask", "DomeFresco", "ScenicGlass"):
        candidate = source / ("T_Opera_" + name + ".png")
        if candidate.exists():
            destination = TEX / candidate.name
            if destination.resolve() != candidate.resolve():
                destination.write_bytes(candidate.read_bytes())
            attachments[name] = destination

if backdrop := attachments.get("Backdrop"):
    backdrop_image = bpy.data.images.load(str(backdrop))
    backdrop_image.colorspace_settings.name = "Non-Color"
    width,height = backdrop_image.size
    canvas_pixels = np.empty(width*height*4,dtype=np.float32)
    backdrop_image.pixels.foreach_get(canvas_pixels)
    moon_scenery.graded_paint(stage_surfaces.clean_canvas(canvas_pixels.reshape(height,width,4)[...,:3]),bitmap)
    bpy.data.images.remove(backdrop_image)


green_source = attachments.get("GreenWall", TEX/"T_Opera_GreenWall.png")
if green_source.is_file():
    image = bpy.data.images.load(str(green_source))
    image.colorspace_settings.name = "Non-Color"
    width,height = image.size
    source_pixels = np.empty(width*height*4,dtype=np.float32)
    image.pixels.foreach_get(source_pixels)
    green_pixels = source_pixels.reshape(height,width,4)[...,:3]
    bpy.data.images.remove(image)
else:
    green_pixels = np.full((512,512,3),.35,dtype=np.float32)
green_salon.maps(green_pixels, bitmap)
bitmap("DressingWallpaper", green_salon.dressing_wallpaper(green_pixels))


def make_material(name, values):
    base, metal, rough, tex, emit = values
    rgb = tuple(linear(int(base[i:i+2], 16) / 255) for i in (0, 2, 4))
    m = bpy.data.materials.new("M_C7R_" + name)
    m.diffuse_color = (*rgb, 1)
    tree = m.node_tree
    p = next(node for node in tree.nodes if node.type == "BSDF_PRINCIPLED")
    p.inputs["Base Color"].default_value = (*rgb, 1)
    if name == "FinalTicketGlass":
        m.diffuse_color = (*rgb, .22)
        p.inputs["Alpha"].default_value = .22
        m.surface_render_method = "DITHERED"
    p.inputs["Metallic"].default_value = metal
    p.inputs["Roughness"].default_value = rough
    p.inputs["Emission Color"].default_value = (*rgb, 1)
    p.inputs["Emission Strength"].default_value = emit
    if name in {"Red", "Crimson", "Damask", "Carpet", "Curtain", "StageVelvet", "StageValance", "RightCurtainVelvet"}:
        p.inputs["Sheen Weight"].default_value = .2
    if name in green_salon.UPHOLSTERY or name in {"BoxSeatVelvet", "BoxSeatWelt", "BuffetSeatVelvet", "BuffetSeatWelt"}:
        p.inputs["Sheen Weight"].default_value = .28
    path = TEX / ("T_Opera_" + tex + ".png")
    if tex and path.is_file():
        image = bpy.data.images.get(path.stem) or bpy.data.images.load(str(path), check_existing=True)
        if not image.packed_file:
            image.pack()
        tex_node = tree.nodes.new("ShaderNodeTexImage")
        tex_node.image = image
        tex_node.location = (-630, 120)
        if name == "DressingWallpaper":
            uv = tree.nodes.new("ShaderNodeTexCoord")
            uv.location = (-1060, 120)
            scale = tree.nodes.new("ShaderNodeVectorMath")
            scale.operation = "SCALE"
            scale.inputs["Scale"].default_value = .5
            scale.location = (-850, 120)
            tree.links.new(uv.outputs["UV"], scale.inputs["Vector"])
            tree.links.new(scale.outputs["Vector"], tex_node.inputs["Vector"])
        mix = tree.nodes.new("ShaderNodeMixRGB")
        mix.location = (-350, 120)
        mix.blend_type = "MULTIPLY"
        mix.inputs[0].default_value = 1
        mix.inputs[1].default_value = (*rgb, 1)
        tree.links.new(tex_node.outputs["Color"], mix.inputs[2])
        tree.links.new(mix.outputs[0], p.inputs["Base Color"])
        if emit:
            emission = mix.outputs[0]
            if emission_texture := emission_textures.get(name):
                emission_path = TEX / ("T_Opera_" + emission_texture + ".png")
                if emission_path.is_file():
                    emission_node = tree.nodes.new("ShaderNodeTexImage")
                    emission_node.image = bpy.data.images.load(str(emission_path),check_existing=True)
                    emission_node.image.pack()
                    emission_node.location = (-630,380)
                    emission = emission_node.outputs["Color"]
            tree.links.new(emission, p.inputs["Emission Color"])
    if name in normal_strength:
        def data_texture(suffix, location):
            node = tree.nodes.new("ShaderNodeTexImage")
            image_name = "T_Opera_" + name + suffix
            image_path = TEX / (image_name + ".png")
            node.image = bpy.data.images.get(image_name) or bpy.data.images.load(str(image_path))
            node.image.colorspace_settings.name = "Non-Color"
            node.image.alpha_mode = "CHANNEL_PACKED"
            node.image.pack()
            node.location = location
            return node

        normal = tree.nodes.new("ShaderNodeNormalMap")
        normal.inputs["Strength"].default_value = normal_strength[name]
        tree.links.new(data_texture("_N",(-640,-250)).outputs["Color"],normal.inputs["Color"])
        tree.links.new(normal.outputs["Normal"],p.inputs["Normal"])
        mask = data_texture("_Mask",(-640,-560))
        channels = tree.nodes.new("ShaderNodeSeparateColor")
        tree.links.new(mask.outputs["Color"],channels.inputs["Color"])
        tree.links.new(channels.outputs["Red"],p.inputs["Metallic"])
        roughness = tree.nodes.new("ShaderNodeMath")
        roughness.operation = "SUBTRACT"
        roughness.inputs[0].default_value = 1
        tree.links.new(mask.outputs["Alpha"],roughness.inputs[1])
        tree.links.new(roughness.outputs[0],p.inputs["Roughness"])
    return m


mats = {name: make_material(name, v) for name, v in palette.items()}
# The prompt-book material is linked by the standalone Props2 desk.
mats["RightWingDeskPrint"].use_fake_user = True
meshes = {}
uv_assignment = {}
authored_uvs = set()
material_slots = {}
render_material_slots = []
plaque_normals = {}
point_lights = []


def mesh(area, part, finish):
    key = (area, part, finish)
    if key not in meshes:
        meshes[key] = bmesh.new()
    return meshes[key]


def box(area, part, finish, p, d, yaw=0, bevel=0):
    bm = mesh(area, part, finish)
    verts = bmesh.ops.create_cube(bm, size=1)["verts"]
    matrix = Matrix.Translation(Vector(p)) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Diagonal((*d, 1))
    bmesh.ops.transform(bm, verts=verts, matrix=matrix)
    if bevel:
        edges = list({e for v in verts for e in v.link_edges})
        bmesh.ops.bevel(bm, geom=edges, offset=bevel, segments=1, affect="EDGES")


def padded(area, part, finish, center, size):
    bm=mesh(area,part,finish)
    verts=bmesh.ops.create_uvsphere(bm,u_segments=30,v_segments=16,radius=.5)["verts"]
    change=Matrix.Translation(Vector(center)) @ Matrix.Diagonal((*size,1))
    bmesh.ops.transform(bm,verts=verts,matrix=change)
    for face in {face for vert in verts for face in vert.link_faces}:
        face.smooth=True


def solid(area, part, finish, p, d, yaw=0):
    box(area, part, finish, p, d, yaw)
    box(ph, area.name[:2] + "_" + part, "Black", p, d, yaw)


def plate(area, part, finish, x0, x1, y0, y1, z, thick=.24):
    solid(area, part, finish, ((x0+x1)/2, (y0+y1)/2, z-thick/2), (x1-x0, y1-y0, thick))


def tube(area, part, finish, points, radius, sides=8, frame=None):
    bm = mesh(area, part, finish)
    pts = [Vector(p) for p in points]
    closed = (pts[0]-pts[-1]).length < .00001
    if closed:
        pts.pop()
    rings = []
    for i, p in enumerate(pts):
        next_index = (i+1) % len(pts) if closed else min(len(pts)-1, i+1)
        prev_index = (i-1) % len(pts) if closed else max(0, i-1)
        tangent = (pts[next_index] - pts[prev_index]).normalized()
        axis = Vector(frame or (0, 0, 1))
        if abs(tangent.dot(axis)) > .97:
            axis = Vector((0, 1, 0))
        u = tangent.cross(axis).normalized()
        v = tangent.cross(u).normalized()
        ring = [bm.verts.new(p + radius * (math.cos(a*math.tau/sides)*u + math.sin(a*math.tau/sides)*v))
                for a in range(sides)]
        rings.append(ring)
    join_rings(bm, rings+[rings[0]] if closed else rings, cap=not closed)


def join_rings(bm, rings, cap=False):
    n = len(rings[0])
    for a, b in zip(rings, rings[1:]):
        for i in range(n):
            j = (i+1) % n
            bm.faces.new((a[i], a[j], b[j], b[i]))
    if cap:
        bm.faces.new(rings[0][::-1])
        bm.faces.new(rings[-1])


def smooth_rings(bm, rings):
    join_rings(bm,rings,True)
    for ring in rings:
        for vert in ring:
            for face in vert.link_faces:
                face.smooth = len(face.verts) == 4


def lathe(area, part, finish, x, y, profile, sides=20, axis="z", axis_offset=0, smooth=False,
          wrap=False):
    bm = mesh(area, part, finish)
    rings = []
    for z, r in profile:
        row = []
        for i in range(sides):
            a = math.tau*i/sides
            u,v = r*math.cos(a),r*math.sin(a)
            p = (x+u,y+v,z) if axis == "z" else (x+u,z+axis_offset,y+v)
            row.append(bm.verts.new(p))
        rings.append(row)
    if smooth:
        smooth_rings(bm,rings)
    else:
        join_rings(bm,rings,True)
    if wrap:
        layer = bm.loops.layers.uv.verify()
        authored_uvs.add(bm)
        ring_uv = {vert: (i/sides, (profile[j][0]+.29*abs(x))*.52)
                   for j,ring in enumerate(rings) for i,vert in enumerate(ring)}
        faces = {face for ring in rings for vert in ring for face in vert.link_faces}
        for face in faces:
            if len(face.verts) == 4:
                seam = max(ring_uv[vert][0] for vert in face.verts) > .9
                for loop in face.loops:
                    u,v = ring_uv[loop.vert]
                    loop[layer].uv = (1 if seam and u==0 else u,v)
            else:
                for loop in face.loops:
                    loop[layer].uv = (.5+(loop.vert.co.x-x)*.82,.5+(loop.vert.co.y-y)*.82)


def extrude(area, part, finish, points, lift, triangulate=False):
    bm = mesh(area, part, finish)
    vectors = [Vector(p) for p in points]
    offset = Vector(lift)
    bottom = [bm.verts.new(p) for p in vectors]
    top = [bm.verts.new(p+offset) for p in vectors]
    if triangulate:
        tri = tessellate_polygon([vectors])
        for ids in tri:
            bm.faces.new([bottom[i] for i in ids[::-1]])
            bm.faces.new([top[i] for i in ids])
    else:
        bm.faces.new(bottom[::-1])
        bm.faces.new(top)
    for i in range(len(points)):
        j = (i+1) % len(points)
        bm.faces.new((bottom[i],bottom[j],top[j],top[i]))
    return bottom, top


def curved_band(area, part, finish, path, profile, cap=True):
    bm = mesh(area, part, finish)
    rings = []
    for i,p in enumerate(path):
        p = Vector(p)
        d = Vector(path[min(i+1,len(path)-1)])-Vector(path[max(i-1,0)])
        d.z = 0
        n = Vector((d.y,-d.x,0)).normalized()
        rings.append([bm.verts.new(p+n*offset+Vector((0,0,z))) for offset,z in profile])
    join_rings(bm,rings,cap)


def vertical_arch(area, part, finish, center, depth_axis, radius, rise, base, spring,
                  band, depth, segments=28, legs=True):
    vec = Vector((*depth_axis, 0)).normalized()
    normal = Vector((-vec.y, vec.x, 0))
    mid = Vector((center[0],center[1],spring))
    bm = mesh(area, part, finish)
    offsets = [(0,0),(band,0),(band,depth),(0,depth)]
    angles = [math.pi*i/segments for i in range(segments+1)]
    sections = [(math.cos(t), math.sin(t), spring) for t in angles]
    if legs and spring > base+.02:
        # Carry the arch and both jambs through one sweep, including the spring line.
        sections = [(1,0,base), *sections, (-1,0,base)]
    rings = [
        [bm.verts.new(mid + vec*((radius+off)*horizontal)
                      + normal*(dep-depth/2)
                      + Vector((0,0,z-spring+(rise+off*.76)*curve)))
         for off,dep in offsets]
        for horizontal,curve,z in sections
    ]
    join_rings(bm,rings,True)


def arch_lines(area, part, c, axis, radius, rise, base, spring, heavy=True):
    vertical_arch(area,part,"Ivory",c,axis,radius,rise,base,spring,.32 if heavy else .19,.39 if heavy else .24)
    normal=Vector((-axis[1],axis[0],0)).normalized()
    for offset,shift,mat,thick in ((-.016,-.18,"Brass",.056),(.153,-.206,"Gold",.044),
                                   (.267,-.135,"Brass",.068)):
        if not heavy and offset > .2:
            continue
        pt=(c[0]+normal.x*shift,c[1]+normal.y*shift)
        vertical_arch(area,part+"Trim",mat,pt,axis,radius+offset,rise+offset*.72,
                      base+.027,spring+.008,thick,.084,32)


def lamp(area, part, pos, watts=100, group="Sconce", size=.13, reach=6, radius=.07):
    x,y,z = pos
    lathe(area,part,"Brass",x,y,[(z-.143,.089),(z-.117,.082),(z-.088,.060),(z-.062,.08)],10)
    lathe(area,part+"Glow","Lamp",x,y,[(z-.067,radius*.53),(z-.014,radius*.9),
          (z+.045,radius*.76),(z+.107,radius*.35),(z+.133,radius*.085)],10)
    if watts:
        light(group,(x,y,z+.085),watts,(1,.72,.48),size,reach)


def light(name,p,power,color,radius=.22,reach=8,target=None,unity=None,angle=92,shadows=False,bake="",reveal=False):
    tuning = backstage_lighting.ADJUSTMENTS.get(name)
    if tuning:
        previous = round(power/104,2) if unity is None else unity
        unity = tuning.get("intensity",previous)
        power *= unity/previous
        p = tuning.get("position",p)
        color = tuning.get("color",color)
        reach = tuning.get("range",reach)
        target = tuning.get("target",target)
        angle = tuning.get("angle",angle)
    typ="AREA" if target else "POINT"
    data=bpy.data.lights.new(name,typ)
    data.energy=power
    data.color=color
    if target:
        data.shape="DISK"
        data.size=radius
    else:
        data.shadow_soft_size=radius
    point_lights.append({"name":name,"position":list(p),"color":list(color),
                         "intensity":round(power/104,2) if unity is None else unity,
                         "range":reach,"kind":"spot" if target else "point",
                         "target":list(target) if target else [],"angle":angle,"shadows":shadows,"bake":bake})
    if reveal:
        point_lights[-1]["reveal"] = True
    obj=bpy.data.objects.new(name,data)
    look.objects.link(obj)
    obj.location=p
    if target:
        obj.rotation_euler=(Vector(target)-obj.location).to_track_quat("-Z","Y").to_euler()


def rail(area, part, pts, width=.15, z=1.0, balusters=True, finish="Brass", collision=True):
    samples=[Vector(p) for p in pts]
    landing = part in {"MezzBalustrade", "MezzInner"}
    stone = "LandingPlaster" if landing else "Ivory"
    gilt = "LandingGilt" if landing else "Gold"
    if landing:
        finish = "LandingGilt"
    for name,level,r,mat in (("Cap",z,width/2,finish),("Base",.092,width*.34,stone)):
        tube(area,part+name,mat,[p+Vector((0,0,level)) for p in samples],r,10)
    if balusters:
        tube(area,part+"Bead",gilt,[p+Vector((0,0,z-.129)) for p in samples],width*.116,10)
        for a,b in zip(samples,samples[1:]):
            count=max(1,math.ceil((a-b).length/.32))
            for i in range(count):
                p=a.lerp(b,(i+.5)/count)
                zz=p.z
                if landing:
                    lathe(area,part+"Spindles",stone,p.x,p.y,[
                        (zz+.079,.067),(zz+.104,.081),(zz+.133,.082),(zz+.150,.055),
                        (zz+.194,.046),(zz+.251,.058),(zz+.346,.078),(zz+.416,.075),
                        (zz+.501,.062),(zz+.613,.045),(zz+.704,.036),(zz+.750,.038),
                        (zz+.796,.052),(zz+.819,.058),(zz+.853,.048),(zz+z-.066,.053),
                    ],16,smooth=True)
                    lathe(area,part+"Sockets","LandingLimestone",p.x,p.y,
                          [(zz-.004,.089),(zz+.037,.089),(zz+.062,.080),(zz+.089,.072)],16)
                else:
                    lathe(area,part+"Spindles","Ivory",p.x,p.y,
                          [(zz+.11,.068),(zz+.16,.071),(zz+.20,.047),(zz+.40,.079),
                           (zz+.56,.055),(zz+.71,.038),(zz+.83,.062),(zz+z-.09,.066)],8)
        if landing:
            ends = samples[-1:] if part == "MezzInner" else (samples[0],samples[-1])
            for p in ends:
                lathe(area,part+"Terminals","LandingGilt",p.x,p.y,
                      [(p.z+z-.058,width*.41),(p.z+z-.024,width*.49),
                       (p.z+z+.013,width*.51),(p.z+z+.046,width*.46),
                       (p.z+z+.068,width*.34)],20,smooth=True)
    else:
        for a,b in zip(samples,samples[1:]):
            count=max(1,math.ceil((a-b).length/1.14))
            for i in range(count+1):
                p=a.lerp(b,i/count)
                tube(area,part+"Posts","Brass",[p+Vector((0,0,.035)),p+Vector((0,0,z-.02))],.028,8)
    if collision:
        curved_band(ph,area.name[:2]+"_"+part,"Black",pts,
                    [(-width/2,-.035),(width/2,-.035),(width/2,z),(-width/2,z)])


def scenic_stone_rail(side):
    inner, outer, y, deck = 1.94, 5.09, 48.92, .85
    stone = "LandingLimestone"

    def masonry(part, lo, hi, z, depth, height, bevel):
        box(st, "ScenicStoneBalustrade"+part, stone, (side*(lo+hi)/2,y,z),
            (hi-lo,depth,height), bevel=bevel)

    # Short plinth courses carry the spindles, with a slight joint at each coping seam.
    for i in range(3):
        lo = inner + (outer-inner)*i/3
        hi = inner + (outer-inner)*(i+1)/3
        start = lo + (.0015 if i else 0)
        end = hi - (.0015 if i < 2 else 0)
        masonry("Sill",start,end,deck+.039,.151,.077,.009)
        masonry("SillBead",start+.001,end-.001,deck+.083,.132,.023,.005)
        masonry("CopingBed",start+.001,end-.001,deck+.831,.125,.046,.007)
        masonry("Coping",start,end,deck+.882,.153,.060,.011)

    for x in (inner+.093, outer-.093):
        masonry("EndPost",x-.083,x+.083,deck+.463,.123,.752,.008)
        masonry("PostShoe",x-.094,x+.094,deck+.120,.149,.065,.009)
        masonry("PostNeck",x-.091,x+.091,deck+.811,.144,.032,.005)

    # A turned stone urn marks the inner end of each scenic run in the reference.
    lathe(st,"ScenicStoneBalustradeFinial",stone,side*(inner+.093),y,
          [(1.754,.051),(1.765,.059),(1.781,.060),(1.795,.045),
           (1.812,.031),(1.831,.029),(1.848,.042),(1.868,.053),
           (1.898,.059),(1.920,.053),(1.935,.045),(1.953,.046),
           (1.963,.038),(1.969,.021)], 24, smooth=True, wrap=True)

    for i in range(10):
        x = inner+.255+(outer-inner-.510)*(i+.5)/10
        profile = [(.087,.059),(.109,.066),(.134,.064),(.158,.052),(.190,.039),
                   (.229,.036),(.272,.044),(.315,.058),(.368,.069),(.426,.071),
                   (.484,.066),(.538,.052),(.594,.040),(.645,.035),(.687,.037),
                   (.717,.047),(.738,.052),(.759,.046),(.789,.050),(.813,.058)]
        lathe(st,"ScenicStoneBalustradeSpindles",stone,side*x,y,
              [(deck+height,radius) for height,radius in profile],22,smooth=True,wrap=True)

    curved_band(ph,"06_ScenicStoneBalustrade","Black",[(side*inner,y,deck),(side*outer,y,deck)],
                [(-.151/2,-.035),(.151/2,-.035),(.151/2,.89),(-.151/2,.89)])


def acanthus(area, part, finish, start, across, normal, width, height, spread, bend=0):
    """A solid serrated leaf with a raised midrib. The normal faces the viewer."""
    bm = mesh(area, part, finish)
    start, across, normal = Vector(start), Vector(across), Vector(normal)
    up = Vector((0, 0, 1))
    rings = []
    ribs = []
    for i in range(7):
        t = i/6
        lobe = .12 + .88*math.sin(math.pi*(.055+.91*t))**.69
        lobe *= 1.0 if i % 2 else .75
        center = (start + up*(t*height) + normal*(spread*t**1.8)
                  + across*(bend*math.sin(t*math.pi*.65)))
        ridge = .010 + width*.29*math.sin(math.pi*t)
        half = width*lobe
        rings.append([bm.verts.new(center-across*half),
                      bm.verts.new(center+normal*ridge),
                      bm.verts.new(center+across*half),
                      bm.verts.new(center-normal*.024)])
        ribs.append(center+normal*(ridge-.004))
    join_rings(bm, rings, True)
    tube(area, part+"Midrib", "ReliefLeaf", ribs, .010, 5, frame=across)


def landing_acanthus(area, part, finish, start, across, normal, width, height, spread, bend):
    bm = mesh(area,part,finish)
    up = Vector((0,0,1))
    sections = []
    for i in range(23):
        t = i/22
        envelope = .08 + .92*math.sin(math.pi*(.028+.965*t))**.75
        scallop = .73+.19*math.sin(math.tau*(4.4*t+.11))+.085*math.cos(math.tau*8.8*t)
        center = start + up*(height*t) + normal*(spread*t**1.65-.022*(1-t))
        center += across*bend*math.sin(t*math.pi*.88)
        ridge = (.017+width*.31*math.sin(math.pi*t))*envelope
        span = width*envelope*scallop
        edge = .014*math.sin(t*math.tau*4.4)*envelope
        profile = ((-1,edge),(-.67,ridge*.51),(-.20,ridge*.53),(0,ridge*1.26),
                   (.21,ridge*.56),(.68,ridge*.47),(1,edge),(.63,-.016),
                   (-.63,-.016))
        sections.append([bm.verts.new(center+across*(u*span)+normal*v) for u,v in profile])
    smooth_rings(bm,sections)


def sculpted_acanthus(area,part,finish,start,across,normal,width,height,spread,bend):
    bm = mesh(area,part,finish)
    up = Vector((0,0,1))
    contour = np.array([
        (0,.14),(.08,.47),(.16,.72),(.24,.94),(.29,.71),(.37,1.06),(.43,.81),
        (.51,.93),(.57,.67),(.64,.82),(.70,.60),(.77,.63),(.83,.43),(.89,.38),
        (.95,.255),(1,.039),
    ])
    profiles = []
    for t in np.linspace(0,1,41):
        span = width*np.interp(t,contour[:,0],contour[:,1])
        curl = max(0,(t-.68)/.32)
        center = start+up*(height*(t-.071*curl**3))
        center += normal*(spread*t**2+.043*curl**2-.032*(1-t))
        center += across*(bend*math.sin(t*math.pi*.96)+width*.15*curl**2)
        front = []
        back = []
        for u in np.linspace(-1,1,15):
            edge = abs(u)
            midrib = width*.35*math.exp(-(u/.165)**2)*(.28+.72*math.sin(t*math.pi*.92))
            vein = .013*math.exp(-edge*.63)*math.sin(math.tau*(5.2*t-1.25*edge))**4
            vein *= math.sin(t*math.pi)*min(1,edge*4)
            cup = .024*(edge**1.85)*math.sin(math.pi*t)
            side_shape = .009*math.sin(math.tau*(5.2*t+.2*u))*edge**2
            rise = midrib+vein+cup+side_shape
            section = center+across*(span*u)
            front.append(bm.verts.new(section+normal*rise))
            back.append(bm.verts.new(section+normal*(rise-.012-.007*(1-edge)*(1-t))))
        profiles.append(front+back[::-1])
    smooth_rings(bm,profiles)


def corinthian_capital(area, part, x, y, z, r, landing=False, featured=False):
    plaster = "LandingPlaster" if landing else "CapitalIvory"
    gilt = "LandingGilt" if landing else "ReliefLeaf"
    lathe(area, part+"Bell", plaster, x, y,
          [(z-.78,.86*r),(z-.66,.97*r),(z-.48,1.03*r),
           (z-.23,1.30*r),(z-.055,1.43*r),(z+.02,1.37*r)], 48, smooth=True)
    lathe(area, part+"NeckFillet", gilt if landing else "Brass", x, y,
          [(z-.785,.84*r),(z-.763,.97*r),(z-.710,.97*r),(z-.694,.88*r)], 32)
    for row, base, width, height, radius in ((0,-.707,.29,.98,.94),(1,-.49,.29,.84,1.035)):
        for i in range(8):
            a = (i + row*.5)*math.tau/8
            outward = Vector((math.cos(a),math.sin(a),0))
            tangent = Vector((-outward.y,outward.x,0))
            start = Vector((x,y,z+base)) + outward*(r*radius)
            leaf = sculpted_acanthus if featured else landing_acanthus if landing else acanthus
            leaf(area, part+"Acanthus", plaster, start, tangent, outward,
                 r*width, r*height, r*(.35+row*.19), r*(.095 if i%2 else -.095))
    for i in range(4):
        a = (i+.5)*math.tau/4
        outward = Vector((math.cos(a),math.sin(a),0))
        across = Vector((-outward.y,outward.x,0))
        center = Vector((x,y,z-.185))+outward*r*1.37
        for sign in (-1,1):
            curl = []
            for j in range(24):
                t=j/23
                angle=1.25+t*math.tau*1.18
                rad=r*(.28*(1-t)+.043)
                spacing = .277 if landing else .21
                curl.append(center + across*(sign*(r*spacing+rad*math.cos(angle))) +
                            Vector((0,0,rad*math.sin(angle))) + outward*(r*.09*t))
            tube(area,part+"Volutes",plaster,curl,r*.108,8,frame=outward)
            tube(area,part+"VoluteGilt",gilt,[p+outward*r*.105 for p in curl],r*.034,6,frame=outward)
    for i in range(32):
        a=i*math.tau/32
        xx,yy=x+1.40*r*math.cos(a),y+1.40*r*math.sin(a)
        lathe(area,part+"AbacusBeads",gilt,xx,yy,
              [(z-.102,.021),(z-.080,.037),(z-.048,.032),(z-.034,.020)],8)
    box(area,part+"Abacus",plaster,(x,y,z+.018),(r*2.94,r*2.94,.18),bevel=.046)


def pillar(area, part, x,y,z,h,r=.43,landing=False,featured=False):
    collision_part = part
    if landing:
        part += "Landing"
    metal = "LandingGilt" if landing else "Brass"
    box(area,part+"Plinth","Black",(x,y,z+.139),(2.63*r,2.63*r,.303),bevel=.034)
    capital_mouldings = () if area == fo else ((h-.484,1.01,.13),(h-.33,1.23,.18),(h-.147,1.40,.15))
    for dz,rr,dd in ((.30,1.34,.12),(.41,1.16,.14),*capital_mouldings):
        lathe(area,part+"Mouldings",metal,x,y,[(z+dz-dd/2,r*rr*.93),
              (z+dz-dd*.27,r*rr),(z+dz+dd*.35,r*rr),(z+dz+dd/2,r*rr*.95)],24)
    neck = .744 if area == fo else .55
    shaft_finish = "LandingBreccia" if featured else "LandingMarble" if landing else "Marble"
    lathe(area,part+"Shaft",shaft_finish,x,y,
          [(z+.46,r),(z+h*.46,r*.967),(z+h-neck,r*.87)],64 if landing else 48,
          smooth=True,wrap=landing)
    if area == fo:
        corinthian_capital(area,part,x,y,z+h,r,landing,featured)
    else:
        lathe(area,part+"Capital","Ivory",x,y,[(z+h-.43,r*.92),(z+h-.30,r*1.08),
              (z+h-.10,r*1.36),(z+h+.025,r*1.30)],24)
        for i in range(14):
            a=i*math.tau/14
            d=Vector((math.cos(a),math.sin(a),0))
            base=Vector((x,y,z+h-.451))
            tube(area,part+"CapitalLeaves","Gold",
                 [base+d*r*.90,base+d*r*1.10+Vector((0,0,.20)),
                  base+d*r*1.33+Vector((0,0,.32))],r*.079,7)
        box(area,part+"Abacus","Ivory",(x,y,z+h+.03),(r*2.76,r*2.76,.14),bevel=.038)
    box(ph,area.name[:2]+"_"+collision_part,"Black",(x,y,z+h*.50-.044),(2.0*r,2.0*r,h+.084))


def decal_panel(area, part, finish, points, lift, bounds):
    bottom, top=extrude(area,part,finish,points,lift)
    axis_u,lo_u,hi_u,axis_v,lo_v,hi_v=bounds
    for v in bottom+top:
        uv_assignment[v]=((v.co[axis_u]-lo_u)/(hi_u-lo_u),(v.co[axis_v]-lo_v)/(hi_v-lo_v))


def partition(area, part, finish, axis, fixed, lo, hi, z0, top, doors=(), depth=.34):
    bounds = []
    cursor=lo
    for left,right,bottom,head in sorted(doors):
        bounds.extend([(cursor,left,z0,top),(left,right,head,top)])
        if bottom > z0:
            bounds.append((left,right,z0,bottom))
        cursor=right
    bounds.append((cursor,hi,z0,top))
    for a,b,c,d in bounds:
        if b-a<=.001 or d-c<=.001:
            continue
        p=((a+b)/2,fixed,(c+d)/2)
        size=(b-a,depth,d-c)
        if axis=="x":
            p=(p[1],p[0],p[2])
            size=(size[1],size[0],size[2])
        solid(area,part,finish,p,size)


def ceiling_border(area, part, center, rx, ry,z):
    x,y=center
    def pos(i):
        a=math.tau*i/96
        return (x+rx*math.copysign(abs(math.cos(a))**.53,math.cos(a)),
                y+ry*math.copysign(abs(math.sin(a))**.53,math.sin(a)),z)
    outline=[pos(i) for i in range(96)]
    for dz,r,mat in ((.015,.065,"Gold"),(-.054,.106,"Ivory"),(-.13,.039,"Brass")):
        pts=[(x,y,zz+dz) for x,y,zz in outline]
        pts.append(pts[0])
        tube(area,part,mat,pts,r,10)
    return outline


def stair(area, part, path, width, z0, rise, count, support_level=None):
    treads=[]
    end=[]
    for i in range(count):
        a,b=i/count,(i+1)/count
        ax,ay=path(a)
        bx,by=path(b)
        z=z0+rise*b
        treads.extend(((ax,ay,z),(bx,by,z)))
        box(area,part+"Nosing","Ivory",(ax,ay+.018,z+.011),(width-.44,.056,.055),bevel=.013)
        if i==0:
            end.append((ax,ay,z0))
        end.append((bx,by,z))
    # A continuous stair body closes the sides and the underside. Raised flights
    # use a sloping waist, while the stage entrances bear on the floor below.
    first,last=treads[0],treads[-1]
    lower_start=z0-.46 if support_level is None else support_level
    lower_end=z0+rise-.46 if support_level is None else support_level
    section=[*treads,(*last[:2],lower_end),(*first[:2],lower_start)]
    body=mesh(area,part,"Lime")
    rings=[[body.verts.new((x+side*width/2,y,z)) for x,y,z in section] for side in (-1,1)]
    join_rings(body,rings,True)
    curved_band(ph,area.name[:2]+"_"+part,"Black",end,
                [(-width/2,-.24),(width/2,-.24),(width/2,0),(-width/2,0)])
    for sign in (-1,1):
        rail(area,part+"Rail",[(*[p[0]+sign*(width/2-.11),p[1]],p[2]) for p in end],
             .17,1.03,True,"Wood")


def sample_polyline(points, count):
    vertices=[Vector(p) for p in points]
    lengths=[0.]
    for a,b in zip(vertices,vertices[1:]):
        lengths.append(lengths[-1]+(b-a).length)
    output=[]
    i=0
    for j in range(count+1):
        distance=lengths[-1]*j/count
        while i<len(lengths)-2 and distance>lengths[i+1]:
            i+=1
        f=(distance-lengths[i])/(lengths[i+1]-lengths[i])
        output.append(vertices[i].lerp(vertices[i+1],f))
    return output


def grand_stair_path():
    # The lower flight opens toward the foyer, then turns toward the landing.
    origin = Vector((4.28, 8.75, 0))
    radius = 3.27
    curve = [origin + Vector((radius*math.sin(i*math.pi/96),
                              -radius*math.cos(i*math.pi/96),0))
             for i in range(49)]
    for i in range(1,25):
        t = i/24
        curve.append(Vector((7.55-.26*t*t*(3-2*t),8.75+1.86*t,0)))
    return [point+Vector((0,0,3.20*i/20)) for i,point in
            enumerate(sample_polyline(curve,20))]


def grand_stair(area, side, path):
    name = "GrandStair"+str(side)
    width = 2.59
    centers = [Vector((side*p.x,p.y,p.z)) for p in path]
    offsets = []
    for i,center in enumerate(centers):
        direction = centers[min(i+1,len(centers)-1)]-centers[max(i-1,0)]
        offsets.append(Vector((direction.y,-direction.x,0)).normalized())
    for i,(a,b) in enumerate(zip(centers,centers[1:])):
        near,far = offsets[i],offsets[i+1]
        outline = [a-near*width/2,a+near*width/2,b+far*width/2,b-far*width/2]
        extrude(area,name,"StairStone",[(p.x,p.y,b.z-.258) for p in outline],(0,0,.258))
        lip = a + (b-a).normalized()*.022
        lip.z = b.z-.014
        box(area,name+"Nosing","CapitalIvory",lip,(width-.042,.080,.089),
            math.atan2(near.y,near.x),.015)
    curved_band(ph,"01_"+name,"Black",centers,
                [(-width/2,-.233),(width/2,-.233),(width/2,0),(-width/2,0)])
    for sign in (-1,1):
        rim = [point+normal*sign*(width/2-.10) for point,normal in zip(centers,offsets)]
        curved_band(area,name+"Stringer","StairStone",rim,
                    [(-.13,-.285),(.13,-.285),(.13,.101),(-.13,.101)])
        close_stair.rail(area,box,lathe,mesh,join_rings,authored_uvs,rim)
        curved_band(ph,area.name[:2]+"_"+name+"Rail","Black",rim,
                    [(-.172/2,-.035),(.172/2,-.035),(.172/2,1.026),(-.172/2,1.026)])
        foot = rim[0]-Vector((.038*side,0,0))
        x,y = foot.x,foot.y
        lathe(area,name+"Newels","StairStone",x,y,
              [(-.014,.207),(.075,.221),(.141,.194),(.176,.159),
               (.522,.116),(.887,.114),(.946,.165),(.998,.157)],18)
        lathe(area,name+"NewelCollars","Brass",x,y,[(.939,.157),(.987,.177),(1.021,.136)],18)
        box(ph,"01_"+name+"Newels","Black",(x,y,.48),(.32,.32,.96))
        chapter_finish.foyer_newel(area,tube,lathe,x,y)
        if y > centers[0].y:
            candelabra(area,name+"EntryCandelabra",x,y,1.28)


def fanlight(area, name, x,y,z,r, rise):
    # Semicircular window pane, radiating bronze bars, narrow lower sill.
    outline=[(x-r,y,z),(x+r,y,z)]
    for j in range(1,28):
        a=j*math.pi/28
        outline.append((x+r*math.cos(a),y,z+rise*math.sin(a)))
    extrude(area,name+"Glass","Clerestory",outline,(0,.052,0),True)
    arch_lines(area,name,(x,y-.036),(1,0),r,rise,z,z,False)
    box(area,name+"Sill","Ivory",(x,y-.105,z-.068),(r*2+.24,.33,.16),bevel=.030)
    for a in np.linspace(.22,math.pi-.22,8):
        a=float(a)
        tube(area,name+"Mullion","Black",[(x,y-.036,z+.032),
              (x+r*.99*math.cos(a),y-.036,z+rise*.977*math.sin(a))],.014,6)
    for sign in (-1,1):
        for dx in (.32,.65):
            u=r*dx*sign
            tube(area,name+"Mullion","Brass",[(x+u,y-.042,z+.012),
                  (x+u,y-.042,z+rise*math.sqrt(1-dx*dx)*.98)],.013,6)


def candelabra(area,name,x,y,z,rich=True):
    lathe(area,name,"Brass",x,y,[(z-.31,.096),(z-.22,.147),(z-.17,.11),
          (z-.04,.070),(z+.15,.08),(z+.27,.12),(z+.30,.10)],18)
    lamp(area,name,(x,y,z+.50),0,radius=.066)
    for i in range(5 if rich else 3):
        theta=math.tau*i/(5 if rich else 3)
        dx,dy=math.cos(theta),math.sin(theta)
        tube(area,name+"Branches","Brass",[(x,y,z-.12),(x+.18*dx,y+.18*dy,z-.06),
            (x+.29*dx,y+.29*dy,z+.12),(x+.32*dx,y+.32*dy,z+.28)],.027,9)
        lamp(area,name,(x+.32*dx,y+.32*dy,z+.40),0,radius=.059)
    light("Candelabra",(x,y-.15,z+.51),146,(1,.77,.51),.33,6.6,unity=3.35)


def floor_inlay(area,x,y,z,scale):
    for radius,w,mat in ((1.95,.031,"Black"),(1.83,.023,"Black"),(1.63,.017,"Brass")):
        pts=[(x+scale*radius*math.cos(i*math.tau/64),y+scale*radius*math.sin(i*math.tau/64),z)
             for i in range(65)]
        tube(area,"CompassRings",mat,pts,w,6)
    for i in range(8):
        a=math.tau*i/8
        spread=.19
        l=scale*(1.39 if i%2==0 else .93)
        r=.37*scale
        coords=[(x,y,z+.006),(x+r*math.cos(a-spread),y+r*math.sin(a-spread),z+.006),
                (x+l*math.cos(a),y+l*math.sin(a),z+.006),
                (x+r*math.cos(a+spread),y+r*math.sin(a+spread),z+.006)]
        extrude(area,"CompassNeedles","Black" if i%2==0 else "Brass",coords,(0,0,.007))


def niche_figure(x, y, turn, floor):
    # A single radial surface carries the cheek, eyes, nose and lips.
    finish = "LandingLimestone"
    bm = mesh(ga, "NicheSculptedHeads", finish)
    centers = ((4.730,.041,.044,.022), (4.765,.045,.052,.017),
               (4.780,.053,.055,.005), (4.803,.065,.063,0),
               (4.835,.073,.073,0), (4.880,.078,.078,.005),
               (4.926,.078,.075,.011), (4.956,.075,.069,.020),
               (4.978,.060,.055,.019), (4.994,.037,.034,.019), (5.006,.012,.014,.021))
    heights = np.linspace(centers[0][0], centers[-1][0], 51)
    profiles = np.array(centers)
    rings = []

    def form(a, z, ca, cz, wa, wz):
        return math.exp(-((a-ca)/wa)**2-((z-cz)/wz)**2)

    for z in heights:
        width, depth, shift = (np.interp(z, profiles[:,0], profiles[:,i]) for i in (1,2,3))
        ring = []
        for i in range(72):
            a = (i/72-.5)*math.tau
            face = .028*form(a,z,0,4.853,.15,.031) + .011*form(a,z,0,4.878,.13,.048)
            face += .010*form(a,z,0,4.788,.29,.013)
            face += .009*form(a,z,0,4.815,.36,.0065) + .006*form(a,z,0,4.803,.40,.005)
            face -= .004*form(a,z,0,4.809,.40,.0028)
            for side in (-1,1):
                eye = side*.37
                face -= .009*form(a,z,eye,4.882,.20,.014)
                face += .009*form(a,z,eye,4.883,.175,.0057)
                face += .007*form(a,z,eye,4.899,.24,.007)
                face += .011*form(a,z,side*.55,4.851,.31,.017)
                face += .006*form(a,z,side*.19,4.844,.115,.009)
            hairline = 4.867+.072*max(0,math.cos(a))+.009*math.sin(3*a)
            growth = min(max((z-hairline)/.014,0),1)
            locks = math.sin(13*a+91*(z-4.9))+.47*math.sin(25*a-67*(z-4.9))
            hair = growth*(.009+.0042*locks)*max(0,1-((z-4.953)/.055)**2)
            front = -math.cos(a)*(depth+hair) - face
            local_x = math.sin(a)*(width+hair)
            ring.append(bm.verts.new((x+turn*.026+local_x+turn*front*.18,
                                      y-.031+shift+front,z)))
        rings.append(ring)
    smooth_rings(bm, rings)
    lathe(ga,"NicheNeck",finish,x+turn*.026,y-.010,
          [(4.680,.065),(4.723,.047),(4.769,.045),(4.793,.052)],24,smooth=True)

    bm = mesh(ga, "NicheSculptedDrapery", finish)
    profiles = np.array([
        (floor,-.028,.184,.113,.020),(floor+.036,-.036,.209,.124,.026),
        (3.760,-.048,.203,.125,.023),(3.898,-.049,.176,.122,.024),
        (4.082,-.026,.163,.109,.021),(4.244,.011,.140,.115,.019),
        (4.365,.035,.153,.106,.015),(4.487,.043,.177,.088,.013),
        (4.600,.037,.183,.088,.014),(4.656,.033,.160,.073,.011),
        (4.713,.026,.067,.063,.005),
    ])
    rings = []
    for z in np.linspace(floor,4.713,58):
        offset, width, depth, amplitude = (np.interp(z,profiles[:,0],profiles[:,i]) for i in (1,2,3,4))
        ring = []
        t = (z-floor)/(4.713-floor)
        for i in range(60):
            a = i*math.tau/60
            sweep = a + turn*(.34*t+.44*math.sin(t*math.pi))
            folds = amplitude*(.65*math.cos(7*sweep)+.39*math.cos(11*sweep+.5)+.2*math.cos(17*sweep+4*t))
            pulled = .014*math.cos(28*(z-4.4)+7*turn*math.sin(a))*math.exp(-((z-4.42)/.22)**2)
            ring.append(bm.verts.new((x+turn*offset+(width+folds)*math.sin(a),
                                      y-(depth+folds+pulled)*math.cos(a),z)))
        rings.append(ring)
    smooth_rings(bm, rings)

    def sculpted_arm(part, sections):
        bm = mesh(ga, "NicheHands" if part in {"NicheFingers", "NicheThumbs"} else part, finish)
        rings = []
        for j,(p,radius,width) in enumerate(sections):
            local = Vector(p)
            tangent = Vector(sections[min(len(sections)-1,j+1)][0])-Vector(sections[max(0,j-1)][0])
            tangent.normalize()
            across = tangent.cross(Vector((0,1,0))).normalized()
            front = tangent.cross(across).normalized()
            center = Vector((x+local.x*turn,y+local.y,local.z))
            ring = []
            for i in range(20):
                a = i*math.tau/20
                dx = across*math.cos(a)*width - front*math.sin(a)*radius
                ring.append(bm.verts.new(center + Vector((dx.x*turn,dx.y,dx.z))))
            rings.append(ring)
        smooth_rings(bm, rings)

    sculpted_arm("NicheSleeves",[
        ((-.120,.005,4.645),.072,.063), ((-.178,-.016,4.595),.069,.060),
        ((-.201,-.034,4.534),.056,.055), ((-.209,-.061,4.492),.049,.043),
        ((-.191,-.079,4.455),.042,.037)])
    sculpted_arm("NicheSleeves",[
        ((.116,.012,4.651),.079,.074), ((.176,.004,4.606),.071,.066),
        ((.202,-.018,4.550),.054,.052), ((.214,-.042,4.501),.048,.041),
        ((.215,-.057,4.463),.043,.040)])
    sculpted_arm("NicheHands",[
        ((-.201,-.055,4.482),.035,.039), ((-.195,-.094,4.433),.036,.032),
        ((-.150,-.140,4.398),.028,.027), ((-.095,-.158,4.384),.023,.022),
        ((-.078,-.168,4.384),.021,.019), ((-.041,-.174,4.391),.017,.022),
        ((-.023,-.173,4.398),.012,.020), ((-.022,-.159,4.414),.011,.016)])
    sculpted_arm("NicheHands",[
        ((.214,-.047,4.489),.033,.033), ((.217,-.070,4.430),.036,.032),
        ((.185,-.122,4.421),.030,.027), ((.150,-.145,4.456),.019,.020),
        ((.131,-.167,4.470),.018,.025), ((.108,-.177,4.466),.014,.025),
        ((.093,-.174,4.455),.009,.020)])
    for side, a, z in ((-1,-.043,4.379),(1,.117,4.450)):
        for finger in range(4):
            xx = a + .0115*(finger-1.5)
            finger_z = z-.003*abs(finger-1)
            sculpted_arm("NicheFingers",[
                ((xx,-.159,finger_z+.021),.0072,.0056),
                ((xx+side*.001,-.187,finger_z+.012),.0064,.0055),
                ((xx+side*.003,-.187,finger_z+.004),.0058,.0050),
                ((xx+side*.003,-.177,finger_z),.0044,.0037)])
        sculpted_arm("NicheThumbs",[
            ((a+side*.026,-.165,z+.030),.010,.009),
            ((a+side*.021,-.184,z+.036),.009,.0084),
            ((a+side*.011,-.183,z+.039),.007,.0065)])
    sculpted_arm("NicheScrolls",[
        ((-.103,-.152,4.367),.023,.025), ((-.090,-.155,4.372),.026,.025),
        ((.003,-.161,4.410),.024,.024), ((.109,-.151,4.453),.025,.024),
        ((.161,-.133,4.476),.024,.025), ((.166,-.130,4.478),.020,.021)])


def hero_figure(x,y,floor):
    bm = mesh(ga,"NicheHeroSculpture","LandingSculpture")
    bm.from_mesh(landing_sculpture)
    authored_uvs.add(bm)
    for vertex in bm.verts:
        vertex.co += Vector((x,y,floor))


def sculpture_niche(x, outer, turn):
    # Keep the frame against the wall. The narrower outer bay sits behind the column.
    radius, rise, band = (.446,.459,.133) if outer else (.538,.519,.145)
    depth = .154 if outer else .288
    front = 13.624 if outer else 13.474
    back = 13.756
    spring = 4.892
    base = 3.570
    vertical_arch(ga,"WallNiche","LandingPlaster",(x,front+depth/2),(1,0),
                  radius,rise,base,spring,band,depth,36)
    for offset, material, width in ((.011,"LandingGilt",.025),(.100,"VaultMoulding",.023)):
        vertical_arch(ga,"WallNicheBead",material,(x,front-.011),(1,0),
                      radius+offset,rise+offset*.76,base+.017,spring,width,.042,40)
    outline = [(x-radius-.008,back,base-.026),(x+radius+.008,back,base-.026)]
    outline += [(x+(radius+.008)*math.cos(i*math.pi/36),back,
                 spring+(rise+.008)*math.sin(i*math.pi/36)) for i in range(37)]
    extrude(ga,"NicheBack","Enamel",outline,(0,.034,0),True)

    shelf_width = 2*(radius+band+.017)
    shelf_front = 13.557 if outer else 13.383
    shelf_depth = 13.814-shelf_front
    box(ga,"NicheShelf","LandingPlaster",(x,shelf_front+shelf_depth/2,3.497),
        (shelf_width,shelf_depth,.226),bevel=.022)
    box(ga,"NicheShelfLip","LandingGilt",(x,shelf_front+.006,3.512),
        (shelf_width-.079,.046,.058),bevel=.012)
    for side in (-1,1):
        box(ga,"NicheShelfCorbels","StairStone",(x+side*radius*.61,13.733,3.296),
            (.157,.173,.204),bevel=.021)
    shell_center = Vector((x,13.739,4.825))
    for i in range(1,10):
        angle = i*math.pi/10
        end = Vector((x+radius*.88*math.cos(angle),13.737,
                      spring+rise*.81*math.sin(angle)))
        tube(ga,"NicheShellRibs","LandingGilt",[shell_center.lerp(end,t) for t in (.11,.54,1)],
             .012,8,frame=(0,1,0))

    figure_y = 13.616 if outer else 13.537
    if outer and turn>0:
        hero_figure(x,figure_y,3.628)
    else:
        niche_figure(x,figure_y,turn,3.628)
    box(ga,"NicheFigurePlinth","LandingLimestone",(x,figure_y,3.623),
        (.409,.270,.041),bevel=.012)
    light("NicheSculptureKey",(x+turn*(-.76 if outer else .65),12.32,4.96),92,(1,.84,.69),.35,3.15,
          target=(x,figure_y,4.37),unity=1.75 if outer else 1.84,angle=62,shadows=True)


def mezz_relief_strip(x, radius, rise, base, spring):
    bm = mesh(ga,"MezzPortalChasedBand","LandingRelief")
    xz = [(radius,base+.172)]
    xz += [(radius*math.cos(a),spring+rise*math.sin(a)) for a in np.linspace(0,math.pi,61)]
    xz.append((-radius,base+.172))
    distance = 0
    rings = []
    uv = {}
    for i,(u,z) in enumerate(xz):
        if i:
            distance += math.dist(xz[i-1],xz[i])
        q = min(max((z-spring)/rise,0),1)
        normal = Vector((u/radius,0,q*.76))
        ring = [bm.verts.new(Vector((x+u,y,z)) + normal*offset)
                for offset,y in ((.059,13.421),(.071,13.402),(.137,13.402),(.149,13.421))]
        uv.update({v:(distance*2, j/3) for j,v in enumerate(ring)})
        rings.append(ring)
    join_rings(bm,rings,True)
    layer = bm.loops.layers.uv.verify()
    authored_uvs.add(bm)
    faces = {face for ring in rings for vertex in ring for face in vertex.link_faces}
    for face in faces:
        cap = len({uv[vertex][0] for vertex in face.verts}) == 1
        for loop in face.loops:
            if cap:
                loop[layer].uv = (loop.vert.co.x*.5,loop.vert.co.y*.5)
            else:
                loop[layer].uv = uv[loop.vert]


def landing_sconce(x, side):
    y,z = 13.725,4.58
    # The reflector and arm sit on the masonry beside the passage.
    lathe(ga,"LandingSconceBack","LandingGilt",x,z,
          [(y-.081,.067),(y-.074,.109),(y-.061,.126),(y-.042,.131),(y+.067,.138)],
          32,axis="y",smooth=True)
    for i in range(16):
        a = i*math.tau/16
        xx,zz = x+.111*math.sin(a),z+.111*math.cos(a)
        lathe(ga,"LandingSconceBeads","LandingGilt",xx,zz,
              [(y-.083,.008),(y-.080,.012),(y-.058,.011)],9,axis="y")
    arm = [(x,y-.051,z-.12),(x,y-.141,z-.18),(x,y-.246,z-.127),
           (x,y-.289,z-.033),(x,y-.285,z+.060)]
    tube(ga,"LandingSconceArm","LandingGilt",arm,.029,12,frame=(1,0,0))
    lathe(ga,"LandingSconceCup","LandingGilt",x,y-.293,
          [(z+.029,.040),(z+.066,.065),(z+.106,.072),(z+.126,.060)],24,smooth=True)
    lathe(ga,"LandingSconceMantle","LandingLamp",x,y-.293,
          [(z+.111,.034),(z+.160,.051),(z+.206,.051),
           (z+.256,.039),(z+.294,.023),(z+.309,.008)],26,smooth=True)
    light("Landing Sconce Side Light",(x,y-.537,z+.26),135,(1,.82,.64),.34,6,
          target=(side*8.96,13.15,5.36),unity=3.17,angle=105,shadows=True,bake="mixed")
    light("Landing Sconce Floor Bounce",(x,y-.67,z-.13),46,(1,.82,.66),.63,5.5,
          target=(side*7.40,12.32,3.22),unity=.89,angle=103,bake="baked")
    light("Landing Arch Bounce",(side*8.69,11.68,4.04),39,(.90,.92,1),.58,4.35,
          target=(side*7.77,13.58,5.74),unity=.72,angle=91,bake="baked")


def gallery_entry(x):
    radius, rise, base, spring = 1.103,.558,3.21,5.29
    vertical_arch(ga,"MezzPortal","LandingPlaster",(x,13.82),(1,0),
                  radius,rise,base,spring,.218,.782,44)
    # Continuous rounded beads turn into short returns at the jamb feet.
    for offset,y,cross,finish in (
        (.026,13.408,.015,"LandingGilt"), (.164,13.391,.016,"LandingGilt"),
        (.201,13.406,.012,"LandingGilt"),
    ):
        r = radius+offset
        h = rise+offset*.76
        arch = [(x+r*math.cos(a),y,spring+h*math.sin(a)) for a in np.linspace(0,math.pi,65)]
        path = [(x+r,13.45,base+.088),(x+r,y,base+.124),*arch,
                (x-r,y,base+.124),(x-r,13.45,base+.088)]
        tube(ga,"MezzPortalBead",finish,path,cross,10,frame=(0,1,0))
    mezz_relief_strip(x,radius,rise,base,spring)
    for sign in (-1,1):
        jamb = x+sign*(radius+.111)
        box(ga,"MezzPortalPlinth","LandingLimestone",(jamb,13.428,base+.076),
            (.207,.156,.172),bevel=.019)
        box(ga,"MezzPortalPlinthFillet","LandingGilt",(jamb,13.412,base+.161),
            (.203,.132,.031),bevel=.007)
        if x>0:
            box(ga,"MezzPortalFootCavetto","LandingPlaster",(jamb,13.385,base+.038),
                (.202,.084,.062),bevel=.013)
    for i in range(1,12):
        a = math.pi*i/12
        px = x+(radius-.002)*math.cos(a)
        z = spring+(rise-.002)*math.sin(a)
        tube(ga,"MezzPortalSoffitRib","LandingPlaster",[(px,13.467,z),(px,14.191,z)],
             .009,7,frame=(math.cos(a),0,math.sin(a)))
    intrados = [(x+(radius+.018)*math.cos(i*math.pi/40),13.797,
                 spring+(rise+.016)*math.sin(i*math.pi/40)) for i in range(40,-1,-1)]
    outline = [(x-1.154,13.797,spring),*intrados,
               (x+1.154,13.797,spring),(x+1.154,13.797,5.907),(x-1.154,13.797,5.907)]
    extrude(ga,"MezzPortalSpandrel","Plaster",outline,(0,.407,0),True)
    box(ga,"MezzPortalThreshold","StairStone",(x,14.02,3.202),(2.193,.915,.038),bevel=.010)
    corners = [(x-.81,14.52,3.201),(x+.81,14.52,3.201),
               (x+.81,16.14,3.201),(x-.81,16.14,3.201)]
    decal_panel(ga,"MezzPortalRunner","RunnerVelvet",corners,(0,0,.017),
                (0,x-.81,x+.81,1,14.52,16.14))


# Foyer, with broad central sightline and stairs along the side bays.
compass_y=9.75
compass_scale=1.11
plate(fo,"StreetThreshold","Floor",-10.5,10.5,-2.25,0,0)
plate(fo,"FoyerFloor","Floor",-10.6,10.6,0,14.08,0)
partition(fo,"FrontEnclosure","Plaster","y",.06,-10.57,10.57,0,10.05,[(-2.16,2.16,0,3.53)])
arch_lines(fo,"StreetArch",(0,.27),(1,0),2.1,1.0,0,2.48)
entry_finish.street_vestibule(fo,box,solid,tube,extrude,vertical_arch,light)
partition(fo,"WestWall","Plaster","x",-10.42,.22,13.84,0,10.04,[(2.53,4.39,0,2.84)])
arch_lines(fo,"PublicWestPortal",(-10.21,3.46),(0,1),.88,.60,0,2.24,False)
partition(fo,"EastWall","Plaster","x",10.42,.22,13.84,0,10.04,
          [(3.00,4.96,0,2.96),(8.27,10.37,0,2.73)])
arch_lines(fo,"EastPublicPortal",(10.24,3.98),(0,1),.85,.57,0,2.34,False)
arch_lines(fo,"GreenRoomArch",(10.24,9.32),(0,1),1.03,.62,0,2.18,False)
partition(fo,"ClockWall","Plaster","y",14.0,-10.6,10.6,0,10.05,[
    (-8.27,-6.20,0,2.76),(-2.20,2.20,0,2.89),(6.20,8.27,0,2.76)],depth=.43)
# The upper boxed doors are separate inserts so they can be positioned against the stairs.
# Leave actual upper passages above the low side door pillars.
key=(fo,"ClockWall","Plaster")
meshes.pop(key).free()
key=(ph,fo.name[:2]+"_ClockWall","Black")
meshes.pop(key).free()
floor_doors=[(-8.33,-6.17,0,2.72),(-2.24,2.24,0,2.95),(6.17,8.33,0,2.72)]
partition(fo,"ClockWallLower","Plaster","y",14.0,-10.6,10.6,0,3.172,floor_doors,depth=.43)
partition(fo,"ClockWallUpper","Plaster","y",14.0,-10.6,10.6,3.205,10.05,
          [(-8.40,-6.10,3.205,5.89),(6.10,8.40,3.205,5.89)],depth=.426)
arch_lines(fo,"MainHallPortal",(0,13.64),(1,0),2.19,.77,0,2.17)
vertical_arch(ga,"FoyerPortalSoffit","StairStone",(0,13.212),(1,0),2.17,.77,
              2.165,2.165,.128,.744,38,False)
for i in range(1,18):
    a=i*math.pi/18
    x,z=2.186*math.cos(a),2.169+.782*math.sin(a)
    tube(ga,"FoyerPortalCofferJoints","VaultMoulding",
         [(x,12.856,z),(x,13.550,z)],.014,7)
    if i%3==0:
        tube(ga,"FoyerPortalCofferRibs","PatinatedTrim",
             [(x,12.821,z),(x,13.413,z)],.022,8)
for x in (-2.205,2.205):
    box(fo,"FoyerPortalJambFacing","StairStone",(x,13.229,1.134),
        (.127,.695,2.19),bevel=.026)
    for z in (.136,2.132):
        box(fo,"FoyerPortalJambBelt","VaultMoulding",(x,13.221,z),
            (.20,.732,.122),bevel=.021)
foyer_stair = grand_stair_path()
for side in (-1,1):
    x=side*7.25
    arch_lines(fo,"SideGroundArch",(x,13.66),(1,0),1.03,.72,.012,1.99,False)
    gallery_entry(x)
    landing_sconce(side*5.68,side)
    for near,far in ((4.64,5.875),(8.614,10.18)):
        width = far-near
        xx = side*(near+far)/2
        box(ga,"LandingSkirting","LandingLimestone",(xx,13.775,3.273),
            (width,.085,.155),bevel=.012)
        box(ga,"LandingSkirtingBead","LandingPlaster",(xx,13.751,3.346),
            (width+.018,.100,.044),bevel=.011)
    grand_stair(fo,side,foyer_stair)
    a,b=sorted((side*4.61,side*10.21))
    plate(ga,"MezzPlatforms", "LandingLimestone",a,b,10.60,14.13,3.2,.41)
    for a,b in ((4.64,5.83),(8.78,10.16)):
        rail(ga,"MezzBalustrade",[(side*a,10.68,3.20),(side*b,10.68,3.20)],.19,1.01)
    rail(ga,"MezzInner",[(side*4.64,10.795,3.20),(side*4.64,13.68,3.20)],.19,1.01)
    box(ga,"MezzFascia","LandingPlaster",(side*7.42,10.61,3.00),(5.61,.29,.49),bevel=.034)
    box(ga,"MezzFasciaGold","LandingGilt",(side*7.42,10.442,3.04),(5.56,.07,.09),bevel=.012)
    for x in (side*4.76,side*9.98):
        gate_x=x
        box(ga,"StairNewel","LandingMarble",(gate_x,10.67,3.64),(.29,.34,.89),bevel=.022)
    for y in (1.42,5.00,8.56,12.32):
        x=side*(9.56 if y<6.0 else 9.88)
        pillar(fo,"FoyerOrder",x,y,0,7.64,.42,landing=y==12.32)
        if y in (5.0,12.32):
            candelabra(fo,"FoyerSconce",x-side*.53,y-.18,2.79,False)
    for y in (2.98,6.76,10.43):
        # Side wall panels recess behind the full-height foreground order.
        if y==2.98 or (side>0 and 8.1<y<11):
            continue
        box(fo,"SidePanels", "Marble",(side*10.21,y,1.32),(.17,2.63,2.58),bevel=.042)
        box(fo,"SidePanels", "Plaster",(side*10.095,y,1.49),(.09,2.30,1.97),bevel=.036)
        box(fo,"SidePanelsGold", "Brass",(side*10.026,y,2.42),(.064,2.38,.074),bevel=.011)
    for x in (side*2.60,side*8.83):
        pillar(fo,"ClockOrder",x,13.24,0,6.30,.49 if abs(x)<3 else .41,landing=abs(x)>8,featured=x>8)
        if abs(x)<3:
            candelabra(fo,"ClockOrderLamps",x,12.57,2.80,False)
            light("CapitalWash",(side*1.62,10.72,6.39),120,(1,.84,.65),.51,5.0,
                  target=(x,13.19,5.96),unity=3.1,angle=58)
    for x,y,r in ((side*8.83,13.24,.41),(side*9.88,12.32,.42)):
        lathe(ga,"ColumnFloorCollar","StairStone",x,y,
              [(3.186,r*1.161),(3.205,r*1.161),(3.220,r*1.09),(3.234,r*.928)],40)
    sculpture_niche(side*3.82, False, side)
    sculpture_niche(side*9.63, True, side)
    # The center medallion is framed by a double inlaid guide on each approach.
    for x in (side*.86,side*.98):
        gap=math.sqrt((1.95*compass_scale)**2-x*x)
        for near,far in ((1.21,compass_y-gap-.009),(compass_y+gap+.009,13.55)):
            box(fo,"FloorBorder","Black",(x,(near+far)/2,.008),(.031,far-near,.023),bevel=.003)
    box(fo,"FloorBorder","Black",(side*8.70,4.32,.008),(.027,5.1,.023),bevel=.003)
    x=side*4.28
    for zz,w,dep,h in ((.128,.57,.55,.27),(2.38,.58,.53,.15)):
        box(fo,"FoyerEngagedStonework","Ivory",(x,13.61,zz),(w,dep,h),bevel=.028)
    box(fo,"FoyerEngagedStonework","Lime",(x,13.72,1.29),(.37,.44,2.12),bevel=.024)
    box(ph,"01_FoyerEngagedStonework","Black",(x,13.67,1.14),(.467,.42,2.29))
    light("FoyerPierBounce",(side*3.77,10.53,4.53),230,(1,.79,.54),.96,9.7,
          target=(side*2.67,13.23,3.59),unity=4.7,angle=78)
    light("FoyerBalustradeBounce",(side*6.49,7.88,5.84),173,(1,.81,.62),1.30,7.8,
          target=(side*6.42,11.48,3.58),unity=3.35,angle=88)
    light("LowerMarbleBounce",(side*3.25,7.52,3.31),152,(1,.83,.67),.91,8.2,
          target=(side*6.80,9.25,1.39),unity=3.16,angle=86)
    light("FoyerEntrySideWash",(side*2.81,3.96,3.71),138,(1,.78,.52),.80,7.1,
          target=(side*5.84,6.01,.74),unity=2.56,angle=81)
for x,r in ((-8.33,1.41),(-4.58,1.68),(0,2.16),(4.58,1.68),(8.33,1.41)):
    fanlight(ga,"UpperWindows",x,13.64,7.78,r,1.52 if abs(x)<2 else 1.28)
    arch_lines(ga,"WindowBayOrders",(x,13.39),(1,0),r+.13,1.32,6.35,7.62,False)
    lamp(ga,"WindowLamps",(x,13.17,8.39),105,"ClerestoryLamp",.25,6.3)
# Main connecting arches and a deep central cartouche, visible below the clock.
for x,r in ((-6.10,2.34),(0,2.47),(6.10,2.34)):
    arch_lines(ga,"CrossArches",(x,13.07),(1,0),r,1.04,5.54,6.36)
    throat=.66 if abs(x)<.10 else .93
    front=13.21-throat
    vertical_arch(ga,"CofferedArchSoffits","CapitalIvory",(x,(front+13.21)/2),
                  (1,0),r-.016,1.023,6.36,6.36,.168,throat,48,False)
    for depth,rad,metal in ((front-.021,.037,"VaultMoulding"),(front+.145,.021,"Brass"),
                             (13.194,.026,"VaultMoulding")):
        tube(ga,"CofferedArchMouldings",metal,
             [(x+(r+.057)*math.cos(i*math.pi/52),depth,
               6.36+1.079*math.sin(i*math.pi/52)) for i in range(53)],rad,8,frame=(0,1,0))
    for i in range(1,15):
        alpha=i*math.pi/15
        u=x+(r-.029)*math.cos(alpha)
        zz=6.36+1.008*math.sin(alpha)
        tube(ga,"CofferedArchJoints","VaultMoulding",
             [(u,front+.035,zz),(u,13.187,zz)],.013,6,frame=(0,0,1))
        ud=x+(r+.109)*math.cos(alpha)
        zd=6.36+1.135*math.sin(alpha)
        box(ga,"CofferedArchDentils","VaultMoulding",(ud,front+.005,zd),
            (.086,.10,.061),bevel=.012)
        if i%2:
            lathe(ga,"CofferedArchRosettes","ReliefLeaf",u,(front+13.21)/2,
                  [(zz-.052,.018),(zz-.032,.049),(zz+.006,.045)],10)
    light("ArchedSoffitBounce",(x,10.45,5.46),177,(1,.80,.57),1.17,5.8,
          target=(x,12.87,6.95),unity=3.16,angle=96)
for z,depth,h,mat in ((6.42,.48,.25,"Ivory"),(7.46,.54,.22,"Brass"),(7.66,.72,.16,"Ivory"),
                      (9.61,.47,.20,"Brass"),(9.85,.65,.23,"Ivory")):
    box(ga,"FoyerEntablature",mat,(0,13.92-depth*.28,z),(20.37,depth,h),bevel=.027)
for i in range(76):
    x=(i-37.5)*.26
    box(ga,"EntablatureDentils","Gold",(x,13.506,7.52),(.145,.152,.127),bevel=.011)
box(ga,"ClockBalc","Ivory",(0,13.19,4.47),(4.49,.84,.40),bevel=.072)
box(ga,"CentralInset","Marble",(0,13.66,5.32),(3.92,.32,1.27),bevel=.071)
box(ga,"CentralInset","Enamel",(0,13.46,5.34),(3.66,.14,1.02),bevel=.051)
for z in (4.79,5.92):
    box(ga,"CentralInsetTrim","Brass",(0,13.35,z+.027),(4.12,.23,.12),bevel=.018)
for x in (-1.889,1.889):
    box(ga,"CentralInsetJambs","CarvedOak",(x,13.318,5.353),(.145,.267,1.073),bevel=.027)
    for z in (4.913,5.760):
        box(ga,"CentralInsetJambCaps","VaultMoulding",(x,13.179,z),(.194,.105,.121),bevel=.022)
for j in range(4):
    z=4.975+j*.216
    for i in range(15):
        x=(i-7)*.223
        y=13.379 if (i+j)%2 else 13.374
        points=[(x,y,z+.104),(x+.111,y,z),(x,y,z-.104),(x-.111,y,z),(x,y,z+.104)]
        tube(ga,"CentralBronzeLattice","PatinatedTrim",points,.016,7,frame=(0,1,0))
        if (i+j)%2==0:
            lathe(ga,"CentralLatticeButtons","Brass",x+.111,z,[(13.344,.017),(13.368,.027),(13.394,.024)],8,"y")
vertical_arch(ga,"FoyerGrillePediment","StairStone",(0,13.365),(1,0),
              1.525,.306,6.033,6.033,.136,.287,35,False)
vertical_arch(ga,"FoyerGrillePedimentBead","VaultMoulding",(0,13.202),(1,0),
              1.573,.337,6.044,6.044,.049,.069,37,False)
for i in range(9):
    a=(i+1)*math.pi/10
    p=(.026*math.cos(a),13.183,6.029)
    tube(ga,"FoyerPedimentFan","Brass",[p,(.423*math.cos(a),13.193,
          6.033+.239*math.sin(a))],.017,7,frame=(0,1,0))
box(ga,"ClockHanger","Black",(0,13.15,7.32),(.49,.70,.43),bevel=.036)
lathe(ga,"Clock","Black",0,7.32,[(12.71,.79),(12.92,.79),(13.02,.71)],60,"y")
lathe(ga,"ClockGold","Brass",0,7.32,[(12.598,.738),(12.72,.771),(12.773,.728)],60,"y")
lathe(ga,"ClockDial","Ivory",0,7.32,[(12.558,.634),(12.631,.634)],56,"y")
for i in range(12):
    a=i*math.tau/12
    p=(.54*math.sin(a),12.90,7.32+.54*math.cos(a))
    lathe(ga,"ClockMarkers","Black",p[0],p[2],[(12.522,.030),(12.564,.030)],10,"y")
for angle,length in ((-.82,.39),(1.66,.52)):
    tube(ga,"ClockHands","Black",[(0,12.506,7.32),
        (length*math.sin(angle),12.506,7.32+length*math.cos(angle))],.030,8)
lathe(ga,"ClockPivot","Gold",0,7.32,[(12.485,.068),(12.536,.068)],10,"y")
floor_inlay(fo,0,compass_y,.018,compass_scale)
light("ClockFaceFill",(0,11.27,7.73),45,(1,.83,.61),.65,3.7,
      target=(0,12.55,7.30),unity=2.4,angle=91)

# Foyer ceiling fresco and the plaster surround are separate editable parts.
plate(fo,"FoyerCeiling","Plaster",-10.57,10.57,.10,14.17,10.17,.25)
outline=ceiling_border(fo,"FrescoBorder",(0,7.0),7.48,5.26,9.89)
decal_panel(fo,"PaintedFoyerCeiling","Fresco",[(p[0]*.994,7+(p[1]-7)*.994,9.893) for p in outline],
            (0,0,.055),(0,-7.48,7.48,1,1.74,12.26))
for xx in (-6,6):
    lamp(fo,"CeilingGlobe",(xx,7,9.66),110,"CeilingGlobe",.18,8,.13)
for y in (2.4,7.3,12.0):
    light("FoyerWarmFill",(0,y,7.52),750,(1,.86,.72),4.5,13.4,target=(0,y,0),
          unity=9.8 if y!=12.0 else 6.9,angle=106,shadows=y==7.3)
for x in (-4.8,4.8):
    light("ClerestoryFill",(x,13.18,8.52),575,(.85,.87,1),2.8,13,target=(x,6.8,2.9),
          unity=6.6,angle=90)


def box_curve(turn_depth,shoulder=0):
    arm=[(-8.62-.49*math.sin(i*math.pi/46),41.37-i*15.67/46,0) for i in range(47)]
    turn=[]
    for i in range(1,76):
        a=i*math.pi/76
        span=math.cos(a)
        depth=math.sin(a)
        # The rear boxes read as a broad curve with a tighter turn at either shoulder.
        turn.append((-8.62*span,25.70-turn_depth*depth+shoulder*depth**2*span**2,0))
    other=[(-x,y,z) for x,y,z in reversed(arm)]
    return arm+turn+other


def deck(area, part, z, high=False):
    y0,y1=14.16,41.39
    points=[(v.x,v.y,z-.32) for v in gallery_curves[high]]
    if high:
        points.extend([(10.46,y1,z-.32),(10.46,35.12,z-.32)])
    points.extend([(12.31,35.12 if high else y1,z-.32),(12.31,y0,z-.32),
                   (-12.31,y0,z-.32),(-12.31,35.12 if high else y1,z-.32)])
    if high:
        points.extend([(-10.46,35.12,z-.32),(-10.46,y1,z-.32)])
    extrude(area,part,"Wood",points,(0,0,.32),True)
    extrude(ph,area.name[:2]+"_"+part,"Black",points,(0,0,.32),True)


pit_half_width=7.18
pit_front=40.12
pit_rear=43.82
pit_level=-2.13
pit_entry_x=-8.70
pit_entry_width=1.82
pit_entry_left=pit_entry_x-pit_entry_width/2
pit_entry_right=pit_entry_x+pit_entry_width/2
pit_entry_head=37.13
pit_entry_foot=40.34
pit_entry_end=41.96
pit_door_start=40.45
pit_door_end=41.86
outside=opera_rake.OUTER_EDGE
stair_aisles=mesh(hh,"StallFloor","Parquet")
material_slots[stair_aisles]=["Parquet","GalleryWalnut"]
stair_collision=mesh(ph,"03_StallFloor","Black")
for left,right,far in ((-12.47,pit_entry_left,42.12),
                       (pit_entry_left,-outside,pit_entry_head),
                       (outside,12.47,42.12)):
    opera_rake.side_aisle(stair_aisles,left,right,14.082,far,riser_slot=1)
    opera_rake.side_aisle(stair_collision,left,right,14.082,far)
for left,right,near in ((-outside,-pit_half_width,pit_front),
                         (pit_half_width,outside,pit_front),
                         (pit_entry_left,-outside,pit_entry_end)):
    plate(hh,"StallFloor","Parquet",left,right,near,42.12,0)
for i in range(12):
    y=15.10+i*2.25
    for side in (-1,1):
        x=side*11.90
        box(hh,"HouseDado","Red",(x,y,1.039),(.24,2.08,2.11),bevel=.050)
        for z in (.17,1.91,2.12):
            box(hh,"HouseDadoTrim","Ivory",(x-side*.102,y,z),(.27,2.16,.115),bevel=.015)
        if i%2==1:
            light("StallsSconce",(side*10.62,y,1.96),85,(1,.63,.34),.29,7)
        for shift in (-.939,.939):
            box(hh,"StallsWallStiles","PatinatedTrim",(x-side*.147,y+shift,1.055),
                (.085,.088,1.68),bevel=.019)
        for z in (.262,1.829):
            box(hh,"StallsWallRails","VaultMoulding",(x-side*.141,y,z),
                (.071,1.894,.082),bevel=.013)
        for dy,dz,depth,finish in ((.46,.508,.175,"PatinatedTrim"),(.406,.449,.216,"Brass")):
            tube(hh,"DadoCartouche",finish,
                 [(x-side*depth,y+dy*math.cos(k*math.tau/36),
                   1.047+dz*math.sin(k*math.tau/36)) for k in range(37)],
                 .028 if depth<.2 else .017,8,frame=(1,0,0))
for s in (-1,1):
    partition(hh,"HouseSideShell","Damask","x",s*12.33,14.17,42.22,0,11.46,depth=.33)
partition(hh,"HouseRearShell","Damask","y",14.19,-12.5,12.5,0,9.9,[
          (-8.33,-6.17,0,2.76),(-2.24,2.24,0,2.95),(6.17,8.33,0,2.76),
          ],depth=.14)
# A single wall with different apertures on the balcony storey.
for a in (hh,ph):
    pending=(a,"HouseRearShell" if a==hh else "03_HouseRearShell","Damask" if a==hh else "Black")
    meshes.pop(pending).free()
partition(hh,"HouseRearGrade","Damask","y",14.297,-12.5,12.5,.004,3.162,
          [(-8.34,-6.17,0,2.76),(-2.25,2.25,0,2.95),(6.17,8.34,0,2.76)],depth=.146)
partition(hh,"HouseRearMezz","Damask","y",14.298,-12.5,12.5,3.209,11.45,
          [(-8.41,-6.09,3.204,5.89),(6.09,8.41,3.204,5.89)],depth=.144)
def theatre_chair(area,x,y,z,yaw):
    box(area,"SeatFrames","Wood",(x,y,z+.24),(.55,.63,.47),yaw,.035)
    box(area,"SeatSeats","Red",(x,y+.05,z+.475),(.64,.57,.19),yaw,.085)
    box(area,"SeatBacks","Crimson",(x,y-.27,z+.78),(.61,.21,.66),yaw,.093)
    box(area,"SeatBackWood","Wood",(x,y-.377,z+.77),(.55,.076,.49),yaw,.037)
    for dx in (-.30,.30):
        box(area,"SeatArmrests","Wood",(x+dx,y+.012,z+.57),(.068,.52,.070),yaw,.020)
        box(area,"SeatArmSupports","Wood",(x+dx,y+.07,z+.414),(.076,.155,.31),yaw,.014)


# The central stair and both seating blocks share the same row elevations.
terraces=mesh(hh,"StudioStallSeatTerraces","Parquet")
material_slots[terraces]=["Parquet","GalleryWalnut"]
opera_rake.terraces(terraces,14.082,pit_front,riser_slot=1)
opera_rake.terraces(mesh(ph,"03_StallSeatTerraces","Black"),14.082,pit_front)
opera_rake.runner(mesh,join_rings,authored_uvs,hh)
for s in (-1,1):
    solid(hh,"StudioStairBase","Red",(s*11.90,33.68,-.198),(.24,5.17,.412))
    for near,far,z in opera_rake.tread_runs(opera_rake.SIDE_STEPS,14.34,37.11):
        box(hh,"RakedHouseSkirting","GalleryWalnut",(s*11.745,(near+far)/2,z+.045),
            (.076,far-near,.125),bevel=.009)
    # Guard the level side landing wherever the seats continue to a lower tread.
    guard_end=37.02 if s<0 else 38.75
    rail(hh,"StudioStairFrontGuard",[(s*7.82,36.15,0),(s*7.82,guard_end,0)],
         .115,.94,True,"GalleryWalnut")
    for row in range(opera_rake.ROW_COUNT):
        height=opera_rake.row_height(row)
        for k in range(8):
            x=s*(1.67+k*.81)
            y=opera_rake.row_y(row,x)
            z=height
            yaw=-s*(.10+.007*abs(x))
            theatre_chair(hh,x,y,z,yaw)
            open_seat_numbers.plaque(hh,mesh,authored_uvs,(x,y,z),yaw,True,row,s,k)
            plate_shift=Vector((.008,-.420,0))
            plate_shift.rotate(Matrix.Rotation(yaw,3,"Z"))
            box(hh,"StallsSeatBackNumberPlates","PatinatedTrim",
                (x+plate_shift.x,y+plate_shift.y,z+.901),(.121,.028,.054),yaw,.009)
            # Fit the curve of the seats so the gaps between treads are walkable.
            box(ph,"03_SeatRows","Black",(x,y,height+.47),(.63,.70,.95),yaw)
for seq in range(5):
    y=18.22+seq*5.0
    light("StallsAmbient",(0,y,4.90),106,(1,.73,.51),.52,8.4)
for side in (-1,1):
    for y in (23.84,34.96):
        light("StallsWallBounce",(side*8.05,y,2.21),146,(.89,.76,.62),.96,8.6,
              target=(side*10.28,y+1.22,1.27),unity=2.37,angle=103)
    for y in (24.96,30.62,35.97):
        light("FasciaRakingFill",(side*5.17,y-1.47,5.77),111,(1,.83,.67),.67,6.1,
              target=(side*8.76,y,3.62),unity=1.97,angle=81)

lower_circle=sample_polyline(box_curve(3.08,1.55),164)
# Keep the box divisions registered to the existing side bays while opening the central sightline.
for point in lower_circle:
    point.y-=2.85*math.exp(-(point.x/4.36)**4)
gallery_curves={False:lower_circle, True:sample_polyline(box_curve(5.88),164)}
box_bays=22
open_bays=range(7,15)


def stage_box_path(sign):
    edge = ((8.62,41.39),(8.73,42.07),(8.46,42.72),(7.93,43.30),
            (7.59,43.86),(7.52,44.26),(7.67,44.63),(8.09,44.85),
            (8.74,44.91),(9.40,44.87),(10.04,44.79))
    return sample_polyline([(sign*x,y,0) for x,y in edge],34)


def gallery_fascia_path(centre,join_stage):
    left = list(reversed(stage_box_path(-1)[1:])) if join_stage else []
    right = stage_box_path(1)[1:] if join_stage else []
    return box_fascia.FasciaPath(left + centre + right,len(left),len(centre))


def fascia_body(area,part,path,profile,z,start,end,bays=0):
    slots = list(dict.fromkeys(finish for _,_,finish in profile))
    bm = mesh(area,part,slots[0])
    authored_uvs.add(bm)
    material_slots[bm] = slots
    box_fascia.sweep(bm,path,profile,z,start,end,slots,bays=bays)


def fascia_point(path,progress,offset,height):
    station = path.central(progress)
    bulge = path.bulge(station,box_bays)
    return path.point(station,offset,height+bulge)


def fascia_oval(path,bay,z,radius,height,offset,segments=32):
    return [fascia_point(path,(bay+.5+radius*math.cos(i*math.tau/segments))/box_bays,
                         offset,z+height*math.sin(i*math.tau/segments))
            for i in range(segments+1)]


def cabinet_carving(path,bay,z):
    crest = z+.494
    bm = mesh(bo,"BoxEnamelCartouches","BoxFasciaEnamel")
    profiles = ((.164,.114,-.232),(.167,.113,-.255),(.161,.109,-.272),
                (.150,.100,-.279),(.115,.078,-.280))
    rings = [[bm.verts.new(v) for v in fascia_oval(path,bay,crest,w,h,offset)[:-1]]
             for w,h,offset in profiles]
    smooth_rings(bm,rings)
    for width,height,offset,radius in ((.171,.125,-.264,.017),(.150,.103,-.282,.009)):
        tube(bo,"BoxCartoucheBeads","BoxFasciaGilt",
             fascia_oval(path,bay,crest,width,height,offset),radius,8)
    centre = path.central((bay+.5)/box_bays)
    _,tangent = path.frame(centre)
    forward = Vector((-tangent.y,tangent.x,0))
    for side in (-1,1):
        # Boxwood leaf stems rise off the carved band. Chased gold sits on the crest of the curve.
        stem = []
        for i in range(30):
            t = i/29
            u = .167+.281*t
            vertical = .066*math.sin(t*math.pi)-.039*t
            lift = crest+vertical
            stem.append(fascia_point(path,(bay+.5+side*u)/box_bays,-.244,lift))
        tube(bo,"BoxLeafStem","BoxFasciaGilt",stem,.012,8,frame=forward)
        scroll = []
        for i in range(28):
            t = i/27
            a = .56+t*math.tau*1.06
            roll = .069*(1-t)+.018
            u = .283+roll*math.cos(a)
            h = .040+roll*math.sin(a)*1.22
            scroll.append(fascia_point(path,(bay+.5+side*u)/box_bays,-.244,crest+h))
        tube(bo,"BoxScrollRelief","BoxFasciaGilt",scroll,.014,9,frame=forward)
        for i in range(3):
            p = (bay+.50+side*(.240+.064*i))/box_bays
            root = fascia_point(path,p,-.241,crest-.073+.016*i)
            _,direction = path.frame(path.central(p))
            across = Vector((direction.x,direction.y,0))
            normal = Vector((-across.y,across.x,0))
            acanthus(bo,"BoxLeafRelief","BoxFasciaOak",root,across,normal,
                     .029-.003*i,.102-.009*i,.013,side*(.042+.006*i))
    sprig = [fascia_point(path,(bay+.5+i*.016)/box_bays,-.286,
                          crest-.013+.046*(1-(i/5)**2)) for i in range(-5,6)]
    tube(bo,"BoxCartoucheSprig","BoxFasciaGilt",sprig,.009,8)


deck(bo,"DressCircle",3.20)
deck(bo,"UpperCircle",6.24,True)

# A shallow timber soffit follows the cut back above the stalls entry.
lip=[(p.x,p.y,2.824) for p in gallery_curves[False] if p.y<30]
curved_band(bo,"StallsCircleSoffitRim","WorkOak",lip,
            [(-.174,-.094),(-.114,-.153),(.220,-.127),(.238,.052),(-.121,.074)])
curved_band(bo,"StallsCircleLinedEdge","VaultMoulding",lip[1:-1],
            [(-.199,-.086),(-.181,-.119),(-.139,-.096),(-.154,-.056)])
for point in sample_polyline(lip,59)[1:-1]:
    box(bo,"StallsCircleDentils","CarvedOak",(point.x,point.y-.094,2.694),
        (.135,.176,.094),bevel=.018)
for x in (-6.50,-5.20,-3.90,-2.60,-1.30,0,1.30,2.60,3.90,5.20,6.50):
    edge=min(lip,key=lambda p: abs(p[0]-x))[1]-.245
    near=14.49
    box(bo,"StallsCircleCofferRibs","StallsCofferTrim",(x,(near+edge)/2,2.804),
        (.082,edge-near,.145),bevel=.022)
    if abs(x)<5.25:
        box(bo,"StallsCircleCofferCrossRails","StallsCofferTrim",(x,16.43,2.799),
            (1.224,.077,.13),bevel=.021)
entry_finish.stalls_coffers(bo,lip,box,tube,extrude,light)
for x in (-3.55,3.55):
    light("StallsSoffitRake",(x,17.42,1.96),92,(1,.72,.52),.58,4.4,
          target=(x*.49,18.22,2.81),unity=1.18,angle=112)
light("RearRunnerKey",(0,17.58,2.77),205,(1,.85,.72),1.6,8.1,
      target=(0,20.25,.038),unity=4.51,angle=78)
for y in (26.42,33.72):
    light("RunnerKey",(0,y,6.94),214,(1,.82,.66),1.8,12.2,
          target=(0,y+2.74,.038),unity=4.46,angle=85)
# The rear of the circle is open seating under the upper deck.
for side in (-1,1):
    x0,x1=sorted((side*1.22,side*5.62))
    for row in range(4):
        y=15.21+row*1.18
        height=3.20+(3-row)*.105
        if row<3:
            plate(bo,"CircleSeatTreads","Carpet",x0,x1,y-.56,y+.62,height,(3-row)*.105)
        for seat in range(6):
            x=side*(1.61+seat*.714)
            theatre_chair(bo,x,y,height+.006,-side*.092)
            open_seat_numbers.plaque(bo,mesh,authored_uvs,(x,y,height+.006),-side*.092,False,row,side,seat)
        box(ph,"04_CircleSeatRows","Black",(side*3.43,y-.06,height+.46),
            (4.27,.68,.91))
    light("CircleRailBounce",(side*1.92,18.17,5.01),135,(1,.77,.45),.62,7,
          target=(side*4.04,21.83,4.05),unity=3.05,angle=88)
for x in np.linspace(-6.30,6.30,10):
    rear=14.52
    edge=25.70-5.88*math.sqrt(1-(x/8.62)**2)-.095
    box(bo,"CircleSoffitRibs","VaultMoulding",(float(x),(rear+edge)/2,5.886),
        (.048,edge-rear,.068),bevel=.011)
for side in (-1,1):
    stair(bo,"GalleryStair"+str(side),
          lambda t,s=side:(s*box_samples.GALLERY_STAIR_CENTER,35.12+6.27*t),
          box_samples.GALLERY_STAIR_WIDTH,3.20,3.04,18)
    plate(bo,"UpperLandings","Wood",*sorted((side*8.60,side*12.29)),41.39,42.62,6.24)
    rail(bo,"UpperLandingEnd",[(side*8.67,42.48,6.24),(side*12.19,42.48,6.24)],.14,.99,False)
    rail(bo,"UpperStairEdge",[(side*10.39,35.19,6.24),(side*10.39,41.35,6.24)],.12,.99,False)
    tube(bo,"GalleryChairRail","Brass",[(side*12.07,35.00,4.25),(side*12.07,41.56,4.25)],.065)
upper_box_aims=[]
private_boxes=[]
box_back_joints=[]
for tier,z in enumerate((3.20,6.24)):
    curve=gallery_curves[bool(tier)]
    # Visual profiles use a common sweep. The deck, layout stations and guard collision use the original path.
    pts = [(v.x,v.y,z) for v in curve]
    path = gallery_fascia_path(curve,tier==0)
    name = "BoxFasciaDress" if tier==0 else "BoxFasciaUpper"
    fascia_body(bo,name,path,box_fascia.OUTER,z,0,len(path.points)-1,bays=box_bays)
    curved_band(ph,"04_BoxRail","Black",pts,[(-.16,-.06),(.14,-.06),(.14,.98),(-.16,.98)])
    for bay in range(box_bays):
        cabinet_carving(path,bay,z)
    centers=[]
    for i in range(box_bays+1):
        sample=(len(curve)-1)*i/box_bays
        index=min(int(sample),len(curve)-2)
        centers.append(curve[index].lerp(curve[index+1],sample-index))
    a=round(open_bays.start*(len(pts)-1)/box_bays)
    b=round(open_bays.stop*(len(pts)-1)/box_bays)
    inner_name = "BoxParapetDress" if tier==0 else "BoxParapetUpper"
    fascia_body(bo,inner_name,path,box_fascia.INNER,z,
                path.central(a/(len(pts)-1)),path.central(b/(len(pts)-1)))
    for k,foot in enumerate(centers):
        if open_bays.start < k < open_bays.stop:
            continue
        lathe(bo,"BoxPilasters","Brass",foot.x,foot.y,[(z+.805,.129),(z+.99,.111),
              (z+1.69,.091),(z+1.91,.149),(z+2.03,.119)],14)
    previous_rear_end=None
    for n,(a,b) in enumerate(zip(centers,centers[1:])):
        if n in open_bays:
            previous_rear_end=None
            continue
        mid=(a+b)/2
        d=(b-a).normalized()
        outward=Vector((d.y,-d.x,0))
        yaw=math.atan2(d.y,d.x)
        width=(b-a).length
        c=mid+outward*.034
        r=width/2-.255
        arch_lines(bo,"PrivateBoxArch",(c.x,c.y), (d.x,d.y),r,.74,z+.91,z+1.91,False)
        q=a+d*.23-outward*.184
        mount=a+d*.171+outward*.042
        tube(bo,"BoxSconceBrackets","Brass",[(mount.x,mount.y,z+1.56),
             (mount.x-outward.x*.112,mount.y-outward.y*.112,z+1.465),
             (q.x,q.y,z+1.625)],.030,8)
        lamp(bo,"BoxSconce",(q.x,q.y,z+1.74),76,"BoxPractical",.15,3.9,.056)
        if n%2==0:
            baffle=c-outward*1.15
            baffle -= d*.28
            light("BoxGildingBounce",(baffle.x,baffle.y,z+1.52),109,(1,.81,.64),.62,4.4,
                  target=(q.x,q.y,z+1.25),unity=1.85,angle=91)
        # The red inner wall and its offset doorway make each box readable from across the hall.
        if not (tier==1 and max(a.y,b.y)>33.11):
            stair_entry = tier==0 and n in box_samples.STAIR_BAYS
            depth = 1.247 if c.y>34.2 else 1.37
            door_shift = 0
            door_width = 1.11
            if stair_entry:
                depth -= .060
                door_shift = -.110 if d.y>0 else .110
                door_width = 1.18
            rear = c+outward*depth
            door = rear+d*door_shift
            private_boxes.append({"tier":tier,"bay":n,"front":list(c),"rear":list(door),
                                  "outward":list(outward),"floor":z})
            rear_start,rear_end=rear-d*(width/2),rear+d*(width/2)
            if previous_rear_end is not None:
                joint=(rear_start+previous_rear_end)/2
                gap=(rear_start-previous_rear_end).length
                # Seal through the partition thickness, underneath the two adjacent wall finishes.
                if gap>.001:
                    solid(bo,"StudioBoxClosedRearJoint","BoxInteriorWalnut",
                          (joint.x,joint.y,z+1.261),(gap+.081,.155,2.530),yaw)
                    box_back_joints.append({"point":[joint.x,joint.y,z+1.34],
                                            "normal":[outward.x,outward.y]})
            previous_rear_end=rear_end
            for sign in (-1,1):
                panel_width=(width-door_width)/2-sign*door_shift
                p=rear+d*(sign*(width-panel_width)/2)
                h=2.53
                solid(bo,"BoxBackPartitions","Damask",(p.x,p.y,z+h/2),(panel_width,.13,h),yaw)
            solid(bo,"BoxDoorHeads","Ivory",(rear.x,rear.y,z+2.51),(width-.072,.20,.26),yaw)
            length=1.062 if c.y>34.2 else 1.184
            if tier or a.y<40.92:
                jamb=a+outward*(length/2+.062)
                solid(bo,"BoxDividers","Damask",(jamb.x,jamb.y,z+1.193),(.159,length,2.329),yaw)
                box_interior.divider(bo,box,tube,jamb,d,outward,z,yaw,length)
            box_interior.parapet(bo,mesh,tube,join_rings,path,z,n,box_bays)
            seat_center=c+outward*.52
            box_interior.interior(bo,box,tube,lathe,light,mesh,join_rings,authored_uvs,
                                  rear,seat_center,d,outward,z,yaw,width,n,door_shift,door_width)
            if tier==0:
                box_samples.lower_shell(bo,box,tube,mesh,join_rings,authored_uvs,
                                        c,rear,door,d,outward,z,yaw,width,stair_entry)
                for chair,forward,chair_yaw in box_samples.lower_seats(
                        bo,box,tube,lathe,mesh,join_rings,authored_uvs,c,d,outward,z):
                    p=chair-forward*.038
                    box(ph,"04_StudioBoxSampleLowerChairs","Black",
                        (p.x,p.y,z+.465),(.435,.484,.93),chair_yaw)
            else:
                rise,positions=box_samples.upper_layout(c)
                box_samples.upper_platform(bo,ph,box,c,outward,z,yaw,width,rise)
                seat_floor=z+rise
                for chair,forward,chair_yaw,lift in upper_box_seats.seats(
                        bo,box,tube,lathe,mesh,join_rings,authored_uvs,
                        c,d,outward,seat_floor,positions):
                    if lift:
                        box(ph,"04_BoxSeats","Black",(chair.x,chair.y,seat_floor+(.935+lift)/2),
                            (.435,.526,.935+lift),chair_yaw)
                    else:
                        p=chair-forward*.038
                        box(ph,"04_BoxSeats","Black",(p.x,p.y,seat_floor+.390),(.397,.420,.782),chair_yaw)
                    upper_box_aims.append({"center":[chair.x,chair.y,seat_floor+lift],
                                           "forward":[forward.x,forward.y]})
        else:
            previous_rear_end=None

# Dome surrounds, a painted blue centre and the multi-tier crystal lamp.
dome_depth_scale=.747


def vault_ring(part, finish, rx,ry,z0,rx2,ry2,z1):
    bm=mesh(ro,part,finish)
    rings=[]
    for ax,ay,zz in ((rx,ry,z0-.018),(rx2,ry2,z1-.018),(rx2,ry2,z1+.021),(rx,ry,z0+.021)):
        ry=ay if part=="DomeCove" and ax>10 else ay*dome_depth_scale
        rings.append([bm.verts.new((ax*math.cos(k*math.tau/96),
              28.20+ry*math.sin(k*math.tau/96),zz)) for k in range(96)])
    join_rings(bm,rings+[rings[0]])
    if finish == "DomeFresco":
        for row in rings:
            for vert in row:
                uv_assignment[vert] = (.5+vert.co.x/13.88,.5+(vert.co.y-28.2)/(20.28*dome_depth_scale))


plate(ro,"UpperRoof","Black",-12.53,12.53,14.16,42.24,11.72,.22)
vault_ring("DomeCove","Lime",11.95,13.78,9.94,7.28,10.64,10.42)
vault_ring("DomeSurround","Ivory",7.28,10.64,10.42,6.94,10.14,10.52)
vault_ring("DomeOuterBand","DomeFresco",6.94,10.14,10.52,5.94,8.84,10.77)
vault_ring("DomePaintedField","DomeFresco",5.94,8.84,10.77,1.18,1.72,11.26)
vault_ring("DomeRosette","DomeFresco",1.18,1.72,11.26,.20,.30,11.32)
for rx,ry,z,r in ((7.19,10.50,10.43,.067),(6.96,10.15,10.51,.038),
                  (6.18,9.18,10.70,.033),(5.81,8.65,10.74,.055),
                  (3.22,4.70,10.970,.045),(1.17,1.70,11.222,.063)):
    tube(ro,"DomeTravertineBands","VaultMoulding",
         [(rx*math.cos(i*math.tau/128),28.20+ry*dome_depth_scale*math.sin(i*math.tau/128),z)
          for i in range(129)],r,8)


def dome_xy(r, a, drop=0):
    return (r*6.94*math.cos(a),28.2+r*10.14*dome_depth_scale*math.sin(a),
            11.367-.797*r-drop)


for i in range(20):
    a=i*math.tau/20
    for sign in (-1,1):
        tube(ro,"DomeLyreTracery","VaultMoulding",
             [dome_xy(.17+.295*(j/20),a+sign*.101*math.sin(math.pi*j/20),.018)
              for j in range(21)],.022,7)
    tube(ro,"DomeSunburst","Gold",[dome_xy(.048,a-.031,.036),
         dome_xy(.112,a,.037),dome_xy(.169,a+.019,.034)],.019,7)
for i in range(24):
    a=i*math.tau/24
    rim = []
    for j in range(37):
        t=j*math.tau/36
        lobes=1+.165*math.cos(t*8)
        rim.append(dome_xy(.936+.020*lobes*math.sin(t),
                            a+.033*lobes*math.cos(t),.034))
    tube(ro,"FriezeRocaille","ReliefLeaf",rim,.027,7)
    x,y,z=dome_xy(.936,a,.043)
    lathe(ro,"FriezeRocaille","ReliefLeaf",x,y,[(z-.023,.029),(z-.010,.061),
          (z+.028,.056),(z+.059,.034)],10)
lathe(ro,"DomeCanopy","Brass",0,28.5,[(10.97,.096),(11.021,.206),(11.12,.302),
      (11.223,.354),(11.266,.343),(11.288,.429),(11.343,.421)],32)
# The crystal basket, drum and crown follow the two visible chandelier profiles.
chandelier_y=28.50


def chandelier_point(radius, theta, height):
    return (radius*math.cos(theta),chandelier_y+radius*math.sin(theta),height)


lathe(ro,"ChandelierStem","Brass",0,chandelier_y,[(7.48,.112),(7.56,.190),(7.70,.205),
      (8.06,.116),(8.94,.098),(9.22,.213),(9.38,.198),(9.48,.083),(11.03,.061)],24)
lathe(ro,"ChandelierBowlBoss","Brass",0,chandelier_y,[(7.44,.070),(7.51,.154),
      (7.60,.204),(7.67,.238),(7.73,.221),(7.78,.131)],26)
lathe(ro,"ChandelierFinial","CutGlass",0,chandelier_y,[(7.33,.026),(7.43,.073),
      (7.53,.054),(7.55,.030)],10)
for z,r,metal,thickness in ((7.753,.46,"Brass",.027),(7.977,1.065,"Brass",.040),
                            (8.210,1.267,"Brass",.045),(8.285,1.277,"VaultMoulding",.038),
                            (8.420,1.125,"Brass",.031),(8.710,.788,"Brass",.031),
                            (8.805,.736,"VaultMoulding",.028),(9.144,.385,"Brass",.029),
                            (9.284,.302,"VaultMoulding",.028)):
    tube(ro,"ChandelierMounts",metal,
         [chandelier_point(r,math.tau*i/80,z) for i in range(81)],thickness,8)
basket=((.224,7.690),(.445,7.772),(.719,7.844),(.969,7.944),(1.150,8.066),(1.269,8.216))
for j in range(42):
    a=j*math.tau/42
    spine=[chandelier_point(r,a,z) for r,z in basket]
    tube(ro,"ChandelierBasketRibs","Brass",spine,.016,6,frame=(0,0,1))
    for k,(r,z) in enumerate(basket[1:]):
        x,y,_=chandelier_point(r,a,z)
        w=.038+.014*(k/4)
        lathe(ro,"ChandelierBasketPrisms","CutGlass" if (j+k)%3 else "Crystal",x,y,
              [(z-.11,.014),(z-.064,w),(z+.021,w*.87),(z+.056,.024)],6)
    collar=[chandelier_point(r,a,z) for r,z in ((1.267,8.22),(1.12,8.36),
            (.93,8.51),(.785,8.726),(.743,8.81),(.383,9.16),(.302,9.285))]
    tube(ro,"ChandelierCrownThreads","Brass",collar,.013,6)
    for k,(r,z) in enumerate(((1.145,8.371),(.99,8.515),(.86,8.635),
                             (.741,8.81),(.632,8.91),(.500,9.028),(.362,9.19))):
        x,y,_=chandelier_point(r,a,z)
        w=.039 if r>.65 else .027
        lathe(ro,"ChandelierCrownPrisms","CutGlass" if (j+k)%4 else "Crystal",x,y,
              [(z-.055,.016),(z-.024,w),(z+.041,w*.82),(z+.064,.014)],6)
for z,r,n in ((8.225,1.356,16),(8.768,.825,10),(9.192,.423,6)):
    for j in range(n):
        a=(j+.25)*math.tau/n
        x,y,_=chandelier_point(r,a,z)
        tube(ro,"ChandelierCandleArms","Brass",
             [chandelier_point(r*fac,a,z+height) for fac,height in
              ((.77,.03),(.89,-.070),(.976,-.049),(1,.065))],.021,7)
        lathe(ro,"ChandelierCandlesticks","Brass",x,y,
              [(z+.032,.033),(z+.055,.065),(z+.083,.065),(z+.097,.036)],12)
        lathe(ro,"ChandelierCandles","Ivory",x,y,[(z+.09,.037),(z+.198,.029)],10)
        lathe(ro,"ChandelierCandleFlames","ChandelierFlame",x,y,
              [(z+.195,.018),(z+.217,.040),(z+.266,.031),(z+.307,.006)],7)
for j in range(34):
    a=j*math.tau/34
    x,y,z=chandelier_point(1.244,a,8.211)
    lathe(ro,"ChandelierTeardrops","CutGlass",x,y,
          [(z-.261,.015),(z-.208,.055),(z-.128,.061),(z-.049,.035),(z+.025,.016)],8)
light("ChandelierWarm",(0,28.5,8.34),410,(1,.76,.51),.76,16.0)
light("ChandelierBowlReflection",(0,27.18,7.32),227,(.73,.84,1),.77,5.7,
      target=(0,28.53,7.93),unity=2.76,angle=95)
light("ChandelierCrystal",(0,28.50,8.84),320,(.71,.82,1),.48,12)
for side in (-1,1):
    light("RearHouseAisleGraze",(side*2.55,17.12,2.42),78,(1,.80,.60),.80,7.9,
          target=(side*.94,21.53,.06),unity=2.52,angle=68)
    light("RearHouseAisleCarry",(side*3.28,26.43,2.47),69,(1,.79,.60),.82,6.54,
          target=(side*.92,29.13,.19),unity=1.86,angle=74)

for y in (22.5,34.0,39.3):
    light("VaultBounce",(0,y,7.55),311,(1,.82,.59),4.0,target=(0,y,10.61),
          unity=2.82,angle=114)


def stage_box_return(sign):
    """Continue the lower box past the curtain, above the side wing."""
    edge = stage_box_path(sign)
    deck_points=[(p.x,p.y,2.87) for p in edge]
    deck_points.extend(((sign*10.27,44.77,2.87),(sign*10.27,41.39,2.87)))
    extrude(st,"StageBoxOverhang","CapitalIvory",deck_points,(0,0,.33),True)
    extrude(ph,"06_StageBoxOverhang","Black",deck_points,(0,0,.33),True)
    if sign<0:
        edge.reverse()
    # The front continues through the dress circle sweep. Only the supporting soffit is local.
    soffit = ((-.159,-.390,"BoxFasciaOak"),(-.235,-.348,"BoxFasciaOak"),
              (-.279,-.308,"BoxFasciaGilt"),(-.279,-.282,"BoxFasciaGilt"),
              (-.266,-.268,"BoxFasciaOak"),(-.246,-.208,"BoxFasciaOak"),
              (.181,-.169,"BoxFasciaOak"),(.254,-.348,"BoxFasciaOak"),
              (.244,-.359,"BoxFasciaOak"))
    path = box_fascia.FasciaPath(edge)
    fascia_body(st,"StageBoxSoffit"+("West" if sign<0 else "East"),path,
                soffit,3.20,0,len(edge)-1)
    for i in range(2,len(edge)-1,4):
        p=edge[i]
        tangent=(edge[i+1]-edge[i-1]).normalized()
        face=Vector((tangent.y,-tangent.x,0))
        center=p-face*.247+Vector((0,0,3.569))
        shell=[center+tangent*(.117*math.cos(j*math.tau/20)) +
               Vector((0,0,.085*math.sin(j*math.tau/20))) for j in range(21)]
        tube(st,"StageBoxRocaille","BoxFasciaGilt",shell,.015,9,frame=face)
        corbel=p+face*.032
        box(st,"StageBoxCorbels","CapitalIvory",(corbel.x,corbel.y,2.801),
            (.105,.294,.139),math.atan2(tangent.y,tangent.x),.020)
    curved_band(ph,"06_StageBoxGuard","Black",edge,
        [(-.14,3.17),(.10,3.17),(.10,4.17),(-.14,4.17)])
    rail(st,"StageBoxOuterGuard",[(sign*10.19,41.41,3.20),(sign*10.19,44.65,3.20)],
         .16,.97,False)
    # The stepped base and fluted pier carry the overhang beside the curtain.
    x,y=sign*7.95,44.35
    box(st,"WingPierBases","CapitalIvory",(x,y,1.004),(.89,.78,.27),bevel=.044)
    box(st,"WingPierBases","Marble",(x,y,1.279),(.74,.66,.294),bevel=.035)
    for z,w,depth in ((1.46,.83,.73),(1.55,.75,.68),(2.74,.71,.62),(2.858,.83,.74)):
        box(st,"WingPierMouldings","VaultMoulding",(x,y,z),(w,depth,.092),bevel=.021)
    box(st,"WingReturnPier","CapitalIvory",(x,y,2.17),(.595,.54,1.28))
    box(ph,"06_WingReturnPier","Black",(x,y,1.862),(.72,.66,2.017))
    for u in (-.200,0,.200):
        tube(st,"WingPierFlutes","ReliefLeaf",[(x+u,y-.278,1.56),
            (x+u,y-.278,2.58),(x+u*.68,y-.287,2.752)],.037,9,frame=(0,1,0))
    wall_a,wall_b=sorted((sign*6.22,sign*9.974))
    door_a,door_b=sorted((sign*8.54,sign*9.68))
    partition(st,"StageWingPatternedReturn","Damask","y",45.18,wall_a,wall_b,.867,7.64,
          [(door_a,door_b,.867,2.637)],depth=.22)
    arch_lines(st,"StageWingDoorFrame",(sign*9.11,45.029),(1,0),.50,.36,.88,2.23,False)
    if sign>0:
        light("SideBoxWarmWash",(7.64,43.98,3.83),89,(1,.78,.53),.64,3.7,
              target=(8.06,44.71,2.94),unity=1.53,angle=92)
    else:
        light("SideBoxWarmWash",(-6.78,43.13,3.50),168,(1,.73,.42),.58,6.4,
              target=(-7.90,44.39,2.58),unity=2.22,angle=90)
    light("WingDamaskWash",(sign*7.10,44.03,5.92),97,(1,.66,.48),.56,5.8,
          target=(sign*7.26,45.05,4.38),unity=2.03,angle=97)


# The centre lip sits upstage of the stairs and carries a tiered oak fascia.
def apron_depth(x):
    t=min(1.0,max(0.0,(abs(x)-8.36)/1.62))
    blend=t*t*(3-2*t)
    return (42.38+.0068*x*x)*(1-blend)+42.126*blend


central_apron=[(float(x),apron_depth(x),0) for x in np.linspace(-9.60,9.60,55)]
deck_poly=[(-12.46,42.126,0),*central_apron,(12.46,42.126,0),
           (12.46,51.72,0),(-12.46,51.72,0)]
extrude(st,"BowedStageDeck","StageWood",deck_poly,(0,0,.867),True)
extrude(ph,"06_BowedStageDeck","Black",deck_poly,(0,0,.85),True)
# The stage front bows away from the landings. Extend the lower deck beneath
# the wing stairs and apron so the floor cannot open between those two edges.
for left,right in ((-12.47,-pit_half_width),(pit_half_width,12.47)):
    plate(hh,"ApronApproach","Parquet",left,right,42.12,43.09,0)
fascia=[(x,y,.0) for x,y,_ in central_apron if abs(x)<8.47]
curved_band(st,"ApronPlinth","ApronOak",fascia,
    [(.014,.012),(.086,.019),(.119,.096),(.081,.159),(.008,.159)])
curved_band(st,"ApronFasciaBoards","ApronOak",fascia,
    [(.009,.164),(.028,.199),(.018,.698),(.043,.728),(-.023,.726),(-.028,.168)])
for height,recess in ((.357,.021),(.554,.021),(.728,.050),(.799,.088)):
    tube(st,"ApronBoardMouldings","CarvedOak",
         [(x,y-recess,height) for x,y,_ in fascia],.032 if height>.70 else .012,8)
curved_band(st,"ApronBullnose","StageWood",fascia,
    [(-.045,.771),(.087,.775),(.139,.816),(.104,.865),(-.047,.862)])
for s in (-1,1):
    stair(st,"WingAccess"+str(s),lambda t,sign=s:(sign*10.76,39.45+2.68*t),
          2.06,0,.85,7,support_level=-.225)
    partition(st,"StageWings","Damask","x",s*12.30,42.33,51.58,.85,11.41,depth=.35)
    pillar(st,"StagePilasters",s*7.78,42.29,.85,7.00,.48)
    right_curtain.build(lambda part,finish:mesh(st,part,finish),authored_uvs,s)
    stage_box_return(s)
    light("TiebackKey",(s*6.20,41.95,4.17),96,(1,.76,.47),.50,4.1,
          target=(s*6.78,43.42,2.31),unity=2.42 if s>0 else 2.57,angle=66)
    box(ph,"06_CurtainWing","Black",(s*7.05,42.94,4.22),(2.6,.31,6.75))
    for x,y,h,r in ((4.88,48.04,3.95,.23),(3.92,48.65,3.05,.17)):
        ax=s*x
        moon_scenery.column(lambda part,finish: mesh(st,part,finish),
              lambda *args,**kwargs: box(st,*args,**kwargs),
              lambda *args,**kwargs: lathe(st,*args,**kwargs),
              smooth_rings,ax,y,h,r)
        box(ph,"06_ScenicPillars","Black",(ax,y,.84+h/2),(r*1.85,r*1.85,h+.024))
    scenic_stone_rail(s)
    light("WingFill",(s*9.22,46.82,4.23),240,(1,.67,.38),.55,9,unity=3.9)
    light("StageVelvetKey",(s*5.17,40.23,5.65),176,(1,.78,.65),.89,8.0,
          target=(s*6.59,43.23,3.49),unity=4.65,angle=69,shadows=True,bake="mixed")
    light("StageCurtainEdge",(s*5.81,45.09,4.94),71,(.77,.84,1),.88,4.8,
          target=(s*6.64,43.16,4.29),unity=1.3,angle=58)
    light("StageDeckBounce",(s*3.92,44.55,3.29),97,(1,.84,.68),.55,7.8,unity=2.6,
          bake="baked")
    light("StageGalleryEdge",(s*6.12,41.44,5.52),136,(1,.77,.57),.73,7.5,
          target=(s*9.18,40.71,4.87),unity=3.3,angle=88)
    light("ProsceniumSideRake",(s*4.43,37.81,5.13),190,(1,.81,.61),1.45,10.3,
          target=(s*6.35,42.20,6.45),unity=4.75,angle=97)
for z,r,rise,finish,thick,dy,bead in (
        (6.60,7.33,1.25,"Ivory",.42,0,False),
        (6.48,7.08,1.19,"StageGilding",.24,-.14,False),
        (6.548,7.141,1.275,"StageGilding",.082,-.416,True),
        (6.52,7.79,1.57,"Wood",.61,.16,False),
        (6.61,7.73,1.56,"StageGilding",.093,-.185,True),
):
    vertical_arch(st,"Proscenium",finish,(0,42.38+dy),(1,0),r,rise,
                  .884 if bead else .85,z,thick,.453 if bead else .47,64)
box(st,"ProsceniumCrown","Marble",(0,42.66,9.13),(19.22,.59,1.02),bevel=.066)
for z,dep,mat,h in ((8.71,.68,"Brass",.15),(9.45,.71,"Gold",.12),(9.64,.83,"Ivory",.24)):
    box(st,"ProsceniumCrownCasing",mat,(0,42.45,z),(19.66,dep,h),bevel=.042)
# The house sees the cloth swag and its crest before the steel fly rig.
for bay in range(7):
    center=(bay-3)*1.80
    exterior=(abs(center)/6.30)**2
    layer=mesh(st,"ValanceScallops","StageValance")
    folds=[]
    hem=[]
    for j in range(45):
        u=j/44
        x=center+(u-.5)*1.790
        sag=math.sin(math.pi*u)**.82
        pleat=.092*math.cos(u*math.tau*6+.51*math.sin(u*math.tau))
        cloth_front=42.64+.098*sag+pleat
        crown=7.89-.322*exterior+.042*math.cos(u*math.tau)
        lowest=crown-.083-(.64-.125*exterior)*sag
        folds.append([layer.verts.new(p) for p in (
            (x,cloth_front,lowest),(x,cloth_front+.112,lowest+.014),
            (x,cloth_front+.163,crown-.013),(x,cloth_front-.045,crown),
            (x,cloth_front-.102,lowest+.16+sag*.057))])
        hem.append((x,cloth_front-.013,lowest-.012))
    join_rings(layer,folds,True)
    tube(st,"ValanceBrocadeEdge","SilkGold",hem,.030,11)
    tube(st,"ValanceWovenCord","PatinatedTrim",
         [(x,y-.043,z+.089) for x,y,z in hem],.018,7)
    lower=mesh(st,"ValanceFoldLining","ValanceShadow")
    rings=[]
    lining=hem[2:-2]
    for i,(x,y,z) in enumerate(lining):
        t=math.pi*i/(len(lining)-1)
        extent=.123*math.sin(t)
        rings.append([lower.verts.new(p) for p in
             ((x,y+.082,z-extent-.017),(x,y+.143,z-extent),
              (x,y+.157,z+.16),(x,y+.094,z+.16))])
    join_rings(lower,rings,True)
    for x,y,z in hem[3:-2:4]:
        tube(st,"ValanceFringeDrops","Brass",[(x,y,z),(x+.013,y+.01,z-.073)],.012,7)
    if bay<6:
        x=hem[-1][0]-.014
        y=hem[-1][1]-.039
        z=hem[-1][2]
        lathe(st,"ValanceGatherKnobs","Brass",x,y,
            [(z+.026,.039),(z+.069,.078),(z+.111,.070),(z+.148,.035)],12)

# Gilt ropes follow the dressed edge of the arch, with a cartouche at its centre.
for radius, rise, y, trim, diameter in (
        (7.286,1.364,41.922,"PatinatedTrim",.060),
        (7.489,1.415,42.117,"StageGilding",.044),
        (7.651,1.454,42.103,"StageGilding",.063)):
    line=[(radius*math.cos(i*math.pi/90),y,6.552+rise*math.sin(i*math.pi/90))
          for i in range(91)]
    tube(st,"ProsceniumArchBeads",trim,line,diameter,8,frame=(0,1,0))
for i in range(1,44):
    a=i*math.pi/44
    x=7.59*math.cos(a)
    z=6.554+1.428*math.sin(a)
    box(st,"ProsceniumArchDentils","CarvedOak",(x,41.972,z),
        (.101,.118,.115),bevel=.023)
crest=(0,41.74,8.226)
padded(st,"ProsceniumCartouche","PatinatedTrim",crest,(.877,.251,.547))
for w,h,y,finish,r in ((.426,.260,41.607,"StageGilding",.045),(.354,.213,41.588,"ReliefLeaf",.021)):
    tube(st,"ProsceniumCartoucheFrame",finish,
         [(w*math.cos(i*math.tau/44),y,crest[2]+h*math.sin(i*math.tau/44)) for i in range(45)],
         r,9,frame=(0,1,0))
for side in (-1,1):
    for k in range(4):
        p=(side*(.411+.159*k),41.684,8.188-.039*k)
        acanthus(st,"ProsceniumCartoucheFoliage","ReliefLeaf",p,(side,0,0),(0,-1,0),
                 .091,.208-.014*k,.022,-side*.057)
    tube(st,"ProsceniumCartoucheScrolls","Brass",
         [(side*(.41+.64*i/22),41.673,8.223-.24*i/22+.077*math.sin(i*math.pi/11))
           for i in range(23)],.026,8,frame=(0,1,0))
lyre=[(-.193,41.579,8.330),(-.153,41.57,8.272),(-.128,41.57,8.130),
      (0,41.565,8.085),(.128,41.57,8.130),(.153,41.57,8.272),(.193,41.579,8.330)]
tube(st,"ProsceniumLyre","Gold",lyre,.023,8,frame=(0,1,0))
for x in (-.076,0,.076):
    tube(st,"ProsceniumLyreStrings","SilkGold",[(x,41.564,8.140),(x,41.572,8.298)],.009,7)
tube(st,"ProsceniumLyreStrings","SilkGold",[(-.162,41.570,8.300),(.162,41.570,8.300)],.014,7)
light("ProsceniumCrestRake",(0,37.86,5.89),208,(1,.87,.67),1.48,9.6,
      target=(0,41.943,7.78),unity=4.80,angle=83)
for i in range(31):
    x=(i-15)*.58
    center=(x,42.357,9.084)
    tube(st,"FriezeRosettes","Gold",[(x+.174*math.cos(a*math.tau/16),center[1],
           center[2]+.129*math.sin(a*math.tau/16)) for a in range(17)],.023,7,frame=(0,1,0))
# Tapered masking cloth above the moon drop and the exposed steel fly batten.
bm=mesh(st,"CloudBorder","FlyMask")
bands=[]
for i in range(65):
    x=-7.48+i*14.96/64
    z=7.49+.105*math.sin(x*2.92)+.067*math.sin(x*5.15+.9)
    y=48.98+.027*math.cos(x*2.2)
    bands.append([bm.verts.new(p) for p in ((x,y,z),(x,y+.061,z),(x,y+.061,9.08),(x,y,9.08))])
join_rings(bm,bands,True)
truss_depth=48.86
for z in (7.10,7.43):
    for y in (truss_depth,truss_depth+.24):
        tube(st,"StageTrussChords","ScenicIron",[(-7.44,y,z),(7.44,y,z)],.037,8)
for i in range(26):
    x=-7.41+i*.57
    low,high=(7.11,7.42) if i%2==0 else (7.42,7.11)
    tube(st,"StageTrussWeb","ScenicIron",[(x,truss_depth,low),(x+.57,truss_depth,high)],.023,7)
    if i%2==0:
        tube(st,"StageTrussSides","ScenicIron",
             [(x,truss_depth,7.12),(x,truss_depth+.24,7.42)],.023,7)
for x in (-7.26,-2.42,2.42,7.26):
    tube(st,"StageTrussHangers","Black",[(x,truss_depth+.10,7.43),
         (x,truss_depth+.10,11.53)],.024,8)
light("FlyBattenFill",(0,45.92,6.07),95,(.68,.76,.89),.72,8.0,
      target=(0,truss_depth,7.28),unity=1.81,angle=117)
for side in (-1,1):
    light("ValanceSideWash",(side*4.01,38.45,5.95),152,(1,.76,.58),.92,8.7,
          target=(side*4.5,42.64,7.38),unity=2.97,angle=83)
# A painted drop and a practical frame share the original scenery envelope.
scenic_width, scenic_y, scenic_top = 6.10,49.83,7.36
moon_scenery.canvas(lambda part,finish: mesh(st,part,finish),authored_uvs,material_slots,
                    scenic_width,scenic_y,scenic_top)
box(ph,"06_ScenicDrop","Black",(0,scenic_y+.11,4.14),(2*scenic_width,.19,6.62))
moon_scenery.frame(lambda *args,**kwargs: box(st,*args,**kwargs),
                   lambda *args,**kwargs: tube(st,*args,**kwargs),scenic_width,scenic_y,scenic_top)
front_rail=[(float(x),apron_depth(x)+.181,.85) for x in np.linspace(-8.23,8.23,29)]
for z,rad,mat in ((.692,.043,"VaultMoulding"),(.243,.024,"Black")):
    tube(st,"ApronGuard",mat,[(x,y,zz+z) for x,y,zz in front_rail],rad,8)
for x in np.linspace(-8.20,8.20,11):
    y=apron_depth(x)+.181
    box(st,"ApronGuardStanchions","Black",(x,y,1.194),(.069,.080,.69),bevel=.014)
    box(st,"ApronStanchionShoe","Brass",(x,y,.899),(.139,.175,.064),bevel=.012)
curved_band(ph,"06_ApronGuard","Black",front_rail,[(-.048,0),(.048,0),(.048,.735),(-.048,.735)])
for x in np.linspace(-7.7,7.7,13):
    x=float(x)
    y=apron_depth(x)+.017
    box(st,"ApronFootlights","Brass",(x,y,.680),(.34,.18,.156),bevel=.020)
    box(st,"ApronFootlightGlass","ChandelierFlame",(x,y-.081,.687),
        (.217,.033,.086),bevel=.009)
chapter_finish.stage_edges(st,box,tube,apron_depth)
# A framed green glass pane carries the light pattern observed in the static shot.
cx,cy=4.72,46.49
box(st,"StageCabinetPlinth","Wood",(cx,cy+.35,.943),(1.56,.93,.163),bevel=.028)
box(st,"StageCabinetCrown","Wood",(cx,cy+.35,2.442),(1.51,.88,.097),bevel=.023)
box(st,"StageCabinetBack","Wood",(cx,cy+.749,1.69),(1.43,.08,1.42),bevel=.025)
for sign in (-1,1):
    x=cx+sign*.684
    box(st,"StageCabinetSides","Plaster",(x,cy+.35,1.69),(.053,.69,1.38),bevel=.013)
    for y in (cy-.022,cy+.733):
        box(st,"StageCabinetFrame","CarvedOak",(x,y,1.684),(.081,.107,1.43),bevel=.016)
for z in (1.030,2.379):
    box(st,"StageCabinetFrame","CarvedOak",(cx,cy-.022,z),(1.42,.108,.084),bevel=.017)
decal_panel(st,"StageCabinetGlazing","ScenicGlass",
    [(cx-.653,cy,1.066),(cx+.653,cy,1.066),(cx+.653,cy,2.352),(cx-.653,cy,2.352)],
    (0,.036,0),(0,cx-.653,cx+.653,2,1.066,2.352))
lathe(st,"StageCabinetPull","Brass",cx+.596,1.506,[(cy-.086,.025),(cy-.043,.034),
      (cy+.029,.027)],12,"y")
box(ph,"06_StageCabinet","Black",(cx,cy+.34,1.667),(1.39,.77,1.63))
light("StageCabinetGlow",(cx+.11,cy+.34,1.37),25,(1,.79,.54),.17,1.19,unity=.42)
light("ApronRakingFill",(4.2,40.79,1.79),166,(1,.71,.44),.79,6.7,
      target=(3.98,42.49,.42),unity=3.05,angle=99)
light("MoonWash",(0,46.98,6.02),135,(.56,.69,1),1.18,6.6,
      target=(0,49.84,4.90),unity=1.55,angle=98)
for side in (-1,1):
    light("ScenicColumnRake",(side*5.82,46.35,4.94),101,(.97,.89,.78),.66,4.4,
          target=(side*4.38,48.35,2.54),unity=1.52,angle=63)
    light("ScenicEdgeRake",(side*6.88,48.97,3.85),68,(.91,.81,.67),.26,2.9,
          target=(side*6.18,49.80,2.61),unity=1.64,angle=75)
light("SceneryArea",(0,45.4,7.42),403,(.54,.66,1),3.8,10.9,target=(.1,49,3.15),
      unity=2.45,angle=99)
light("StageFront",(0,39.95,5.21),283,(1,.79,.59),3.3,11.5,target=(0,44.6,.9),
      unity=4.72,angle=91,shadows=True,bake="mixed")
light("StageWindowEdge",(5.88,43.81,5.43),156,(.63,.76,1),1.13,8.1,
      target=(6.17,45.53,3.54),unity=1.83,angle=74)
# These fixtures are a realtime stage lighting cue. The static house remains baked.
for key in stage_surfaces.REVEAL_KEYS:
    light(**key, reveal=True)
plate(st,"FlyTowerRoof","Black",-12.51,12.51,42.24,51.77,11.77,.29)

# The two-sided canvas exposes its linen face to the stage crew.
chapter_finish.scenery_reverse(st,box,tube,extrude,scenic_width,scenic_y,scenic_top)
for side in (-1,1):
    for x in (2.18,5.33):
        box(ph,"06_SceneryBraceChocks","Black",(side*x,51.110,1.047),(.389,.311,.395))
    rx=side*10.559
    for y in (44.62,45.89,47.16,48.43,49.70,50.91):
        tube(st,"FlyGalleryGuardPosts","ScenicIron",[(rx,y,7.827),(rx,y,8.918)],.037,7)
        tube(st,"FlyGalleryCantilevers","ScenicIron",[(side*12.156,y,6.79),
             (rx,y,7.753),(side*12.22,y,7.753)],.043,5,frame=(0,1,0))
    for z in (8.88,8.31):
        tube(st,"FlyGalleryHandrails","ScenicIron",[(rx,44.585,z),(rx,50.936,z)],.038,8)
    for y in (44.604,50.923):
        tube(st,"FlyGalleryEnds","ScenicIron",[(rx,y,8.89),(side*11.788,y,8.89)],.040,8)
    for y in (46.33,49.58):
        lamp(st,"FlyGalleryWorkLights",(side*11.70,y,8.43),91,
             "FlyGalleryWorkGlow",.14,4.7,.063)
    if side > 0:
        for y in (46.91,50.43):
            light("WingWorkingLight",(side*11.22,y,4.27),153,(.74,.81,.92),.73,7.07,
                  target=(side*10.19,y-.42,1.72),unity=2.39,angle=96)
backstage_finish.wing(st,box,tube,mesh,join_rings,light)
fly_rig.build(st,box,tube,extrude,mesh,join_rings,light)
fly_rig.build_right(st,box,tube,extrude,mesh,join_rings,light)
for x,y,h,w,finish in ((-5.85,50.58,2.83,1.06,"FlyMask"),(-6.93,50.81,3.03,.94,"CloakBlue"),
                       (6.47,50.58,2.77,1.01,"WorkOak"),(7.49,50.83,3.13,.91,"CloakBrown")):
    z0=.88
    zt=z0+h
    front=[(x-w/2,y,z0),(x+w/2,y,z0),(x+w/2,y+.39,zt),(x-w/2,y+.39,zt)]
    extrude(st,"WingSpareScenicPanels",finish,front,(0,.085,0))
    for i in (-1,1):
        xx=x+i*w*.43
        tube(st,"WingScenicPanelEdging","WorkOak",[(xx,y+.057,z0),(xx,y+.449,zt)],.032,5)
    for t in (.06,.51,.955):
        box(st,"WingSparePanelBattens","WorkOak",(x,y+.39*t+.113,z0+h*t),
            (w,.087,.091),bevel=.017)
    box(st,"WingScenicPanelChocks","CarvedOak",(x,y+.11,.962),(w+.15,.414,.184),bevel=.023)
    box(ph,"06_WingPanelStorage","Black",(x,y+.275,2.157),(w+.094,.53,2.61))
light("SceneryBackWorkFill",(4.91,51.339,4.61),181,(1,.76,.51),1.05,10.4,
      target=(.35,50.046,2.72),unity=3.35,angle=108)
light("SceneryReverseSideFill",(-4.24,51.49,3.89),144,(.77,.86,1),.85,8.1,
      target=(-.68,50.121,2.45),unity=2.15,angle=110)
for side in (-1,1):
    light("ChapterScenicRakerWorkLight",(side*6.91,51.19,3.86),58,(.84,.87,.92),.71,4.32,
          target=(side*5.45,50.61,1.62),unity=1.63,angle=92)
def staff_plaque(area, name, caption, x, y, z, width, outward=1, yaw=0,
                 font_size=.167, height=.28):
    finish="ScorePaper"
    center=Vector((x,y,z))
    across=Vector((math.cos(yaw),math.sin(yaw),0))*outward
    facing=Vector((across.y,-across.x,0))
    box(area,name+"Board","WorkOak",center,(width,.08,height),yaw,bevel=.022)
    for h in (-.4*height,.4*height):
        origin=center+facing*.041+Vector((0,0,h))
        tube(area,name+"Trim","VaultMoulding",
             [origin-across*(width*.462),origin+across*(width*.462)],.011,6)
    plaque_lettering(area,name+"Lettering",caption,center,across,facing,font_size,finish)


def plaque_lettering(area, name, caption, center, across, facing, font_size, finish):
    data=bpy.data.curves.new(name,"FONT")
    data.body=caption
    data.align_x="CENTER"
    data.align_y="CENTER"
    data.size=font_size
    data.fill_mode="FRONT"
    text=bpy.data.objects.new(name,data)
    look.objects.link(text)
    bpy.context.view_layer.update()
    shape=text.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh()
    bm=mesh(area,name,finish)
    plaque_normals[(area,name,finish)]=facing
    coords=[]
    for vert in shape.vertices:
        u,v,d=vert.co
        coords.append(bm.verts.new(center+across*u+facing*(.045+d)+Vector((0,0,v))))
    for polygon in shape.polygons:
        bm.faces.new([coords[i] for i in polygon.vertices])
    bmesh.ops.remove_doubles(bm,verts=coords,dist=.00001)
    bmesh.ops.dissolve_degenerate(bm,edges=list(bm.edges),dist=.00001)
    text.evaluated_get(bpy.context.evaluated_depsgraph_get()).to_mesh_clear()
    bpy.data.objects.remove(text,do_unlink=True)
    bpy.data.curves.remove(data)


def orchestra_chair(x,y,z,yaw):
    def at(u,v,h):
        return (x+u*math.cos(yaw)-v*math.sin(yaw),
                y+u*math.sin(yaw)+v*math.cos(yaw),z+h)

    box(hh,"OrchestraChairAprons","WorkOak",at(0,0,.437),(.492,.456,.079),yaw,.020)
    box(hh,"OrchestraChairSeats","Red",at(0,.013,.493),(.465,.425,.065),yaw,.026)
    for sign in (-1,1):
        tube(hh,"OrchestraChairLegs","WorkOak",
             [at(sign*.219,.199,.011),at(sign*.197,.174,.423)],.033,8)
        tube(hh,"OrchestraChairBackPosts","WorkOak",
             [at(sign*.218,-.224,.01),at(sign*.196,-.175,.447),
              at(sign*.199,-.220,.929)],.033,8)
        tube(hh,"OrchestraChairStretchers","WorkOak",
             [at(sign*.203,-.195,.237),at(sign*.208,.184,.237)],.017,8)
    tube(hh,"OrchestraChairCrests","CarvedOak",
         [at(-.218,-.218,.898),at(-.114,-.236,.949),at(0,-.245,.959),
          at(.114,-.236,.949),at(.218,-.218,.898)],.037,10)
    box(hh,"OrchestraChairBacks","Red",at(0,-.205,.786),(.343,.077,.187),yaw,.032)
    box(hh,"OrchestraChairBacks","WorkOak",at(0,-.238,.776),(.378,.070,.228),yaw,.026)


def instrument_case(x,y,z,yaw):
    outline = [(-.405,-.12),(-.377,-.201),(-.245,-.251),(-.122,-.207),
               (-.037,-.153),(.142,-.148),(.394,-.092),(.462,-.046),
               (.452,.065),(.275,.122),(.009,.151),(-.111,.229),
               (-.264,.251),(-.378,.199),(-.42,.10)]

    def point(u,v,h):
        return (x+u*math.cos(yaw)-v*math.sin(yaw),
                y+u*math.sin(yaw)+v*math.cos(yaw),z+h)

    extrude(hh,"InstrumentCaseBody","Black",[point(u,v,0) for u,v in outline],
            (0,0,.165),True)
    extrude(hh,"InstrumentCaseLids","CloakBrown",
            [point(u*.94,v*.92,.163) for u,v in outline],(0,0,.061),True)
    pipe = [point(u,v,.156) for u,v in outline]
    tube(hh,"InstrumentCasePiping","WorkOak",pipe+pipe[:1],.011,6)
    for u,v in ((-.282,-.227),(.247,-.129)):
        box(hh,"InstrumentCaseLatches","Brass",point(u,v,.163),(.049,.023,.075),yaw,.006)
    tube(hh,"InstrumentCaseHandles","WorkOak",
         [point(-.136,-.209,.108),point(-.110,-.278,.105),point(.038,-.266,.103),
          point(.061,-.153,.106)],.026,8)
    final_details.case_fittings(hh,box,tube,point,yaw)
    box(ph,"03_PitInstrumentCases","Black",point(.02,0,.098),(.783,.414,.196),yaw)


def pit_music_stand(x,y,height):
    if (round(x,3),round(y,3)) in close_pit.HERO_STANDS:
        close_pit.hero(hh,box,tube,extrude,lathe,mesh,authored_uvs,light,x,y,height)
        return
    chapter_finish.pit_stand(hh,box,tube,x,y,height)
    lathe(hh,"PitMusicStandPosts","ScenicIron",x,y,
          [(height+.03,.026),(height+.15,.021),(height+.97,.015)],8)
    for side in (-1,1):
        tube(hh,"PitStandFeet","ScenicIron",[(x,y,height+.04),
             (x+side*.19,y+.13,height+.02)],.014,6)
    tube(hh,"PitStandFeet","ScenicIron",[(x,y,height+.04),(x,y-.19,height+.02)],.014,6)
    box(hh,"PitMusicDesk","WorkOak",(x,y,height+.986),(.47,.042,.31),bevel=.014)
    box(hh,"PitDeskLightClips","Brass",(x+.087,y+.006,height+1.114),(.061,.076,.078),bevel=.012)
    tube(hh,"PitDeskLightArms","Brass",[(x+.088,y+.023,height+1.119),
         (x+.086,y+.041,height+1.233),(x+.056,y+.007,height+1.264),
         (x+.014,y-.078,height+1.259)],.012,8)
    box(hh,"PitDeskLightShades","ScenicIron",(x-.031,y-.078,height+1.248),
        (.223,.072,.061),bevel=.017)
    box(hh,"PitDeskLightGlass","ChandelierFlame",(x-.031,y-.084,height+1.22),
        (.189,.051,.015),bevel=.006)
    close_pit.pages(hh,mesh,authored_uvs,x,y,height)


# The orchestra has its own entry off the stalls aisle.
plate(hh,"PitFloor","WorkOak",-pit_half_width,pit_half_width,pit_front,pit_rear,pit_level)
plate(hh,"PitEntryLanding","Lime",pit_entry_left,-pit_half_width,
      pit_entry_foot,pit_entry_end,pit_level)
stair(hh,"OrchestraEntryStairs",lambda t:(pit_entry_x,pit_entry_head+(pit_entry_foot-pit_entry_head)*t),
      pit_entry_width,0,pit_level,14)
partition(hh,"PitEntryRetaining","Plaster","x",pit_entry_left-.036,
          pit_entry_head-.029,pit_entry_end,pit_level-.020,1.03,depth=.14)
partition(hh,"PitEntryRetaining","Plaster","x",pit_entry_right+.039,
          pit_entry_head-.023,pit_entry_foot,pit_level-.024,1.03,depth=.14)
partition(hh,"PitLandingBack","Plaster","y",pit_entry_end,
          pit_entry_left-.094,-pit_half_width+.14,pit_level,-.048,depth=.14)
partition(hh,"PitPassage","Plaster","y",pit_entry_foot+.016,
          pit_entry_right-.053,-pit_half_width+.165,pit_level-.052,-.063,depth=.105)
partition(hh,"PitRetainingWall","WorkOak","x",-pit_half_width-.031,pit_front+.013,pit_rear+.025,
          pit_level-.083,-.076,[(pit_door_start,pit_door_end,pit_level-.083,-.21)],depth=.12)
partition(hh,"PitRetainingWall","WorkOak","x",pit_half_width+.032,pit_front+.017,pit_rear+.022,
          pit_level,-.083,depth=.12)
partition(hh,"PitRetainingWall","WorkOak","y",pit_front-.073,-pit_half_width-.028,pit_half_width+.019,
          pit_level,.255,depth=.15)
partition(hh,"PitRetainingWall","WorkOak","y",pit_rear+.021,
          -pit_half_width-.147,pit_half_width+.146,pit_level,-.040,depth=.14)
arch_lines(hh,"MusiciansEntrance",(pit_entry_x,pit_entry_head+.082),(1,0),.86,.45,0,2.02,False)
staff_plaque(hh,"MusiciansEntrance","ORCHESTRA ACCESS",pit_entry_x,pit_entry_head-.235,
             2.69,1.85,font_size=.129)
staff_plaque(hh,"MusiciansOnly","MUSICIANS ONLY",pit_entry_left-.10,pit_entry_head-.19,
             1.72,.76,font_size=.070,height=.17,yaw=math.pi/2)
for edge in (pit_entry_left-.036,pit_entry_right+.039):
    tube(hh,"PitEntryWallCap","Brass",[(edge,pit_entry_head,1.035),
         (edge,pit_entry_end if edge<pit_entry_x else pit_entry_foot,1.035)],.042,8)
for y,z in ((37.52,-.125),(38.49,-.794),(39.55,-1.489),(40.95,-1.72)):
    lamp(hh,"OrchestraAisleLamp",(pit_entry_left+.218,y,z+.91),92,"PitEntryLight",.14,4.4,.057)
for sign in (-1,1):
    rail(hh,"PitSideRail",[(sign*(pit_half_width+.055),pit_front-.045,0),
         (sign*(pit_half_width+.055),42.63,0)],.18,1.01,True)
    for y in (40.54,41.93):
        light("PitWallWash",(sign*5.84,y,-.91),134,(1,.77,.48),.42,5.1,unity=2.12)
rail(hh,"PitFrontRail",[(-pit_half_width+.056,pit_front-.050,0),
         (pit_half_width-.055,pit_front-.050,0)],.17,1.05,True,"VaultMoulding")
for x in np.linspace(-6.63,6.63,13):
    x=float(x)
    box(hh,"PitRimPanels","CarvedOak",(x,pit_front-.157,.130),(.81,.036,.155),bevel=.015)
    tube(hh,"PitRimCartouches","ReliefLeaf",[(x+.228*math.cos(t*math.tau/20),
         pit_front-.178,.130+.043*math.sin(t*math.tau/20)) for t in range(21)],
         .012,6,frame=(0,1,0))
box(hh,"PitOrchestraCarpet","PitFelt",(0,41.70,pit_level+.011),(12.73,3.01,.028),bevel=.009)
for x in (-5.45,-4.27,-3.07,-1.85,.27,1.49,2.71,3.93,5.15,6.04):
    orchestra_chair(x,40.55,pit_level+.025,.045 if x>0 else -.045)
    pit_music_stand(x,40.867,pit_level+.026)
for x in (-5.73,-4.51,-3.28,-2.04,1.90,3.11,4.34,5.56):
    orchestra_chair(x,42.38,pit_level+.025,-.077 if x<0 else .077)
    pit_music_stand(x,42.68,pit_level+.027)
lathe(hh,"ConductorPodium","WorkOak",0,42.53,[(pit_level,.68),(pit_level+.045,.709),
      (pit_level+.178,.709),(pit_level+.211,.658)],32)
lathe(hh,"ConductorPodiumCarpet","PitFelt",0,42.53,[(pit_level+.207,.635),
      (pit_level+.229,.635)],32)
pit_music_stand(0,42.41,pit_level+.224)
for x,y,yaw in ((-6.08,43.18,.24),(2.91,43.17,-.12),(6.25,43.07,-.35)):
    instrument_case(x,y,pit_level+.024,yaw)
box(ph,"03_PitConductorPodium","Black",(0,42.53,pit_level+.101),(1.31,1.31,.210))
chapter_finish.pit_finish(hh,box,tube,pit_level,pit_front,pit_half_width,pit_entry_left)
close_pit.podium(hh,box,tube,lathe,pit_level,pit_front)
final_details.conductor(hh,box,tube,lathe,light,pit_level)
# Separate collision rows keep the transverse pit aisle clear.
for x,y,w,d in ((0,40.519,12.82,.69),(-3.86,42.34,4.46,.68),(3.69,42.34,4.49,.68)):
    box(ph,"03_PitSeating","Black",(x,y,pit_level+.43),(w,d,.86))
light("ConductorLight",(0,41.44,1.29),176,(1,.80,.58),.60,5.5,
      target=(0,42.52,pit_level+.49),unity=3.08,angle=86)
light("ChapterConductorStandWash",(-1.46,42.14,-.31),47,(.95,.88,.75),.66,3.1,
      target=(0,42.40,pit_level+.83),unity=1.34,angle=88)


# The dressing room and holding area open onto the existing backstage crossover.
plate(se,"ServiceFloor","Wood",-12.46,12.46,51.72,55.80,.85)
transport_half = backstage_finish.TRANSPORT_HALF_WIDTH
transport_head = backstage_finish.TRANSPORT_HEAD
wing_portal = backstage_finish.WING_PORTAL_X
store_portal = backstage_finish.STORE_PORTAL_X
partition(se,"StageRear","Black","y",51.72,-12.46,12.46,.85,11.5,
          [(wing_portal-transport_half,wing_portal+transport_half,.85,transport_head),
           (8.05,10.24,.85,3.37)])
partition(se,"BackHallEnd","Plaster","y",55.80,-12.46,12.46,.85,4.27,
          [(store_portal-transport_half,store_portal+transport_half,.85,transport_head),
           (4.54,6.04,.85,3.06),(8.46,9.88,.85,3.06)],depth=.20)
for s in (-1,1):
    partition(se,"BackHallSides","Wood","x",s*12.30,51.88,55.63,.85,4.23)
    if s<0:
        backstage_finish.crossover(se,box,tube,extrude,light)
        box(se,"BackstageSconcePlate","BackstageSteel",(-10.60,51.982,2.65),
            (.157,.073,.229),bevel=.020)
        tube(se,"BackstageSconceArm","PatinatedTrim",
             [(-10.60,52.015,2.617),(-10.60,52.059,2.603),
              (-10.60,52.103,2.613),(-10.60,52.116,2.630)],.025,10)
        lamp(se,"WingThresholdPractical",(-10.60,52.116,2.74),74,
             "WingPractical",.13,4.1,.060)
        continue
    chapter_finish.service_door(se,box,tube,extrude,mesh,join_rings,authored_uvs)
    light("ServicePractical",(s*8.34,53.55,3.43),180,(1,.69,.41),.45,7.5)
    ox=s*10.60
    lamp(se,"WingThresholdPractical",(ox,52.054,2.72),74,"WingPractical",.13,4.9,.060)
    light("WingJambFace",(s*8.82,52.70,3.39),86,(.89,.77,.58),.73,5.1,
          target=(s*9.35,51.846,1.70),unity=1.23,angle=105)
    light("WingCoolSpill",(s*9.42,50.54,3.48),82,(.65,.76,.94),.71,5.5,
          target=(s*9.44,51.83,1.17),unity=1.16,angle=101)
for x in (-5.71,-3.88,-2.02):
    solid(se,"ServiceCrates","Wood",(x,55.02,1.22),(1.33,.68,.74))
    for z in (.94,1.48):
        box(se,"ServiceCrateStraps","Brass",(x,54.67,z),(1.34,.07,.071),bevel=.012)
plate(se,"ServiceCeiling","Plaster",-12.439,12.439,51.88,55.80,4.425,.22)
plate(se,"BackstageRoomsFloor","Wood",2.58,12.42,55.80,61.01,.85)
plate(se,"BackstageRoomsCeiling","CapitalIvory",2.58,12.42,55.80,61.01,4.425,.22)
partition(se,"DressingWalls","Green","x",2.65,55.80,61.01,.85,4.302,depth=.18)
partition(se,"HoldingWalls","Plaster","x",12.30,55.80,61.01,.85,4.306,depth=.18)
partition(se,"DressingWalls","Green","y",60.91,2.65,7.48,.85,4.302,depth=.18)
material_slots[mesh(se,"DressingWalls","Green")] = ["DressingWallpaper"]
partition(se,"HoldingWalls","Damask","y",60.91,7.48,12.30,.85,4.306,depth=.18)
partition(se,"BackstageRoomDivider","WorkOak","x",7.48,55.775,60.985,.822,4.334,
          [(57.91,59.63,.822,3.19)],depth=.19)
for x,caption in ((5.29,"DRESSING ROOM"),(9.17,"STAGE CALL")):
    arch_lines(se,"BackstageDoorways",(x,55.686),(1,0),.683,.47,.85,2.565,False)
    staff_plaque(se,"BackstageDoorways"+str(round(x)),caption,x,55.45,3.24,1.54)
arch_lines(se,"BackstageThroughDoor",(7.355,58.77),(0,1),.762,.52,.85,2.66,False)
staff_plaque(se,"StageWingEntry","CAST TO STAGE",9.15,51.97,3.62,1.62,outward=-1,font_size=.139)
staff_plaque(se,"CastReturn","DRESSING / STAGE CALL",9.15,51.48,3.63,1.77,font_size=.118)
staff_plaque(st,"StageDoorStaff","STAGE DOOR",9.11,44.99,2.88,1.38,font_size=.139)
staff_plaque(st,"StageDoorAccess","CAST & CREW",9.11,44.99,2.62,1.17,font_size=.102,height=.19)
transition_finish.service(se,box,tube,mesh,join_rings,authored_uvs,light)

for y in (56.41,59.81):
    lamp(se,"DressingWallLamps",(2.92,y,3.38),79,"DressingWallLight",.14,5.8,.075)
for y in (56.41,59.84):
    lamp(se,"HoldingWallLamps",(12.03,y,3.38),83,"HoldingWallLight",.14,5.2,.067)
for yy in (56.32,58.65):
    light("BackstageRoomFill",(9.67,yy,3.97),102,(1,.91,.78),1.37,5.9,
          target=(9.4,yy,1.89),unity=2.54,angle=107)
light("DressingVanityBounce",(4.95,58.46,3.75),121,(1,.955,.87),.92,5.4,
      target=(4.98,60.30,2.37),unity=2.15,angle=102)
light("BackstageCrossoverLamp",(3.33,53.64,3.89),164,(1,.78,.52),.84,7.8,
      target=(4.16,54.40,1.24),unity=3.08,angle=108)
light("ChapterCrossoverSillWash",(7.13,54.63,3.45),44,(.97,.90,.79),.65,4.01,
      target=(8.81,53.16,1.11),unity=1.32,angle=88)
# Walnut cases with separate fronts and a stone top at the original positions.
for x in (3.70,5.02,6.34):
    box(ph,"07_MakeupVanity","Black",(x,60.41,1.238),(1.24,.72,.758))
    box(se,"MakeupVanity","GalleryWalnut",(x,60.423,1.292),(1.219,.690,.632),bevel=.023)
    box(se,"VanityKick","WorkOak",(x,60.409,.909),(1.144,.635,.118),bevel=.012)
    box(se,"VanityBaseBead","GalleryWalnut",(x,60.412,.983),(1.233,.710,.037),bevel=.009)
    box(se,"StudioRoomVanityStone","RoomStone",(x,60.37,1.654),(1.27,.787,.106),bevel=.026)
    for z in (1.113,1.416):
        for dx in (-.302,.302):
            xx=x+dx
            box(se,"VanityDrawers","GalleryWalnut",(xx,60.057,z),(.572,.112,.264),bevel=.014)
            box(se,"VanityDrawerInserts","GalleryWalnut",(xx,59.995,z),(.470,.030,.175),bevel=.010)
            for tx in (-.091,.091):
                lathe(se,"VanityPullRosettes","PatinatedTrim",xx+tx,z,
                      [(59.962,.018),(59.973,.025),(59.987,.027)],14,"y",smooth=True)
            tube(se,"VanityDrawerPulls","PatinatedTrim",
                 [(xx-.090,59.965,z),(xx-.071,59.945,z-.025),(xx-.036,59.933,z-.048),
                  (xx+.036,59.933,z-.048),(xx+.071,59.945,z-.025),(xx+.090,59.965,z)],
                 .009,10)
    box(se,"VanityMirrorBack","GalleryWalnut",(x,60.685,2.301),(1.133,.064,1.185),bevel=.013)
    for side in (-1,1):
        box(se,"VanityMirrorFrame","GalleryWalnut",(x+side*.491,60.603,2.324),
            (.127,.132,1.146),bevel=.014)
        box(se,"VanityFrameInlay","PatinatedTrim",(x+side*.436,60.540,2.317),
            (.022,.045,1.024),bevel=.006)
    for z in (1.754,2.886):
        box(se,"VanityMirrorFrame","GalleryWalnut",(x,60.599,z),(1.113,.137,.108),bevel=.015)
        box(se,"VanityFrameInlay","PatinatedTrim",(x,60.540,z+(.049 if z<2 else -.051)),
            (.847,.045,.022),bevel=.005)
    box(se,"VanityCrown","GalleryWalnut",(x,60.601,2.963),(1.172,.155,.084),bevel=.020)
    box(se,"VanityCrownFillet","PatinatedTrim",(x,60.518,2.942),(1.070,.029,.018),bevel=.005)
    # The three pane fronts are coplanar so the engine can share one planar reflection.
    decal_panel(se,"VanityMirrors","VanityMirrorPane",
                [(x-.425,60.569,1.800),(x+.425,60.569,1.800),
                 (x+.425,60.569,2.834),(x-.425,60.569,2.834)],
                (0,.095,0),(0,x-.425,x+.425,2,1.80,2.834))
    for side in (-1,1):
        xx=x+side*.499
        for i in range(4):
            z=1.890+i*.270
            lathe(se,"VanityBulbHolders","PatinatedTrim",xx,z,
                  [(60.471,.034),(60.490,.036),(60.500,.046),(60.526,.047),(60.547,.040)],
                  14,"y",smooth=True)
            lathe(se,"VanityBulbs","VanityOpal",xx,z,
                  [(60.414,.014),(60.424,.033),(60.446,.044),(60.467,.044),
                   (60.483,.035),(60.491,.022)],20,"y",smooth=True)
    light("VanityFaceLight",(x,60.161,2.775),127,(1,.925,.83),.43,3.44,
          target=(x,59.327,2.13),unity=2.07,angle=98)
    light("VanityCounterLight",(x,59.762,2.829),80,(1,.94,.85),.46,2.82,
          target=(x,60.347,1.647),unity=1.29,angle=92)
    x_stool=x-.049
    lathe(se,"MakeupStoolBases","GalleryWalnut",x_stool,59.52,
          [(.851,.184),(.867,.193),(.896,.202),(.947,.164),(1.074,.100),
           (1.152,.094),(1.208,.123),(1.269,.159),(1.311,.197)],22,smooth=True)
    lathe(se,"MakeupStoolCushions","Crimson",x_stool,59.52,
          [(1.292,.194),(1.307,.216),(1.338,.228),(1.397,.224),(1.435,.214),
           (1.455,.186),(1.464,.141)],28,smooth=True)
    lathe(se,"MakeupStoolWelts","Red",x_stool,59.52,
          [(1.335,.226),(1.342,.232),(1.350,.230)],28,smooth=True)
    box(ph,"07_MakeupStools","Black",(x_stool,59.52,1.155),(.41,.41,.625))

# Wardrobe station, powder station and hair station have distinct working surfaces.
for i in range(3):
    box(se,"VanityFoldedLinen","ScorePaper",(3.463,60.178+.008*i,1.727+.041*i),
        (.333-.014*i,.245-.012*i,.042),(-.10+.035*i),.015)
for j in range(2):
    tube(se,"VanityLinenStitches","CloakBlue",
         [(3.329,60.064+j*.010,1.828),(3.445,60.060+j*.010,1.828),
          (3.584,60.056+j*.010,1.828)],.0034,6)

def vanity_bottle(x, y, size, finish):
    top=1.706+size
    lathe(se,"VanityFlacons",finish,x,y,
          [(1.704,.041),(1.715,.052),(1.746,.057),(top-.058,.053),
           (top-.026,.026),(top,.023)],18,smooth=True)
    lathe(se,"VanityStopperRings","PatinatedTrim",x,y,
          [(top-.010,.026),(top+.007,.030),(top+.021,.027),(top+.028,.019)],14,smooth=True)

vanity_bottle(3.885,60.249,.210,"Enamel")
vanity_bottle(4.033,60.454,.165,"CloakBrown")
vanity_bottle(5.443,60.405,.183,"Enamel")
vanity_bottle(6.659,60.398,.186,"ScenicIron")
vanity_bottle(6.812,60.399,.226,"CloakBrown")

lathe(se,"VanityCompactCase","PatinatedTrim",4.777,60.204,
      [(1.706,.095),(1.716,.112),(1.738,.112),(1.753,.104)],24,smooth=True)
lathe(se,"VanityCompactPowder","ScorePaper",4.777,60.204,
      [(1.749,.092),(1.755,.092),(1.758,.085)],22,smooth=True)
tube(se,"VanityCompactHinge","PatinatedTrim",[(4.732,60.294,1.756),(4.822,60.294,1.756)],.020,10)
lathe(se,"VanityCompactLid","PatinatedTrim",4.777,1.861,
      [(60.301,.105),(60.319,.109),(60.330,.102)],22,"y",smooth=True)
lathe(se,"VanityCompactInset","GalleryMirror",4.777,1.861,
      [(60.296,.088),(60.303,.088)],22,"y",smooth=True)

for x,y,turn in ((4.988,60.152,-.16),(5.122,60.235,.19)):
    tube(se,"VanityBrushHandles","GalleryWalnut",[(x-.120,y,1.719),(x-.047,y,1.720),
          (x+.035,y+turn*.22,1.727)],.010,10)
    tube(se,"VanityBrushFerrules","PatinatedTrim",[(x+.024,y+turn*.22,1.727),
          (x+.091,y+turn*.32,1.731)],.015,10)
    padded(se,"VanityBrushHeads","CloakBrown",(x+.107,y+turn*.36,1.735),(.065,.041,.052))

box(se,"VanityAccessoryTray","GalleryWalnut",(6.239,60.192,1.719),(.546,.262,.028),bevel=.012)
box(se,"VanityTrayFelt","ScenicLinen",(6.239,60.192,1.735),(.496,.213,.012),bevel=.007)
for sign in (-1,1):
    box(se,"VanityTrayRims","PatinatedTrim",(6.239,60.192+sign*.119,1.742),(.532,.021,.031),bevel=.006)
    box(se,"VanityTrayRims","PatinatedTrim",(6.239+sign*.257,60.192,1.742),(.024,.225,.031),bevel=.006)
box(se,"VanityCombSpine","CloakBrown",(6.179,60.160,1.751),(.276,.033,.019),bevel=.005)
for i in range(17):
    box(se,"VanityCombTeeth","CloakBrown",(6.057+i*.015,60.189,1.746),(.008,.048,.011),bevel=.002)
lathe(se,"VanityPinTin","PatinatedTrim",6.402,60.236,
      [(1.740,.047),(1.745,.054),(1.773,.054),(1.782,.049)],18,smooth=True)

for y in (58.82,59.85):
    solid(se,"CostumeCabinet","WorkOak",(3.05,y,1.911),(.64,.92,2.12))
    box(se,"CostumeCabinetPanels","CarvedOak",(3.386,y,1.913),(.061,.79,1.87),bevel=.020)
    tube(se,"CostumeCabinetPull","Brass",[(3.427,y-.239,1.647),(3.464,y-.239,1.78),
         (3.425,y-.239,1.902)],.017,7)
for i in range(3):
    y=56.65+i*.97
    solid(se,"WaitingBenchFrame","WorkOak",(11.83,y,1.112),(.70,.89,.495))
    box(se,"WaitingBenchUpholstery","Crimson",(11.83,y,1.417),(.76,.91,.183),bevel=.074)
    box(se,"WaitingBenchBack","Crimson",(12.073,y,1.733),(.204,.91,.605),bevel=.069)
# The display uses real paper edges, rail, brass pins and readable cue headings.
box(se,"CallBoard","GalleryWalnut",(9.46,60.768,2.363),(1.72,.151,1.13),bevel=.021)
box(se,"CallBoardBaize","CallBaize",(9.46,60.686,2.369),(1.541,.030,.940),bevel=.013)
for sign in (-1,1):
    box(se,"CallBoardStiles","GalleryWalnut",(9.46+sign*.808,60.658,2.365),
        (.079,.076,1.114),bevel=.012)
    box(se,"CallBoardInlay","PatinatedTrim",(9.46+sign*.774,60.617,2.367),
        (.016,.022,.978),bevel=.003)
for z in (1.848,2.880):
    box(se,"CallBoardRails","GalleryWalnut",(9.46,60.653,z),(1.558,.082,.063),bevel=.011)
box(se,"CallBoardShelf","GalleryWalnut",(9.46,60.606,1.826),(1.645,.171,.046),bevel=.010)
staff_plaque(se,"HoldingCallBoard","CALL BOARD",9.46,60.686,2.953,1.32,font_size=.137,height=.181)

for x,z,width,h,accent in (
    (9.065,2.590,.550,.306,"PatinatedTrim"),
    (9.805,2.590,.565,.305,"PatinatedTrim"),
    (9.058,2.147,.514,.327,"ScenicIron"),
    (9.806,2.140,.565,.338,"PatinatedTrim"),
):
    for sign in (-1,1):
        lathe(se,"CallBoardPins",accent,x+sign*(width*.36),z+h*.387,
              [(60.654,.007),(60.656,.012),(60.660,.013),(60.673,.006)],12,"y",smooth=True)
tube(se,"CallBoardGreasePencil","CloakBrown",[(9.938,60.555,1.856),(10.148,60.571,1.857)],.010,8)
light("CallBoardWash",(9.31,59.08,3.31),103,(1,.90,.73),.43,3.62,
      target=(9.47,60.64,2.33),unity=1.91,angle=76)
light("StageCallDoorWash",(9.17,56.56,3.32),74,(1,.92,.81),.49,4.02,
      target=(9.18,55.51,1.29),unity=1.68,angle=94)
light("RightCrossoverGuide",(9.19,54.11,3.56),67,(.95,.89,.81),.71,4.96,
      target=(9.11,52.62,1.30),unity=1.08,angle=101)
right_wing_work.lights(light)


room_finish.backstage(se,mesh,authored_uvs)

# Green salon and the ticket niches are visible in the video; its opposite wall is inferred.
plate(se,"GreenSalonFloor","Parquet",10.60,15.32,7.03,11.89,0)
partition(se,"SalonEnd","SalonWallpaper","x",15.22,7.05,11.87,0,3.36,depth=.22)
for y in (7.18,11.77):
    partition(se,"SalonSides","SalonWallpaper","y",y,10.57,15.10,0,3.37,depth=.24)
box(ph,"07_GreenSalonCeiling","Black",
    ((10.59+15.341)/2,(7.077+11.887)/2,3.480-.20/2),
    (15.341-10.59,11.887-7.077,.20))
box(se,"StudioTransitionSalonCeiling","SalonCeilingPlaster",
    ((10.59+15.341)/2,(7.077+11.887)/2,3.480-.20/2),
    (15.341-10.59,11.887-7.077,.20))
transition_finish.salon(se,box,tube,extrude,mesh,join_rings,authored_uvs,light)
def settee_part(part, finish, vertices, faces, smooth):
    source_names = {"BackWelt":"Back", "SeatLowerWelt":"Cushion", "SeatUpperWelt":"Cushion",
                    "ArmWelt":"Arms", "ArmShoes":"Feet"}
    bm = mesh(se, "Settee"+source_names.get(part,part), finish)
    verts = [bm.verts.new((14.33+y,9.42-x,z)) for x,y,z in vertices]
    for indices in faces:
        face = bm.faces.new([verts[i] for i in indices])
        face.smooth = smooth and len(indices) < 5

green_salon.settee(settee_part)
rug=[(11.15,8.16,-.006),(13.49,8.16,-.006),(13.49,10.69,-.006),(11.15,10.69,-.006)]
decal_panel(se,"SalonRunner","RunnerVelvet",rug,(0,0,.037),(0,11.15,13.49,1,8.16,10.69))
for z,finish,r in ((.17,"WorkOak",.045),(.87,"VaultMoulding",.034),(3.267,"CarvedOak",.054)):
    tube(se,"SalonPerimeterMoulding",finish,[(10.77,7.347,z),(15.051,7.347,z),
         (15.051,11.602,z),(10.77,11.602,z)],r,9)
box(ph,"07_Settee","Black",(14.29,9.42,.62),(1.21,2.32,1.25))
decal_panel(se,"SquirrelPortrait","Painting",[(15.036,8.95,1.72),(15.036,9.95,1.72),
            (15.036,9.95,2.76),(15.036,8.95,2.76)],(.039,0,0),(1,9.95,8.95,2,1.72,2.76))
for y in (8.91,9.994):
    box(se,"PortraitFrame","Gold",(15.003,y,2.236),(.18,.082,1.171),bevel=.015)
for z in (1.673,2.816):
    box(se,"PortraitFrame","Brass",(15.002,9.455,z),(.18,1.167,.079),bevel=.016)
for y in (8.33,10.58):
    box(se,"PortraitSides","SalonSide",(15.038,y,2.19),(.164,.68,1.14),bevel=.038)
    for zz in (1.598,2.801):
        box(se,"PortraitHorizontalFrames","Ivory",(14.953,y,zz),(.167,.653,.070),bevel=.016)
    for off in (-.371,.371):
        box(se,"PortraitSideFrames","Ivory",(14.951,y+off,2.19),(.176,.072,1.25),bevel=.016)
# A shielded horizontal picture light washes the canvas and both adjacent panels.
box(se,"PortraitLightMount","PatinatedTrim",(15.070,9.438,2.942),(.110,.390,.065),bevel=.009)
for y in (9.286,9.590):
    tube(se,"PortraitLightArms","PatinatedTrim",
         [(15.022,y,2.944),(14.926,y,2.947),(14.815,y,2.935)],.012,8)
box(se,"PortraitLightHood","PatinatedTrim",(14.807,9.438,2.947),(.103,.615,.041),bevel=.010)
box(se,"PortraitLightDiffuser","SalonPictureDiffuser",(14.815,9.438,2.917),
    (.059,.559,.020),bevel=.006)
for y in (9.288,9.588):
    light("PortraitWash",(14.651,y,2.876),32,(1,.90,.75),.20,2.24,
          target=(15.02,y+(y-9.438)*.73,2.232),unity=.48,angle=86)
light("SalonWallBounce",(12.35,9.48,2.67),216,(1,.953,.835),1.22,5.32,
      target=(14.65,9.66,2.11),unity=2.53,angle=110)
light("SalonCeilingBounce",(12.47,9.42,2.04),74,(1,.935,.786),1.38,3.22,
      target=(13.00,9.43,3.38),unity=.94,angle=114)
x,y=13.94,11.24
box(ph,"07_SalonTable","Black",(x,y,.32),(.61,.63,.64))
box(se,"StudioRoomSalonTableTop","GalleryWalnut",(x,y,.613),(.610,.630,.054),bevel=.024)
for dx in (-.231,.231):
    for dy in (-.241,.241):
        lathe(se,"StudioRoomSalonTableLeg","GalleryWalnut",x+dx,y+dy,
              [(.008,.028),(.063,.033),(.245,.027),(.404,.035),(.529,.047),(.593,.044)],
              16,smooth=True)
for dy in (-.251,.251):
    box(se,"StudioRoomSalonTableApron","GalleryWalnut",(x,y+dy,.550),(.503,.054,.094),bevel=.013)
lathe(se,"StudioRoomSalonLampShade","RoomShade",x,y,
      [(.86,.190),(.885,.187),(1.105,.105),(1.12,.101),(1.122,.092),
       (1.103,.095),(.878,.177),(.859,.179)],30,smooth=True)
for profile in (
    ((.853,.185),(.858,.193),(.871,.193),(.875,.184),(.870,.183),(.856,.182)),
    ((1.113,.095),(1.116,.105),(1.124,.105),(1.127,.097),(1.122,.094),(1.115,.093)),
):
    lathe(se,"StudioRoomSalonLampBinding","PatinatedTrim",x,y,profile,30,smooth=True)
lathe(se,"StudioRoomSalonLampFoot","PatinatedTrim",x,y,
      [(.637,.103),(.647,.121),(.663,.121),(.685,.091),(.721,.058),(.890,.051)],24,smooth=True)
light("TableLamp",(x,y,1.062),83,(1,.86,.69),.29,3.1,unity=.76)
for s in (-1,1):
    x=s*8.03
    solid(fo,"TicketCounter","Wood",(x,1.98,.482),(3.38,.87,.966))
    box(fo,"TicketCounterTop","Lime",(x,1.98,1.031),(3.61,1.031,.14),bevel=.043)
    box(fo,"TicketShelves","Wood",(x,1.23,1.98),(3.31,.38,2.11),bevel=.038)
    for z in (1.33,1.72,2.11,2.50):
        box(fo,"TicketBookshelves","Brass",(x,1.45,z),(3.33,.22,.067),bevel=.014)
        for j in range(8):
            box(fo,"TicketLedger","Ivory" if j%3 else "Red",
                (x+(j-3.5)*.354,1.51,z+.139),(.24,.088,.24),bevel=.014)
    candelabra(fo,"CounterLamps",x-s*1.29,2.08,1.56,False)



# The west lobby is an audience branch. Its far door opens to a small exterior landing.
plate(pu,"WestLobbyFloor","Floor",-20.735,-10.6,1.10,10.74,0,.24)
plate(pu,"WestLobbyCeiling","CapitalIvory",-20.735,-10.6,1.10,10.74,4.08,.22)
partition(pu,"WestLobbySouth","Plaster","y",1.18,-20.67,-10.56,-.027,3.95,depth=.22)
partition(pu,"WestLobbyNorth","Plaster","y",10.613,-20.66,-10.56,-.035,3.97,depth=.22)
partition(pu,"WestLobbyEnd","Lime","x",-20.62,1.10,10.72,-.023,3.98,
          [(2.55,4.51,-.023,2.95)],depth=.24)
partition(pu,"WestLobbyRoomFronts","Plaster","y",4.96,-20.692,-10.569,-.024,3.94,
          [(-19.42,-17.58,-.024,2.88),(-14.43,-11.93,-.024,3.05)],depth=.22)
partition(pu,"ServicesDivider","Plaster","x",-16.23,4.987,10.625,-.051,3.97,depth=.19)
arch_lines(pu,"CloakroomDoor",(-13.18,4.815),(1,0),1.19,.57,0,2.43,False)
arch_lines(pu,"WashroomDoor",(-18.50,4.814),(1,0),.863,.54,0,2.32,False)
arch_lines(pu,"WestExitDoor",(-20.462,3.53),(0,1),.917,.62,0,2.25,False)
staff_plaque(fo,"WestLobbyDirection","CLOAKROOM  /  WASHROOM",-10.108,3.46,3.18,3.25,yaw=math.pi/2)
staff_plaque(pu,"CloakroomDirection","CLOAKROOM",-13.18,4.65,3.27,1.45)
staff_plaque(pu,"WashroomDirection","WASHROOM",-18.50,4.65,3.13,1.43)
staff_plaque(pu,"SideExitDirection","SIDE COURTYARD",-20.343,3.53,3.15,1.63,
             yaw=math.pi/2,font_size=.139)
staff_plaque(pu,"CourtyardReturnSign","TO FOYER",-21.11,3.53,3.28,1.22,
             yaw=math.pi/2,outward=-1,font_size=.135)
staff_plaque(fo,"HallStallsDirection","STALLS",0,13.22,3.31,1.18)
staff_plaque(ga,"DressCircleDirection","DRESS CIRCLE",-7.25,13.18,6.04,1.55)
staff_plaque(bo,"UpperCircleDirection","UPPER CIRCLE",11.75,41.96,8.29,1.58)

for z,r,finish in ((.15,.046,"Marble"),(.95,.047,"Brass"),(3.66,.046,"VaultMoulding"),(3.81,.035,"Lime")):
    tube(pu,"WestLobbyChairsRails",finish,[(-20.38,1.335,z),(-10.52,1.335,z)],r,8)
    for a,b in ((-20.39,-19.55),(-17.44,-14.56),(-11.80,-10.55)):
        tube(pu,"WestLobbyChairsRails",finish,[(a,4.801,z),(b,4.801,z)],r,8)
for x in (-19.64,-16.34,-11.80):
    box(pu,"WestLobbyDado","WorkOak",(x,1.317,.492),(1.92,.099,.69),bevel=.035)
    box(pu,"WestLobbyDadoTrim","VaultMoulding",(x,1.249,.491),(1.67,.036,.472),bevel=.014)
    lamp(pu,"WestLobbySconces",(x,1.52,2.51),127,"WestLobbySconce",.18,5.6,.077)
    for dz in (1.18,2.395):
        box(pu,"WestLobbyFramedPanels","VaultMoulding",(x,1.286,dz),(1.51,.063,.052),bevel=.014)
    box(pu,"WestLobbyFramedPanels","Damask",(x,1.319,1.76),(1.48,.072,1.185),bevel=.025)
for x in (-19.67,-17.61,-15.55,-13.49,-11.43):
    box(pu,"WestLobbyCeilingCrossRail","StairStone",(x,3.133,3.831),
        (.153,3.670,.127),bevel=.024)
    for y in (1.405,4.756):
        box(pu,"WestLobbyCeilingBracket","VaultMoulding",(x,y,3.663),
            (.258,.221,.239),bevel=.045)
for y in (1.659,4.677):
    box(pu,"WestLobbyCeilingStringer","StairStone",(-15.704,y,3.841),
        (9.88,.102,.092),bevel=.022)
for x in (-19.64,-16.34,-11.80):
    for dx in (-.749,.749):
        box(pu,"WestLobbyFrameStiles","VaultMoulding",(x+dx,1.269,1.784),
            (.072,.065,1.171),bevel=.016)
    for dx in (-.663,.662):
        for z in (1.269,2.300):
            lathe(pu,"WestLobbyFramePins","ReliefLeaf",x+dx,z,
                  [(1.212,.027),(1.242,.038),(1.264,.033)],10,"y")
for y in (2.404,4.230):
    for offset,finish in ((0,"PatinatedTrim"),(.071,"Marble")):
        box(pu,"WestLobbyFloorInlay",finish,(-15.676,y+offset,.006),
            (9.42,.030,.018),bevel=.005)
transition_finish.west(pu,box,tube,mesh,join_rings,authored_uvs,light)
light("CloakroomDoorSpill",(-13.01,5.61,2.98),88,(1,.87,.72),.92,5.37,
      target=(-12.92,4.1,.31),unity=2.04,angle=108)
for x in (-18.93,-15.55,-12.52):
    lathe(pu,"WestLobbyCeilingPendants","Brass",x,3.20,
          [(3.57,.087),(3.65,.142),(3.73,.099),(3.81,.039),(3.923,.073)],16)
    lamp(pu,"WestLobbyCeilingPendants",(x,3.20,3.46),122,"WestLobbyPendant",.22,5.8,.102)

# The coat check is an open counter facing the audience, with numbered rack bays beyond it.
solid(pu,"CloakroomCounter","CarvedOak",(-13.45,7.56,.507),(4.13,.86,1.014))
box(pu,"StudioRoomCoatStone","RoomStone",(-13.45,7.54,1.025),(4.24,.94,.106),bevel=.031)
for x in (-15.14,-14.29,-13.44,-12.59,-11.74):
    box(pu,"CloakroomCounterPanels","Wood",(x,7.091,.529),(.70,.08,.666),bevel=.025)
    box(pu,"CloakroomCounterPanelTrim","VaultMoulding",(x,7.041,.527),
        (.604,.035,.071),bevel=.012)
box(pu,"CloakroomBackdrop","Green",(-13.36,10.475,2.15),(4.69,.105,3.42),bevel=.039)
for x,tag in ((-15.20,"01"),(-14.29,"02"),(-13.38,"03"),(-12.47,"04"),(-11.56,"05")):
    solid(pu,"CloakroomRackDividers","WorkOak",(x-.45,10.087,1.21),(.071,.65,2.42))
    box(pu,"CloakroomShelf","CarvedOak",(x,10.094,2.21),(.86,.663,.075),bevel=.019)
    tube(pu,"CloakroomCoatRails","Brass",[(x-.434,9.974,1.971),(x+.434,9.974,1.971)],.021,8)
    for dx in (-.282,.282):
        tube(pu,"CloakroomCoatHooks","Brass",[(x+dx,10.369,1.83),
             (x+dx,10.257,1.819),(x+dx,10.205,1.851),(x+dx,10.202,1.906)],.015,8)
        lathe(pu,"CloakroomHookBases","Brass",x+dx,1.825,
              [(10.334,.035),(10.414,.040)],10,"y")
    for sign in (-1,1):
        xx=x+sign*.194
        tube(pu,"CoatHangers","Brass",[(xx-.13,9.96,1.804),(xx,9.974,1.91),
             (xx+.133,9.97,1.804)],.009,6)
        finish=("CloakBlue","CloakBrown","Damask")[(int(tag)+(sign>0))%3]
        points=[(xx-.13,9.894,1.817),(xx+.136,9.90,1.82),(xx+.219,9.913,1.698),
                (xx+.149,9.933,1.555),(xx+.138,9.939,.90),(xx-.111,9.939,.89),
                (xx-.127,9.931,1.53),(xx-.22,9.913,1.692)]
        extrude(pu,"CloakroomCoats",finish,points,(0,.104,0),True)
# A shallow tray holds the brass claim checks and the counter has its own ledger and bell.
box(pu,"CloakroomCheckTray","WorkOak",(-13.06,7.35,1.098),(.569,.326,.044),bevel=.013)
for dx in (-.269,.269):
    box(pu,"CloakroomCheckTrayRim","CarvedOak",(-13.06+dx,7.35,1.128),(.052,.324,.072),bevel=.014)
for dy in (-.144,.144):
    box(pu,"CloakroomCheckTrayRim","CarvedOak",(-13.06,7.35+dy,1.128),(.480,.045,.073),bevel=.014)
box(pu,"CloakroomLedgerCover","CloakBrown",(-13.77,7.44,1.1),(.435,.338,.044),.08,.013)
for side in (-1,1):
    box(pu,"CloakroomLedgerLeaves","ScorePaper",(-13.77+side*.108,7.44,1.126),
        (.202,.307,.033),.08,.011)
lathe(pu,"CloakroomServiceBell","Brass",-12.65,7.313,[(1.079,.082),(1.101,.083),
      (1.113,.074),(1.163,.069),(1.190,.035),(1.198,.024)],20)
lathe(pu,"CloakroomBellButton","WorkOak",-12.65,7.313,[(1.191,.018),(1.224,.020)],12)
lamp(pu,"CoatCheckCounterLamp",(-11.79,7.64,1.36),88,"CoatCheckCounter",.17,4.4,.086)
light("CoatCheckWarmWash",(-13.48,6.47,3.62),339,(1,.82,.58),1.37,7.25,
      target=(-13.43,8.38,1.61),unity=5.38,angle=94)

chapter_finish.cloakroom_finish(pu,box,tube)
room_finish.coat_counter(pu,mesh,authored_uvs,lathe,tube)
final_details.coat_check(pu,box,tube,lathe,staff_plaque,light)
# Ceramic fixtures and full-height privacy doors behind the entrance vestibule.
box(pu,"WashroomTileFloor","ServiceTiles",(-18.375,7.79,.005),(4.20,5.51,.018))
for y in (5.45,7.48,9.49):
    box(pu,"WashroomTileDado","Porcelain",(-20.475,y,.554),(.053,1.94,1.09),bevel=.015)
for x in (-19.61,-17.50):
    box(pu,"WashroomTileDado","Porcelain",(x,10.482,.555),(1.92,.067,1.09),bevel=.015)
for z in (.13,1.077):
    tube(pu,"WashroomTileTrim","Brass",[(-20.428,5.11,z),(-20.428,10.442,z),
          (-16.39,10.442,z)],.018,8)
solid(pu,"WashroomVanityBase","CarvedOak",(-20.107,6.55,.431),(.615,2.18,.862))
box(pu,"StudioRoomWashroomStone","RoomStone",(-20.043,6.55,.869),(.748,2.27,.107),bevel=.028)
for y in (5.99,7.14):
    x=-19.951
    room_finish.basin(pu,lathe,tube,x,y,.921,.245,-20.243)
    box(pu,"WashroomMirrorFrame","VaultMoulding",(-20.422,y,1.849),(.075,.864,1.07),bevel=.049)
    room_finish.mirror(pu,mesh,authored_uvs,tube,-20.363,y,1.849,.753,.943)
    for off in (-.474,.474):
        lamp(pu,"WashroomMirrorLight",(-20.32,y+off,2.141),71,"WashroomMirrorGlow",.12,3.9,.061)
partition(pu,"WashroomStallFronts","WorkOak","y",8.43,-20.481,-16.324,-.029,2.52,
          [(-19.804,-18.687,-.029,2.31),(-17.89,-16.78,-.029,2.31)],depth=.103)
partition(pu,"WashroomStallDivider","WorkOak","x",-18.293,8.451,10.565,-.041,2.47,depth=.102)
for x in (-19.782,-17.885):
    solid(pu,"WashroomOpenDoorLeaf","CarvedOak",(x,8.914,1.174),(.066,.941,2.248))
    for z in (.61,1.73):
        box(pu,"WashroomDoorPanels","Wood",(x+.049,8.914,z),(.037,.750,.623),bevel=.017)
    tube(pu,"WashroomDoorPulls","Brass",[(x+.064,9.207,1.00),(x+.111,9.207,1.061),
         (x+.066,9.207,1.133)],.017,8)
for x in (-19.63,-17.04):
    solid(pu,"WashroomCisterns","Porcelain",(x,10.345,1.037),(.55,.401,.387))
    box(pu,"WashroomCisternLids","Porcelain",(x,10.335,1.254),(.585,.424,.066),bevel=.024)
    lathe(pu,"WashroomToiletBowls","Porcelain",x,9.973,[(.001,.145),(.143,.139),(.279,.197),
          (.400,.239),(.449,.240),(.472,.223),(.458,.193),(.397,.164),(.305,.048)],26)
    tube(pu,"WashroomToiletSeats","WorkOak",[(x+.208*math.cos(i*math.tau/40),
          9.970+.236*math.sin(i*math.tau/40),.483) for i in range(41)],.020,8)
    box(ph,"08_WashroomToiletFootprint","Black",(x,9.987,.238),(.477,.543,.476))
    room_finish.cistern(pu,box,tube,lathe,(x,10.345,.850),(x+.163,10.143),(x,10.100,.383))
final_details.washroom(pu,box,tube,lathe,east=False)
lamp(pu,"WashroomCeilingGlobe",(-17.78,7.02,3.53),113,"WashroomCeilingGlow",.22,5.9,.108)
light("WashroomTileBounce",(-17.14,6.16,3.63),173,(1,.89,.73),1.52,5.9,
      target=(-19.21,7.36,1.69),unity=3.58,angle=101)
light("WestWashroomStallBounce",(-18.51,7.63,3.18),65,(1,.91,.79),.54,4.0,
      target=(-17.39,8.98,1.19),unity=1.18,angle=87)

# The side exit has a sheltered landing and the stonework of a service-side facade.
plate(pu,"StreetSideLanding","ExteriorStone",-24.06,-20.735,1.45,5.54,0,.27)
plate(pu,"SideDoorStoneCanopy","ExteriorStone",-22.18,-20.707,2.13,4.95,3.27,.21)
arch_lines(pu,"ExteriorWestArch",(-20.803,3.53),(0,1),.922,.60,0,2.25,False)
for y in (2.20,4.91):
    box(pu,"ExteriorDoorPilasters","ExteriorStone",(-20.845,y,1.72),(.38,.40,3.39),bevel=.037)
    box(pu,"ExteriorPilasterBases","ExteriorStone",(-20.889,y,.172),(.55,.56,.344),bevel=.041)
    box(pu,"ExteriorPilasterCaps","ExteriorStone",(-20.904,y,3.059),(.52,.57,.244),bevel=.033)
    tube(pu,"SideExitCanopyBrackets","ScenicIron",[(-20.903,y,2.385),(-21.228,y,2.474),
         (-21.668,y,2.763),(-21.962,y,3.105),(-22.096,y,3.143)],.046,9,frame=(0,1,0))
    lamp(pu,"SideExitWallLanterns",(-21.092,y,2.382),153,"SideExitLantern",.17,6.3,.096)
for a,b in (((-24.02,1.49,0),(-24.02,2.745,0)),
            ((-24.02,4.315,0),(-24.02,5.50,0)),
            ((-24.02,1.485,0),(-20.79,1.485,0)),
            ((-24.02,5.505,0),(-20.79,5.505,0))):
    rail(pu,"StreetSideBalustrade",[a,b],.21,1.00,True,"ScenicIron")
for x,y in ((-23.50,1.95),(-23.50,5.10)):
    lathe(pu,"SideLandingUrns","ExteriorStone",x,y,[(.018,.210),(.090,.229),(.197,.162),
          (.303,.147),(.421,.265),(.531,.289),(.612,.269),(.621,.234),(.572,.204)],24)
    box(ph,"08_SideLandingUrns","Black",(x,y,.295),(.41,.41,.592))
# Stone courses tie the vestibule and its upper bays into the main building.
for height,wide,thick in ((.294,.15,.16),(.677,.10,.099),(3.49,.16,.13),
                           (3.892,.233,.165),(4.19,.28,.19),(6.91,.21,.16),(7.18,.33,.246)):
    spans=((1.21,2.486),(4.574,10.69)) if height<1 else ((1.21,10.69),)
    for start,end in spans:
        box(pu,"WestFacadeBeltCourses","ExteriorStone",(-20.861,(start+end)/2,height),
            (wide,end-start,thick),bevel=.022)
for k in range(8):
    z=.87+k*.365
    for left,right in ((1.37,2.08),(4.99,10.535)):
        bounds=[left]+[i*.91+k%2*.454 for i in range(1,13)
                        if left+.16<i*.91+k%2*.454<right-.16]+[right]
        for a,b in zip(bounds,bounds[1:]):
            box(pu,"WestFacadeAshlar","ExteriorStone",(-20.787,(a+b)/2,z),
                (.175,b-a-.024,.337),bevel=.015)
for y in (1.32,10.60):
    for i in range(11):
        w=.704 if i%2 else .517
        box(pu,"WestFacadeQuoins","ExteriorStone",(-20.903,y,3.36+i*.321),
            (.258,w,.286),bevel=.025)
partition(pu,"WestUpperFacade","Lime","x",-20.630,1.26,10.646,3.977,7.21,
          [(2.874,4.182,4.55,6.54),(5.55,6.87,4.55,6.54),(8.31,9.63,4.55,6.54)],depth=.25)
for y in (3.528,6.21,8.97):
    box(pu,"UpperBayRecess","WorkOak",(-20.635,y,5.54),(.14,1.287,1.988),bevel=.031)
    box(pu,"UpperBayGlass","Clerestory",(-20.725,y,5.534),(.047,1.034,1.764),bevel=.016)
    arch_lines(pu,"UpperBayPediments",(-20.791,y),(0,1),.66,.46,4.542,6.087,False)
    for z in (4.584,5.452,6.182):
        box(pu,"UpperBayMullions","WorkOak",(-20.774,y,z),(.074,1.142,.054),bevel=.013)
    for q in (-.262,0,.263):
        box(pu,"UpperBayMullions","WorkOak",(-20.773,y+q,5.483),(.072,.053,1.846),bevel=.011)
    box(pu,"UpperBaySills","ExteriorStone",(-20.925,y,4.526),(.582,1.528,.116),bevel=.032)
for y in (1.24,10.657):
    box(pu,"WestFacadeReturns","Lime",(-15.65,y,5.574),(10.18,.191,3.217),bevel=.025)
    for z,depth,h in ((4.18,.286,.159),(6.91,.273,.122),(7.18,.31,.188)):
        box(pu,"WestFacadeReturnBands","ExteriorStone",(-15.829,y,z),(10.12,depth,h),bevel=.029)
plate(pu,"WestFacadeRoofCap","ExteriorStone",-20.766,-10.49,1.156,10.783,7.306,.186)

# The landing opens onto three stone treads and a compact gated courtyard.
court_near=-24.062
court_far=-28.51
court_level=-.48
plate(pu,"WestCourtPaving","StreetPaving",court_far,court_near,.46,8.04,court_level,.24)
for row in range(10):
    start_y=.47+row*.754
    shift=(row%2)*.35
    for segment in range(8):
        left=max(court_far+.012,court_far+segment*.70-shift)
        right=min(court_near-.018,court_far+(segment+1)*.70-shift-.019)
        if right-left<.035:
            continue
        x=(left+right)/2
        height=court_level+.014
        finish="StairStone" if (segment*5+row*7)%9==0 else "ExteriorStone"
        box(pu,"WestCourtPavingSetts",finish,(x,start_y+.368,height-.025),
            (right-left,.737,.05),bevel=.012)
# The raised landing sits on a stone base above the lowered paving.
box(pu,"WestLandingStoneBase","ExteriorStone",(-22.384,3.499,-.358),
    (3.313,4.08,.291),bevel=.016)
for near,far in ((.479,1.486),(5.500,8.006)):
    y=(near+far)/2
    solid(pu,"WestCourtLandingReturns","ExteriorStone",(-24.014,y,.021),
          (.277,far-near,1.026))
    box(pu,"WestCourtLandingCoping","Lime",(-24.022,y,.552),
        (.385,far-near-.017,.124),bevel=.025)
for step in range(3):
    x=court_near-(step+.5)*.405
    height=-.16*(step+1)
    box(pu,"WestCourtTreads","ExteriorStone",(x,3.527,(court_level-.09+height)/2),
        (.402,1.53,height-(court_level-.09)),bevel=.018)
    box(pu,"WestCourtTreadEdges","Lime",(x-.191,3.527,height-.014),
        (.032,1.526,.054),bevel=.012)
curved_band(ph,"08_WestCourtStair","Black",
    [(court_near,3.527,0),(court_near-1.215,3.527,court_level)],
    [(-.752,-.177),(.752,-.177),(.752,0),(-.752,0)])
for y in (2.73,4.324):
    tube(pu,"WestCourtStairHandrail","ScenicIron",[(court_near+.11,y,1.01),
         (court_near-1.223,y,.54),(court_near-1.44,y,.54)],.044,9)
    for x,z in ((court_near+.087,.0),(court_near-.616,-.247),(court_near-1.27,court_level)):
        lathe(pu,"WestCourtStairRailPosts","ScenicIron",x,y,[(z,.05),(z+.075,.05),(z+1.01,.031)],10)
chapter_finish.side_exit_finish(pu,box,tube,lathe,court_near,court_level)
# Low stone returns define the courtyard edge and give the facade a visible base.
for y in (.47,8.023):
    solid(pu,"CourtyardReturnWalls","ExteriorStone",(-26.251,y,.078),(4.48,.237,1.129))
    box(pu,"CourtyardReturnCoping","Lime",(-26.247,y,.663),(4.53,.344,.138),bevel=.026)
partition(pu,"CourtyardFarWall","ExteriorStone","x",-28.38,.375,8.093,-.501,1.69,
          [(2.823,4.343,-.501,1.69)],depth=.266)
for near,far in ((.354,2.803),(4.365,8.117)):
    box(pu,"CourtyardWallCap","Lime",(-28.38,(near+far)/2,1.74),
        (.358,far-near,.13),bevel=.029)
tube(pu,"CourtyardGateCrest","ScenicIron",
     [(-28.30,2.799+1.53*i/24,1.63+.207*math.sin(i*math.pi/24)) for i in range(25)],.032,8)
for y in (2.798,4.332):
    lathe(pu,"CourtyardGatePostFinials","PatinatedTrim",-28.30,y,
          [(1.590,.049),(1.647,.053),(1.704,.039),(1.753,.022)],12)
for y in (2.717,4.451):
    box(pu,"CourtyardGatePiers","Lime",(-28.333,y,.686),(.50,.373,2.413),bevel=.048)
    box(pu,"CourtyardGatePierCaps","ExteriorStone",(-28.335,y,1.946),(.583,.474,.172),bevel=.035)
for k in range(11):
    y=2.802+k*.153
    tube(pu,"CourtyardGateBars","ScenicIron",[(-28.30,y,-.466),
         (-28.30,y,1.632+.207*math.sin(k*math.pi/10))],.019,7)
for z in (-.249,.694,1.38):
    tube(pu,"CourtyardGateRails","ScenicIron",[(-28.30,2.788,z),(-28.30,4.359,z)],.027,8)
box(ph,"08_CourtyardGate","Black",(-28.314,3.582,.630),(.138,1.64,2.241))
for y in (1.464,6.804):
    x=-26.97
    lathe(pu,"CourtyardStoneUrns","ExteriorStone",x,y,[(court_level,.303),(-.401,.319),
          (-.235,.218),(.033,.361),(.194,.397),(.278,.371),(.283,.326),(.194,.290)],24)
    box(ph,"08_CourtyardStoneUrns","Black",(x,y,-.108),(.64,.65,.742))
    for dx,dy,dz in ((-.09,.02,.52),(.105,-.107,.49),(.021,.106,.62)):
        padded(pu,"CourtyardEvergreen","CloakBlue",(x+dx,y+dy,dz),(.437,.418,.596))
final_details.courtyard(pu,box,tube,lathe)
light("WestExteriorNightFill",(-24.50,5.48,5.08),261,(.56,.70,1),1.0,10.0,
      target=(-25.68,3.63,-.10),unity=4.28,angle=106)
light("CourtyardMasonryFill",(-27.53,3.31,3.81),174,(.55,.67,.91),1.10,10.4,
      target=(-20.82,6.50,4.23),unity=3.27,angle=94)
light("CourtyardGateWash",(-23.64,4.75,3.00),185,(.75,.78,.90),.82,8.4,
      target=(-27.23,3.89,.46),unity=3.16,angle=99)



# The closed garden gate looks across a cobbled service lane to occupied buildings.
def street_house(label, facade, y0, y1, height, bays, lit):
    depth = 2.28
    span = y1-y0
    center = (y0+y1)/2
    box(street,label+"Walls","StreetBrick",(facade-depth/2,center,(height-.53)/2),
        (depth,span,height+.53),bevel=.057)
    box(street,label+"RusticatedBase","StreetPaving",(facade+.035,center,.32),
        (.148,span+.061,1.66),bevel=.031)
    for y in (y0+.139,y1-.139):
        for j in range(int(height/.44)):
            length = .292 if j%2 else .379
            box(street,label+"Quoins","StreetPaving",(facade+.075,y,-.34+.44*j),
                (.107,length,.417),bevel=.012)
    for z,length,thick in ((.47,.114,.12),(3.04,.216,.16),(height-.225,.324,.228)):
        box(street,label+"StringCourses","StreetPaving",(facade+.05,center,z),
            (length,span+.19,thick),bevel=.025)
    eave = height-.106
    pitch = min(1.26, span*.21)
    roof = [(facade+.247,y0-.244,eave),(facade+.247,y1+.244,eave),
            (facade-depth-.23,y1+.244,eave),(facade-depth-.23,y0-.244,eave)]
    ridge_x = facade-depth*.5
    ridge = [(ridge_x,y0+.41,height+pitch),(ridge_x,y1-.41,height+pitch)]
    bm = mesh(street,label+"Roof","StreetSlate")
    vertices = [bm.verts.new(p) for p in roof+ridge]
    for face in ((0,3,2,1),(0,1,5,4),(1,2,5),(2,3,4,5),(3,0,4)):
        bm.faces.new([vertices[i] for i in face])
    box(street,label+"Chimney","StreetBrick",(ridge_x-.20,y1-.71,height+.68),
        (.562,.57,1.84),bevel=.041)
    box(street,label+"ChimneyCap","StreetPaving",(ridge_x-.20,y1-.71,height+1.63),
        (.693,.704,.152),bevel=.022)

    for floor,z in enumerate((1.56,4.37)):
        for bay in range(bays):
            y = y0 + (bay+.5)*span/bays
            width = min(.88,span/bays-.44)
            box(street,label+"WindowFrame","PatinatedTrim",(facade+.059,y,z),
                (.191,width+.136,1.48),bevel=.025)
            glass = "StreetGlass" if (floor,bay) in lit else "StreetDarkGlass"
            box(street,label+"Glazing",glass,(facade+.153,y,z+.014),
                (.018,width-.103,1.223),bevel=.006)
            for zbar in (z-.213,z+.222):
                box(street,label+"Sashes","StreetSlate",(facade+.180,y,zbar),
                    (.041,width-.053,.046),bevel=.006)
            box(street,label+"Sashes","StreetSlate",(facade+.180,y,z+.003),
                (.04,.041,1.30),bevel=.006)
            box(street,label+"Lintels","StreetPaving",(facade+.115,y,z+.752),
                (.236,width+.295,.17),bevel=.030)
            box(street,label+"Sills","StreetPaving",(facade+.111,y,z-.713),
                (.285,width+.26,.138),bevel=.023)
            if glass == "StreetGlass":
                box(street,label+"WindowShade","StairStone",(facade+.164,y,z+.476),
                    (.012,width-.109,.23),bevel=.004)


box(street,"StreetBed","StreetPaving",(-35.096,4.04,-.689),(13.28,23.75,.371))
box(street,"OppositeFootway","ExteriorStone",(-37.66,4.01,-.454),(2.19,23.3,.153),bevel=.039)
for i in range(28):
    y=-7.21+i*.82
    box(street,"OppositeKerb","StairStone",(-36.477,y,-.431),(.212,.804,.175),bevel=.026)
    for row in range(2):
        x=-34.24-.29*row
        box(street,"StreetDrainSets","StreetSlate",(x,y+.411*(row%2),-.507),
            (.254,.794,.041),bevel=.011)
for label,facade,start,stop,height,bays,lit in (
        ("LaneWorkshop",-38.44,-7.52,-2.20,6.05,2,{(0,1),(1,0)}),
        ("LampkeepersHouse",-38.07,-2.13,3.76,6.76,3,{(0,0),(1,1),(1,2)}),
        ("StageLaneHouse",-38.61,3.86,9.62,6.48,3,{(0,1),(1,0)}),
        ("LaneEndHouse",-39.03,9.78,15.51,6.12,2,{(0,0),(1,1)})):
    street_house(label,facade,start,stop,height,bays,lit)
for y in (-.73,5.89,12.35):
    x=-36.94
    lathe(street,"LaneLanternStand","ScenicIron",x,y,
          [(-.386,.119),(-.245,.13),(.03,.071),(.57,.043),(2.58,.039),(2.68,.075)],12)
    box(street,"LaneLanternFrame","ScenicIron",(x,y,2.84),(.223,.223,.342),bevel=.026)
    for a,b in (((.12,0),(.016,.171,.212)),((-.12,0),(.016,.171,.212)),
                ((0,.12),(.171,.016,.212)),((0,-.12),(.171,.016,.212))):
        box(street,"LaneLanternGlass","StreetGlass",(x+a[0],y+a[1],2.85),b,bevel=.006)
    lathe(street,"LaneLanternRoof","ScenicIron",x,y,[(2.985,.152),(3.087,.059),(3.139,.037)],10)
    light("LaneLanternPool",(x+.16,y,2.83),152,(1,.70,.42),.48,6.6,
          target=(x+.79,y-.26,-.27),unity=4.34,angle=126)
    light("LaneLanternWallGlow",(x,y,2.79),44,(1,.72,.47),.35,5.8,unity=1.33)
light("StreetMoonWash",(-30.21,3.57,7.52),222,(.56,.68,.97),3.25,16,
      target=(-38.48,4.22,2.89),unity=5.1,angle=109)
light("StreetLaneFill",(-29.0,1.57,4.1),81,(.65,.72,.91),1.67,11.7,
      target=(-34.21,4.11,-.32),unity=2.13,angle=108)


# Seating and service rooms branch directly off the east hall.
plate(an,"EastAnnexFloor","Floor",10.60,22.58,-.26,5.25,0,.24)
plate(an,"BuffetFloor","Parquet",15.42,22.58,5.25,10.86,0,.24)
plate(an,"EastAnnexCeiling","CapitalIvory",10.60,22.59,-.23,5.25,4.28,.26)
plate(an,"BuffetCeiling","CapitalIvory",15.41,22.59,5.25,10.89,4.28,.26)
partition(an,"EastAnnexFront","Plaster","y",-.12,10.61,22.54,0,4.13,depth=.30)
partition(an,"EastAnnexJunction","Plaster","x",10.51,-.19,.226,.013,4.10,depth=.27)
partition(an,"EastAnnexEndWall","Plaster","x",22.47,-.19,10.73,0,4.15,depth=.26)
partition(an,"AnnexBackReturn","Plaster","y",5.17,10.58,15.57,0,4.17,depth=.19)
partition(an,"BuffetWestWall","Green","x",15.49,5.23,10.75,0,4.17,depth=.21)
partition(an,"BuffetNorthWall","Green","y",10.78,15.43,22.45,0,4.17,depth=.23)
partition(an,"PublicRoomFronts","Plaster","y",3.035,10.60,22.43,0,4.17,
          [(11.48,13.82,0,3.16),(17.26,19.40,0,3.09)],depth=.19)
partition(an,"TicketOfficeDivider","WorkOak","x",16.34,-.18,3.04,0,4.16,depth=.19)
partition(an,"BuffetRoomFront","Plaster","y",5.20,15.48,22.47,0,4.15,
          [(17.37,19.41,0,3.07)],depth=.20)
staff_plaque(fo,"EastPublicWayfinding","BOX OFFICE  /  BUFFET",10.224,3.98,3.33,2.71,yaw=math.pi/2,outward=-1)
for name,x,opening,y,z,face in (
        ("BOX OFFICE",12.65,1.075,3.172,3.33,-1),
        ("WASHROOM",18.33,.961,3.172,3.25,-1),
        ("BUFFET",18.39,.936,5.054,3.23,1)):
    stem=name.replace(" ","")
    arch_lines(an,stem+"Arch",(x,y),(1,0),opening,.52,0,2.49,False)
    staff_plaque(an,stem+"Direction",name,x,y+.109*(-face),z,1.48,outward=face)
transition_finish.east(an,box,tube,mesh,join_rings,authored_uvs,light)
for lo,hi,y in ((10.70,15.36,5.05),(15.56,17.25,5.02),(19.53,22.30,5.02),
                (10.68,11.37,3.17),(13.93,17.11,3.17),(19.57,22.28,3.17)):
    for z,h,material in ((.12,.18,"WorkOak"),(.57,.69,"Wood"),(.94,.095,"VaultMoulding")):
        box(an,"AnnexHallWainscot",material,((lo+hi)/2,y,z),(hi-lo,.092,h),bevel=.018)
for x in (12.05,15.43,18.91,21.31):
    box(an,"AnnexCeilingCrossbands","StairStone",(x,4.11,4.008),(.121,1.98,.106),bevel=.019)
    lathe(an,"AnnexPendantMounts","Brass",x,4.12,
          [(3.66,.065),(3.89,.041),(4.010,.136),(4.076,.114)],14)
    lamp(an,"AnnexHallPendant",(x,4.12,3.56),119,"AnnexHallLight",.32,6.4,.10)
for y in (3.51,4.57):
    box(an,"AnnexHallFloorLines","PatinatedTrim",(16.52,y,.006),(11.65,.033,.018),bevel=.004)

# Recessed ticket windows face a short queue area, with a working aisle behind.
solid(an,"BoxOfficeCounter","WorkOak",(13.12,1.256,.521),(4.49,.726,1.044))
box(an,"StudioRoomBoxOfficeStone","RoomStone",(13.12,1.27,1.077),(4.58,.882,.114),bevel=.036)
for x in (11.43,12.58,13.68,14.80):
    box(an,"BoxOfficeCounterPanels","CarvedOak",(x,1.64,.514),(.861,.076,.679),bevel=.029)
    box(an,"BoxOfficeCounterBeads","VaultMoulding",(x,1.688,.732),
        (.758,.042,.051),bevel=.012)
for x in (11.95,14.25):
    for dx in (-1.055,1.055):
        box(an,"BoxOfficeWicketStiles","WorkOak",(x+dx,1.365,1.67),(.122,.169,1.15),bevel=.024)
        box(an,"BoxOfficeWicketCap","VaultMoulding",(x+dx,1.364,2.197),
            (.164,.203,.148),bevel=.028)
    box(an,"BoxOfficeWicketHeader","CarvedOak",(x,1.378,2.213),(2.125,.191,.242),bevel=.033)
    for j in (-4,-3,-2,2,3,4):
        px=x+j*.159
        tube(an,"BoxOfficeBrassWickets","Brass",[(px,1.396,1.15),(px,1.396,2.09)],.022,8)
    tube(an,"BoxOfficeWicketRails","PatinatedTrim",[(x-.998,1.399,1.976),(x+.998,1.399,1.976)],.025,10)
    box(an,"StudioRoomWicketTray","GalleryWalnut",(x,1.634,1.148),(.318,.242,.047),bevel=.015)
    room_finish.wicket(an,box,tube,mesh,authored_uvs,x)
    staff_plaque(an,"BoxOfficeWindow"+str(round(x)),"TICKETS" if x<13 else "COLLECTION",
                 x,1.507,2.218,1.25,outward=-1)
    lamp(an,"BoxOfficeWicketLantern",(x,1.331,2.590),101,"TicketWicketLight",.16,4.9,.068)
ticket_office.build(an,box,tube,lathe,light,mesh,join_rings,authored_uvs)
final_details.ticket_drop(an,box,tube,mesh,authored_uvs)
for x in (11.98,14.40):
    light("BoxOfficeCounterFill",(x,2.743,3.49),159,(1,.83,.66),1.0,5.4,
          target=(x,1.507,1.62),unity=4.16,angle=96)
solid(an,"BoxOfficeWaitingBench","WorkOak",(15.851,2.469,.231),(.52,1.085,.462))
box(an,"BoxOfficeBenchCushion","Crimson",(15.822,2.469,.511),(.523,1.096,.128),bevel=.043)

# East washroom, with an entrance aisle and two recessed cubicles.
box(an,"EastWashroomTileFloor","ServiceTiles",(19.446,1.414,.006),(5.961,3.136,.023))
partition(an,"EastWashroomStallFront","WorkOak","x",20.01,.016,2.924,0,2.44,
          [(.259,1.205,0,2.18),(1.779,2.771,0,2.18)],depth=.106)
solid(an,"EastWashroomDivider","WorkOak",(21.219,1.492,1.181),(2.369,.102,2.362))
for x,y,w,d in ((16.537,1.373,.10,2.751),(21.186,.044,2.344,.06),
                (21.186,2.931,2.344,.06),(22.291,1.478,.06,2.805)):
    box(an,"EastWashroomTileDado","Porcelain",(x,y,.548),(w,d,1.044),bevel=.019)
# Glazed dado and a narrow dark border protect the working surfaces.
box(an,"EastWashroomUpperPlaster","CapitalIvory",(18.361,.067,2.240),
    (3.746,.059,2.104),bevel=.022)
box(an,"EastWashroomWallBase","StairStone",(18.369,.097,.123),
    (3.741,.104,.220),bevel=.023)
for row in range(4):
    z=.247+.207*row
    for j in range(11):
        u=16.575+j*.352-(row%2)*.169
        v=u+.337
        lo,hi=max(16.51,u),min(20.223,v)
        if hi-lo>.021:
            box(an,"EastWashroomGlazedTiles","Porcelain",((lo+hi)/2,.094,z),
                (hi-lo,.055,.194),bevel=.014)
for z,material in ((1.021,"Enamel"),(1.109,"PatinatedTrim")):
    box(an,"EastWashroomDadoBorder",material,(18.371,.126,z),
        (3.756,.058,.054),bevel=.011)
box(an,"EastWashroomTowelShelf","StairStone",(17.229,.241,1.293),
    (.781,.314,.081),bevel=.025)
for j in range(4):
    box(an,"EastWashroomTowels","Porcelain",(17.216,.248+.008*j,1.355+.039*j),
        (.467,.211,.052),bevel=.021)
solid(an,"EastWashroomVanityBase","WorkOak",(16.961,1.347,.441),(.703,2.192,.882))
box(an,"StudioRoomWashroomStone","RoomStone",(16.988,1.349,.919),(.783,2.287,.101),bevel=.027)
for y in (.835,1.86):
    x=17.025
    room_finish.basin(an,lathe,tube,x,y,.969,.212,16.746)
    box(an,"EastWashroomMirrorFrames","PatinatedTrim",(16.516,y,1.846),(.096,.822,1.064),bevel=.044)
    room_finish.mirror(an,mesh,authored_uvs,tube,16.577,y,1.844,.703,.932)
    lamp(an,"EastMirrorLamp",(16.680,y,2.483),76,"EastWashroomMirror",.14,5.2,.064)
for y in (.718,2.238):
    x=21.935
    lathe(an,"EastWashroomBowls","Porcelain",x,y,
          [(.003,.133),(.176,.164),(.249,.237),(.414,.243),(.483,.212),(.480,.168),(.340,.047)],24)
    tube(an,"EastWashroomSeats","WorkOak",[(x+.206*math.cos(t*math.tau/36),
        y+.197*math.sin(t*math.tau/36),.494) for t in range(37)],.018,8)
    box(ph,"10_EastWashroomBowls","Black",(x,y,.245),(.445,.448,.490))
    solid(an,"EastWashroomCisterns","Porcelain",(22.266,y,1.081),(.256,.477,.422))
    box(an,"EastWashroomCisternLids","StairStone",(22.258,y,1.306),(.287,.507,.077),bevel=.024)
    room_finish.cistern(an,box,tube,lathe,(22.264,y,.878),(22.135,y-.144),(22.070,y,.391))
for y,dy in ((1.18,.033),(2.746,.060)):
    solid(an,"EastCubicleOpenDoors","WorkOak",(20.505,y+dy,1.087),(.973,.075,2.148))
    box(an,"EastCubicleEdge","VaultMoulding",(20.927,y+dy-.044,1.29),(.104,.031,.121),bevel=.015)
    tube(an,"EastCubicleLatch","Brass",[(20.833,y+dy-.059,1.266),(20.963,y+dy-.068,1.266)],.016,8)
final_details.washroom(an,box,tube,lathe,east=True)
light("EastWashroomCeilingFill",(18.45,1.98,3.69),205,(.95,.92,.82),1.33,7.1,
      target=(19.52,1.31,.89),unity=4.86,angle=110)
light("EastWashroomTilesFill",(18.75,2.56,3.40),105,(.88,.93,1),.91,6.0,
      target=(18.19,.136,.93),unity=2.35,angle=87)

chapter_finish.washroom_finish(pu,an,box,tube)
# From the same hall, the interval buffet has its own seating and service counter.
solid(an,"IntervalBuffetCounter","CarvedOak",(19.35,9.574,.542),(5.136,.812,1.084))
box(an,"StudioRoomBuffetMarbleTop","RoomBarMarble",(19.35,9.506,1.103),(5.27,.983,.118),bevel=.037)
for x in (17.273,18.32,19.36,20.405,21.442):
    box(an,"BuffetRaisedPanels","WorkOak",(x,9.139,.556),(.842,.075,.698),bevel=.035)
    tube(an,"BuffetPanelInlay","Brass",[(x-.329,9.089,.310),(x+.329,9.089,.310),
        (x+.329,9.089,.790),(x-.329,9.089,.790),(x-.329,9.089,.310)],
         .017,7,frame=(0,1,0))
tube(an,"BuffetFootRail","Brass",[(16.93,8.943,.239),(21.765,8.943,.239)],.037,9)
for x in (17.16,19.35,21.52):
    tube(an,"BuffetFootRailBrackets","PatinatedTrim",[(x,9.19,.241),(x,8.944,.239)],.034,8)
    box(an,"BuffetBackboard","Green",(x,10.603,2.075),(1.768,.090,1.422),bevel=.041)
    arch_lines(an,"BuffetBackbarFrames",(x,10.503),(1,0),.778,.32,1.222,2.321,False)
    for z in (1.32,1.87):
        box(an,"BuffetGlassShelves","WorkOak",(x,10.41,z),(1.593,.323,.091),bevel=.022)
        for j in range(5):
            px=x+(j-2)*.244
            height=.29+.049*((j+round(x))%4)
            finish=("Enamel","Clerestory","CloakBrown","StreetDarkGlass")[(j+round(z*3))%4]
            lathe(an,"BuffetBottles",finish,px,10.446,[(z+.046,.044),(z+.063,.069),
                  (z+height*.70,.062),(z+height*.80,.028),(z+height,.025)],22,smooth=True)
            lathe(an,"BuffetBottleCaps","PatinatedTrim",px,10.446,
                  [(z+height-.013,.028),(z+height+.018,.028)],12)
            if j in (0,2,4):
                room_finish.bottle_label(an,mesh,authored_uvs,px,10.446,z,height)
    lamp(an,"BackbarWallLamp",(x,10.275,2.970),120,"BackbarLight",.21,5.9,.071)
for x,y in ((16.814,6.394),(20.965,7.124)):
    solid(an,"BuffetStandingTableFoot","WorkOak",(x,y,.118),(.60,.59,.236))
    lathe(an,"BuffetStandingTable","Wood",x,y,[(.022,.312),(.069,.323),(.246,.133),
          (.915,.072),(1.012,.128),(1.022,.404)],20)
    lathe(an,"StudioRoomBuffetTableMarble","RoomBarMarble",x,y,[(1.008,.398),(1.033,.417),(1.079,.395)],24)
    lathe(an,"BuffetTableGlasses","CutGlass",x-.11,y+.068,
          [(1.08,.038),(1.099,.037),(1.142,.018),(1.172,.054),(1.233,.052)],12)
buffet_seating.build(an,box,tube,lathe,light,mesh,join_rings,authored_uvs)
box(ph,"10_BuffetBenchBase","Black",(22.070,7.030,.240),(.686,2.837,.48))
for x in (17.93,20.42):
    lathe(an,"BuffetPendantChains","Brass",x,7.421,
          [(3.27,.073),(3.41,.035),(4.014,.035),(4.05,.097)],12)
    lamp(an,"BuffetPendant",(x,7.421,3.15),151,"BuffetPendantLight",.29,6.2,.106)
    light("BuffetBarWash",(x,8.16,3.35),141,(1,.81,.61),.92,5.7,
          target=(x,9.37,1.31),unity=3.24,angle=96)

chapter_finish.buffet_finish(an,box,tube)
room_finish.buffet(an,lathe,tube,box,mesh,authored_uvs)
# Exterior trim gives the annex a distinct street-facing, lower roofline.
for x in (11.45,14.40,17.56,20.79):
    fanlight(an,"AnnexFacadeFanlights",x,-.288,2.27,.829,.68)
    box(an,"AnnexFacadeWindowSills","ExteriorStone",(x,-.359,2.232),(1.941,.316,.163),bevel=.028)
for z,w,h in ((.224,.188,.281),(1.02,.136,.118),(3.21,.188,.105),(3.97,.366,.220)):
    box(an,"AnnexExteriorBands","ExteriorStone",(16.608,-.331,z),(12.012,w,h),bevel=.025)
for x in (10.79,15.39,19.14,22.37):
    for j in range(9):
        width=.436 if j%2 else .531
        box(an,"AnnexExteriorQuoins","ExteriorStone",(x,-.319,.29+j*.421),
            (width,.293,.382),bevel=.021)

# A stage-level transit store off the rear crossover, with room to turn a flat on its dolly.
plate(ks,"SceneryStoreFloor","StageWood",-12.49,-2.29,55.80,61.00,.85,.26)
plate(ks,"SceneryStoreCeiling","Plaster",-12.50,-2.28,55.80,61.00,4.425,.25)
partition(ks,"SceneryStoreLeft","WorkOak","x",-12.36,55.82,60.93,.85,4.29,depth=.23)
partition(ks,"SceneryStoreRight","WorkOak","x",-2.38,55.82,60.93,.85,4.29,depth=.22)
partition(ks,"SceneryStoreBack","FlyMask","y",backstage_finish.LOADING_DOOR_Y,
          -12.35,-2.39,.85,4.31,
          [(store_portal-transport_half,store_portal+transport_half,.85,transport_head)],depth=.25)
backstage_finish.store_entrance(ks,box,tube,extrude)
backstage_finish.loading_bay(ks,ph,box,tube,extrude,solid,plate,partition,light,lamp,staff_plaque)
staff_plaque(ks,"SceneryStoreSign","SCENERY STORE",-6.37,55.63,3.56,1.72,font_size=.139)
staff_plaque(se,"SceneryRouteSign","TO STAGE",-11.55,51.99,3.53,1.01,outward=-1,font_size=.117)
def store_box(*args,**kwargs):
    return box(ks,*args,**kwargs)

def store_tube(*args,**kwargs):
    return tube(ks,*args,**kwargs)

def store_extrude(*args,**kwargs):
    return extrude(ks,*args,**kwargs)

def store_ink(name,text,x,y,z,size):
    plaque_lettering(ks,name,text,Vector((x,y+.045,z)),
                     Vector((1,0,0)),Vector((0,-1,0)),size,"CallInk")

scenery_store.racks(store_box,store_tube,store_extrude)
scenery_store.crates(store_box,store_tube,store_ink)
scenery_store.dolly(store_box,store_tube)
for x in scenery_store.RACKS:
    box(ph,"11_SceneryRackBase","Black",(x,60.14,1.014),(.86,1.146,.328))
    box(ph,"11_SceneryRackFootprint","Black",(x,60.14,2.265),(.805,1.003,2.773))
for x,y in scenery_store.CRATES:
    box(ph,"11_SceneryPackingCrates","Black",(x,y,1.236),(1.24,.854,.772))
box(ph,"11_SceneryDolly","Black",(*scenery_store.DOLLY,1.016),(1.195,.887,.328))
# Park the widest spare flat along the west wall, outside the loading line.
def spare_flat_point(x,z):
    return (-12.15+.121*(z-.88),59.23+x+8.61,z)
outline=[spare_flat_point(x,z) for x,z in
         ((-9.83,.878),(-7.39,.878),(-7.39,3.624),(-9.83,3.624))]
extrude(ks,"ScenerySparePaintedFlat","Plaster",outline,(.112,0,0))
box(ph,"11_SpareScenicFlat","Black",(-11.91,59.23,2.25),(.50,2.44,2.75))
for x in (-9.812,-7.408):
    edge=[spare_flat_point(x,z) for z in (.917,3.594)]
    tube(ks,"ScenerySpareFlatEdging","CarvedOak",[(a+.149,b,c) for a,b,c in edge],.052,8)
for z in (1.109,3.557):
    edge=[spare_flat_point(x,z) for x in (-9.807,-7.413)]
    tube(ks,"ScenerySpareFlatEdging","CarvedOak",[(a+.148,b,c) for a,b,c in edge],.048,8)
for x in (-9.27,-7.98):
    for dx in (-.049,.048):
        line=[spare_flat_point(x+dx,z) for z in (1.131,2.59)]
        tube(ks,"ScenerySpareFlatPaintedArch","StairStone",
             [(a,b-.031,c) for a,b,c in line],.027,8)
for r in (.651,.757):
    arc=[spare_flat_point(-8.618+r*math.cos(i*math.pi/29),
          2.577+r*.83*math.sin(i*math.pi/29)) for i in range(30)]
    tube(ks,"ScenerySpareFlatPaintedArch","StairStone",
         [(a+.142,b,c) for a,b,c in arc],.027,8)
light("SceneryFlatWorkWash",(-9.84,57.56,3.66),128,(.96,.80,.60),1.24,8.0,
      target=(-11.92,59.15,2.10),unity=3.79,angle=93)
for x,y in ((-9.68,58.81),(-5.58,57.413)):
    box(ks,"SceneryCagedFixture","ScenicIron",(x,y,4.102),(.337,.383,.159),bevel=.030)
    lamp(ks,"SceneryPractical",(x,y,3.94),131,"SceneryStoreLamp",.28,6.7,.075)
    light("SceneryRoomWorkLight",(x,y,3.84),126,(.83,.83,.72),1.18,7.3,
          target=(x+.459,y+.752,1.08),unity=3.69,angle=103)
room_finish.store_fixture(ks,lathe,tube,mesh,authored_uvs)
light("SceneryRackWorkFill",(-7.33,57.92,3.37),105,(.91,.91,.78),.67,4.71,
      target=(-5.86,60.11,2.12),unity=2.19,angle=89)
light("SceneryWagonSideFill",(-9.35,57.33,2.85),74,(.98,.86,.69),.45,3.93,
      target=(-6.92,58.62,1.10),unity=1.71,angle=82)



# The shared box anteroom occupies part of the existing lower gallery floor.
anteroom_return = [(10.227,16.67,3.196),(8.48,16.67,3.196),
                   (7.019,18.03,3.196),(7.019,20.27,3.196)]
anteroom_profile = [(-.09,0),(.09,0),(.09,2.73),(-.09,2.73)]
curved_band(gr,"BoxAnteroomReturn","GalleryPaint",anteroom_return,anteroom_profile)
curved_band(ph,"12_BoxAnteroomReturn","Black",anteroom_return,anteroom_profile)
partition(gr,"BoxAnteroomEast","Damask","x",10.227,16.67,20.27,3.192,5.929,
          [(17.589,19.301,3.192,5.597)],depth=.18)
# Paneled return and room sign face the entrance; the chamfer keeps the view through open.
curved_band(gr,"BoxAnteroomOutsideDado","GalleryWalnut",anteroom_return,
            [(-.080,.062),(-.115,.062),(-.118,.811),(-.085,.811)])
curved_band(gr,"BoxAnteroomOutsideBead","PatinatedTrim",anteroom_return,
            [(-.094,.760),(-.132,.758),(-.137,.818),(-.087,.826)])
curved_band(gr,"BoxAnteroomOutsideCornice","VaultMoulding",anteroom_return,
            [(-.081,2.433),(-.119,2.430),(-.131,2.497),(-.084,2.523)])
partition(gr,"BoxAnteroomFar","Plaster","y",20.27,7.106,10.138,3.195,5.931,depth=.18)
arch_lines(gr,"BoxAnteroomPortal",(10.248,18.445),(0,1),.753,.416,3.207,5.077,False)
staff_plaque(gr,"BoxAnteroomSign","BOX ANTEROOM",10.352,18.445,5.651,1.73,yaw=math.pi/2)
return_angle = math.atan2(16.67-18.03,8.48-7.019)
staff_plaque(gr,"BoxAnteroomReturnSign","BOX ANTEROOM",7.673,17.268,4.749,1.373,
             yaw=return_angle,font_size=.143,height=.263)
light("BoxAnteroomReturnWash",(6.73,15.63,5.37),110,(1,.87,.72),.70,4.8,
      target=(7.77,17.36,4.34),unity=2.28,angle=78)
box(gr,"BoxAnteroomReturnSconceMount","PatinatedTrim",(6.893,19.38,5.04),
    (.073,.141,.232),bevel=.014)
tube(gr,"BoxAnteroomReturnSconceArm","Brass",[(6.862,19.38,5.019),
     (6.763,19.38,5.066),(6.739,19.38,5.130)],.025,8)
lamp(gr,"BoxAnteroomReturnSconce",(6.739,19.38,5.229),71,
     "BoxAnteroomReturnLight",.15,3.3,.058)
box(gr,"BoxAnteroomEntrySconceMount","PatinatedTrim",(10.338,17.112,5.178),
    (.057,.158,.221),bevel=.016)
tube(gr,"BoxAnteroomEntrySconceArm","Brass",[(10.345,17.112,5.155),
     (10.458,17.112,5.188),(10.478,17.112,5.239)],.031,8)
lamp(gr,"BoxAnteroomEntrySconce",(10.478,17.112,5.346),83,
     "BoxAnteroomEntryLight",.13,4.4,.062)
box(gr,"BoxAnteroomSill","StairStone",(10.293,18.445,3.214),
    (.432,1.537,.041),bevel=.012)
chapter_finish.gallery_finish(gr,box,tube)
decal_panel(gr,"BoxAnteroomRug","RunnerVelvet",[(8.25,17.114,3.196),
    (9.786,17.114,3.196),(9.786,19.882,3.196),(7.281,19.882,3.196),
    (7.281,18.19,3.196)],(0,0,.029),(0,7.281,9.786,1,17.114,18.498))
for z,material,r in ((3.342,"WorkOak",.039),(4.019,"PatinatedTrim",.038),(5.764,"VaultMoulding",.047)):
    tube(gr,"BoxAnteroomWallTrim",material,[(10.071,16.782,z),(8.524,16.782,z),
         (7.128,18.083,z),(7.128,20.148,z),(10.092,20.148,z)],r,8)
box(gr,"BoxAnteroomCeilingRose","CarvedOak",(8.648,18.464,5.859),
    (.573,.567,.145),bevel=.051)
lathe(gr,"BoxAnteroomPendantMount","Brass",8.648,18.464,
      [(5.403,.059),(5.741,.036),(5.815,.087),(5.858,.137)],16)
lamp(gr,"BoxAnteroomPendant",(8.648,18.464,5.324),104,"BoxAnteroomPendantLight",.19,5.1,.091)
light("BoxAnteroomFill",(9.351,18.751,5.306),165,(1,.88,.74),.97,5.3,
      target=(7.65,18.90,4.13),unity=3.42,angle=98)
light("BoxAnteroomMirrorBounce",(8.70,18.21,5.18),45,(.90,.92,.97),.74,3.6,
      target=(9.27,16.90,4.59),unity=.49,angle=107)
for x in (7.608,8.594,9.580):
    for y,front in ((16.793,1),(20.147,-1)):
        if y < 18 and x < 9:
            continue
        box(gr,"BoxAnteroomDado","GalleryWalnut",(x,y,3.683),(.885,.077,.592),bevel=.024)
        box(gr,"BoxAnteroomDadoRaisedPanel","WorkOak",(x,y+front*.052,3.681),
            (.686,.051,.428),bevel=.019)
        tube(gr,"BoxAnteroomDadoBead","PatinatedTrim",
             [(x-.313,y+front*.083,3.497),(x+.313,y+front*.083,3.497),
              (x+.313,y+front*.083,3.864),(x-.313,y+front*.083,3.864),
              (x-.313,y+front*.083,3.497)],.009,7,frame=(0,1,0))
# Wall finishes tuck behind the portal rather than projecting into the passage.
for y in (17.13,20.01):
    box(gr,"BoxPortalSidePilaster","GalleryWalnut",(10.339,y,4.023),
        (.087,.132,1.475),bevel=.024)
    box(gr,"BoxPortalSideFoot","PatinatedTrim",(10.390,y,3.333),
        (.107,.163,.185),bevel=.018)
light("GalleryPassageDoorBounce",(11.51,16.36,5.461),83,(1,.86,.71),.71,6.1,
      target=(10.477,19.09,4.11),unity=1.53,angle=84)

def gallery_bench(name, x, y, floor, width, depth):
    box(ph,"12_"+name,"Black",(x,y,floor+.256),(width,depth,.512))
    for dx in (-(width/2-.127),width/2-.127):
        for dy in (-(depth/2-.086),depth/2-.086):
            lathe(gr,name+"TurnedFeet","GalleryWalnut",x+dx,y+dy,[
                (floor+.003,.057),(floor+.044,.066),(floor+.094,.056),
                (floor+.174,.038),(floor+.316,.058)],14)
    box(gr,name+"Apron","GalleryWalnut",(x,y,floor+.342),
        (width-.013,depth-.013,.170),bevel=.033)
    visible_y=y+(1 if name.startswith("Upper") else -1)*(depth/2-.004)
    for z in (.302,.373):
        tube(gr,name+"ApronBead","PatinatedTrim",[(x-width*.45,visible_y,floor+z),
             (x+width*.45,visible_y,floor+z)],.013,8)
    for side in (-1,1):
        cx=x+side*width*.253
        box(gr,name+"Cushions","Crimson",(cx,y,floor+.466),
            (width*.496,depth+.006,.133),bevel=.050)
        tube(gr,name+"CushionPiping","Red",[(cx-width*.208,visible_y,floor+.452),
             (cx+width*.208,visible_y,floor+.452)],.012,8)


def gallery_coat(y, scale, finish):
    # The shoulder, sleeve and hem folds are sewn into the visible volume of the garment.
    x=7.543
    top=4.787
    bm=mesh(gr,"BoxAnteroomTailoredCoats",finish)
    profile=((0,.057,.046),(.065,.133,.061),(.142,.151,.070),(.252,.122,.059),
             (.404,.115,.060),(.573,.126,.057),(.749,.150,.055),(.815,.149,.049))
    rings=[]
    for drop,width,depth in profile:
        ring=[]
        for i in range(32):
            a=i*math.tau/32
            fold=.010*math.sin(7*a+drop*3)+.005*math.sin(12*a-drop*3.5)
            ring.append(bm.verts.new((x+(depth+fold)*math.cos(a)+.022*drop,
                y+width*scale*math.sin(a),top-drop*scale-.015*math.cos(3*a)*drop)))
        rings.append(ring)
    join_rings(bm,rings,True)
    for side in (-1,1):
        sleeve=[]
        for spread,drop,rx,rz in ((.101,.128,.058,.070),(.148,.239,.061,.065),
                                  (.174,.359,.047,.062),(.183,.466,.041,.034)):
            sleeve.append([bm.verts.new((x+rx*math.cos(i*math.tau/16),
                        y+side*spread*scale,top-drop*scale+rz*math.sin(i*math.tau/16)))
                        for i in range(16)])
        join_rings(bm,sleeve,True)
        for ring in sleeve:
            for vert in ring:
                for face in vert.link_faces:
                    face.smooth=True
        tube(gr,"BoxAnteroomCoatLapel","GalleryWalnut",
            [(x+.042,y+side*.051,top-.022),(x+.079,y+side*.096,top-.131*scale),
             (x+.072,y+side*.021,top-.309*scale)],.011,7)
    for drop in (.328,.454,.567):
        padded(gr,"BoxAnteroomCoatButtons","PatinatedTrim",
            (x+.065+.021*drop,y-.022,top-drop*scale),(.017,.032,.035))
    tube(gr,"BoxAnteroomCoatHangers","Brass",[(x,y-.149*scale,top-.142*scale),
        (x,y,4.874),(x,y+.149*scale,top-.142*scale)],.013,8)
    for ring in rings:
        for vert in ring:
            for face in vert.link_faces:
                face.smooth=True
    tube(gr,"BoxAnteroomCoatHooks","Brass",[(x,y,4.866),(x,y,4.931),
        (x-.032,y,4.970),(x-.070,y,4.945),(x-.046,y,4.907)],.012,8)


# Shelves and fitted drawers stay within the original wardrobe footprint.
solid(gr,"BoxAnteroomWardrobe","GalleryWalnut",(7.368,19.282,3.528),(.531,1.596,.656))
box(gr,"BoxAnteroomWardrobeBack","GalleryWalnut",(7.145,19.283,4.510),(.090,1.553,1.422),bevel=.031)
box(gr,"BoxAnteroomWardrobeShelf","GalleryWalnut",(7.384,19.283,5.235),
    (.629,1.668,.121),bevel=.030)
for y in (18.50,20.061):
    box(gr,"BoxAnteroomWardrobeSides","GalleryWalnut",(7.385,y,4.372),
        (.557,.089,1.746),bevel=.016)
    box(gr,"BoxAnteroomWardrobeStiles","CarvedOak",(7.665,y,4.433),
        (.091,.122,1.625),bevel=.025)
box(gr,"BoxAnteroomWardrobeCornice","CarvedOak",(7.408,19.282,5.311),
    (.648,1.705,.093),bevel=.020)
tube(gr,"BoxAnteroomWardrobeCrownBead","PatinatedTrim",[(7.737,18.498,5.280),
     (7.737,20.062,5.280)],.017,8)
for y in (18.896,19.652):
    box(gr,"BoxAnteroomWardrobeDrawers","GalleryWalnut",(7.647,y,3.561),
        (.081,.680,.487),bevel=.026)
    tube(gr,"BoxAnteroomDrawerBeads","PatinatedTrim",[(7.697,y-.284,3.392),
        (7.697,y+.284,3.392),(7.697,y+.284,3.730),(7.697,y-.284,3.730),
        (7.697,y-.284,3.392)],.011,7,frame=(1,0,0))
    tube(gr,"BoxAnteroomDrawerHandles","Brass",[(7.691,y-.097,3.565),
        (7.746,y-.058,3.532),(7.746,y+.058,3.532),(7.691,y+.097,3.565)],.016,8)
tube(gr,"BoxAnteroomWardrobeRail","Brass",[(7.519,18.517,4.944),
     (7.519,20.028,4.944)],.027,8)
for y,scale,finish in ((18.760,1,"CloakBrown"),(19.254,.94,"CloakBlue"),(19.776,.89,"Red")):
    gallery_coat(y,scale,finish)

# The bevelled arch and a second gold bead frame the inset mirror.
mirror_x=9.275
outline=[(mirror_x-.299,16.917,3.992),(mirror_x+.299,16.917,3.992)]
outline.extend((mirror_x+.299*math.cos(i*math.pi/32),16.917,
                4.890+.283*math.sin(i*math.pi/32)) for i in range(33))
decal_panel(gr,"BoxAnteroomArchedMirror","GalleryMirror",outline,(0,.027,0),
            (0,mirror_x-.299,mirror_x+.299,2,3.992,5.173))
vertical_arch(gr,"BoxAnteroomMirrorArch","GalleryWalnut",(mirror_x,16.873),(1,0),
              .298,.284,3.983,4.890,.116,.158,40)
mirror_bead=[(mirror_x-.322,16.962,4.017)]
mirror_bead.extend((mirror_x+.322*math.cos(i*math.pi/40),16.962,4.890+.301*math.sin(i*math.pi/40))
                   for i in range(40,-1,-1))
mirror_bead.append((mirror_x+.322,16.962,4.017))
tube(gr,"BoxAnteroomMirrorGiltBead","Brass",mirror_bead,.016,9,frame=(0,1,0))
box(gr,"BoxAnteroomMirrorLowerFrame","CarvedOak",(mirror_x,16.886,3.973),
    (.895,.177,.103),bevel=.028)
box(gr,"BoxAnteroomMirrorLowerBead","Brass",(mirror_x,16.977,4.002),
    (.657,.042,.042),bevel=.012)
gallery_bench("BoxAnteroomBench",8.844,19.897,3.20,1.816,.492)

# The existing gallery's curve becomes the engraved wayfinding plan.
box(gr,"UpperUsherRug","Carpet",(9.945,15.242,6.248),(3.154,1.606,.034),bevel=.012)
box(gr,"UpperUsherBacking","GalleryPaint",(9.958,14.410,7.559),
    (3.124,.102,2.167),bevel=.032)
box(gr,"UpperUsherWainscot","GalleryWalnut",(9.965,14.470,6.736),
    (3.243,.078,.806),bevel=.025)
for x in (8.734,9.348,10.556,11.172):
    box(gr,"UpperUsherInsetPanels","WorkOak",(x,14.518,6.745),
        (.472,.034,.514),bevel=.016)
for z in (6.347,7.161):
    box(gr,"UpperUsherDadoCapping","CarvedOak",(9.963,14.527,z),
        (3.25,.099,.085),bevel=.020)
for x in (8.334,11.583):
    box(gr,"UpperUsherPilasters","StairStone",(x,14.514,7.479),
        (.155,.262,2.421),bevel=.026)
    box(gr,"UpperUsherPilasterCaps","VaultMoulding",(x,14.509,8.581),
        (.244,.315,.161),bevel=.031)
box(gr,"UpperUsherCrown","VaultMoulding",(9.960,14.459,8.698),
    (3.449,.257,.181),bevel=.035)
gallery_bench("UpperUsherBench",9.017,14.765,6.24,1.242,.425)
for x in (10.436,10.930):
    for y in (14.670,15.001):
        lathe(gr,"UpperUsherDeskTurnedLegs","GalleryWalnut",x,y,
              [(6.244,.044),(6.306,.054),(6.421,.033),(6.715,.044),
               (7.011,.064),(7.145,.051)],12)
box(ph,"12_UpperUsherDesk","Black",(10.681,14.830,6.739),(.714,.458,.998))
box(gr,"UpperUsherDeskApron","GalleryWalnut",(10.681,14.830,7.130),
    (.699,.452,.196),bevel=.030)
box(gr,"UpperUsherDeskDrawer","WorkOak",(10.680,15.069,7.125),
    (.495,.052,.115),bevel=.019)
tube(gr,"UpperUsherDeskPull","Brass",[(10.607,15.096,7.12),
     (10.642,15.137,7.101),(10.716,15.137,7.101),(10.754,15.096,7.12)],.015,8)
box(gr,"UpperUsherDeskTop","Lime",(10.684,14.836,7.264),(.769,.554,.092),bevel=.022)
box(gr,"UpperUsherLedger","CloakBrown",(10.592,14.849,7.332),(.269,.341,.042),.087,.013)
box(gr,"UpperUsherLedgerPaper","ScorePaper",(10.593,14.853,7.360),
    (.239,.310,.025),.082,.009)
lathe(gr,"UpperUsherInkstand","Enamel",10.870,14.788,
      [(7.309,.047),(7.329,.053),(7.382,.041),(7.404,.030)],14)
tube(gr,"UpperUsherPen","PatinatedTrim",[(10.748,14.954,7.343),
     (10.855,15.025,7.343),(10.888,15.048,7.338)],.011,8)
staff_plaque(gr,"UpperUsherSign","UPPER CIRCLE",9.988,14.518,8.447,1.65,outward=-1)
box(gr,"UpperUsherSeatPlanFrame","GalleryWalnut",(9.949,14.491,7.733),
    (1.251,.141,.901),bevel=.044)
box(gr,"UpperUsherSeatPlanBoard","Enamel",(9.948,14.572,7.733),
    (1.079,.035,.759),bevel=.011)
tube(gr,"UpperUsherSeatPlanBead","Brass",[(9.418,14.594,7.357),
     (10.479,14.594,7.357),(10.479,14.594,8.111),(9.418,14.594,8.111),
     (9.418,14.594,7.357)],.012,8,frame=(0,1,0))


final_details.gallery(gr,box,tube)


def upper_plan(x,y,depth=14.592):
    return (9.948-.032*x,depth,7.438+.019*(y-14.16))


curve=gallery_curves[True]
tube(gr,"UpperSeatPlanGalleryRail","ReliefLeaf",
     [upper_plan(point.x,point.y) for point in curve],.012,7,frame=(0,1,0))
outside=[(8.62,41.39),(10.46,41.39),(10.46,35.12),(12.31,35.12),(12.31,14.16),
         (-12.31,14.16),(-12.31,35.12),(-10.46,35.12),(-10.46,41.39),(-8.62,41.39)]
tube(gr,"UpperSeatPlanOutline","ScorePaper",[upper_plan(x,y) for x,y in outside],
    .010,6,frame=(0,1,0))
for side in (-1,1):
    for y in (35.41,36.36,37.31,38.26,39.21,40.16):
        tube(gr,"UpperSeatPlanStairMarks","ScorePaper",
             [upper_plan(side*x,y) for x in (10.61,12.18)],.006,6,frame=(0,1,0))
    for y in (26.27,27.86,29.45,31.04,32.63):
        tube(gr,"UpperSeatPlanBoxMarks","ReliefLeaf",
             [upper_plan(side*x,y) for x in (9.07,10.15)],.008,6,frame=(0,1,0))
staff_plaque(gr,"UpperSeatPlanStageLabel","STAGE",9.948,14.590,8.035,.313,
             outward=-1,font_size=.069,height=.111)
x,y,z=upper_plan(9.94,15.31,14.611)
lathe(gr,"UpperSeatPlanHere","Red",x,z,[(y-.023,.023),(y+.018,.023)],16,"y")
staff_plaque(gr,"UpperSeatPlanHereLabel","HERE",x+.147,14.601,z-.031,.182,
             outward=-1,font_size=.042,height=.069)
tube(gr,"UpperSeatPlanHereRing","Gold",[(x+.030*math.cos(i*math.tau/20),
     y-.009,z+.030*math.sin(i*math.tau/20)) for i in range(21)],.006,6,frame=(0,1,0))
for x in (8.623,11.291):
    lamp(gr,"UpperUsherSconce",(x,14.562,8.124),60,"UpperUsherSconceLight",.18,4.7,.059)
room_finish.gallery(gr,box,tube,mesh,authored_uvs)
light("UpperUsherFill",(10.186,15.834,8.547),105,(1,.90,.77),.87,4.75,
      target=(9.971,14.602,7.682),unity=2.31,angle=95)

# Continuous joinery outside the boxes ties the seating approaches to the two landings.
for side in (-1,1):
    for floor,entry,end in ((3.20,14.458,34.997),(6.24,14.464,34.410)):
        length=end-entry
        span=length/6
        for offset,h,depth,finish in (
                (.132,.195,.140,"GalleryWalnut"),(.59,.763,.103,"WorkOak"),
                (1.053,.107,.148,"VaultMoulding"),(2.319,.116,.134,"VaultMoulding")):
            box(pa,"PassageContinuousTrim",finish,(side*12.123,(entry+end)/2,floor+offset),
                (depth,length,h),bevel=.020)
        for bay in range(6):
            y=entry+(bay+.5)*span
            box(pa,"PassagePaintedWallFields","GalleryPaint",(side*12.128,y,floor+1.688),
                (.092,span-.062,1.189),bevel=.022)
            box(pa,"PassageInsetWoodPanels","GalleryWalnut",(side*12.050,y,floor+.570),
                (.061,span-.39,.507),bevel=.023)
            for height in (.373,.782):
                tube(pa,"PassageWoodPanelBeads","PatinatedTrim",
                     [(side*12.016,y-span/2+.248,floor+height),
                      (side*12.016,y+span/2-.248,floor+height)],.013,8)
            for d in (-1,1):
                yy=y+d*(span/2-.216)
                tube(pa,"PassageWoodPanelStiles","PatinatedTrim",
                     [(side*12.015,yy,floor+.373),(side*12.015,yy,floor+.782)],.012,8)
            # Woven fields are small insets in the painted wall rather than a full-height repeat.
            if bay%2==1:
                box(pa,"PassageTapestryBacking","GalleryWalnut",(side*12.048,y-.454,floor+1.724),
                    (.107,1.002,.965),bevel=.028)
                box(pa,"PassageTapestryFields","Damask",(side*11.992,y-.454,floor+1.726),
                    (.041,.866,.807),bevel=.015)
                line=[(side*11.960,y-.871,floor+1.338),(side*11.960,y-.037,floor+1.338),
                      (side*11.960,y-.037,floor+2.111),(side*11.960,y-.871,floor+2.111),
                      (side*11.960,y-.871,floor+1.338)]
                tube(pa,"PassageTapestryFrames","PatinatedTrim",line,.016,8,frame=(1,0,0))
        for y in (19.83,25.93,31.59):
            x=side*11.918
            base=floor+1.825
            box(pa,"PassageSconceMounts","GalleryWalnut",(side*12.078,y,base-.133),
                (.103,.160,.258),bevel=.024)
            tube(pa,"PassageSconceArms","Brass",[(side*12.052,y,base-.185),
                 (side*11.937,y,base-.153),(x,y,base-.057)],.026,8)
            lathe(pa,"PassageSconceCollars","Brass",x,y,
                [(base-.149,.059),(base-.096,.084),(base-.064,.110),(base-.037,.098)],14)
            lathe(pa,"PassageSconceGlass","Lamp",x,y,
                [(base-.038,.074),(base+.015,.081),(base+.111,.048),(base+.158,.024)],16)
            light("PassageGuidingLight",(x-side*.095,y+.072,base+.09),112,(1,.86,.69),1.05,7.1,
                  target=(side*11.10,y+1.62,floor+.13),unity=2.34,angle=99)
    # Coffered underside stops before the lower flight to the upper gallery.
    for i in range(6):
        y=16.051+i*3.399
        box(pa,"PassageSoffitFields","GalleryPaint",(side*11.258,y,5.884),
            (1.758,3.274,.077),bevel=.021)
        box(pa,"PassageSoffitCrossRails","GalleryWalnut",(side*11.256,y-1.636,5.829),
            (1.807,.123,.139),bevel=.021)
    for x in (10.412,12.076):
        box(pa,"PassageSoffitSideRails","GalleryWalnut",(side*x,24.52,5.841),
            (.104,20.224,.114),bevel=.020)
    staff_plaque(pa,"PassageUpperStairDirection"+str(side),"UPPER CIRCLE",side*12.032,
                33.572,5.293,1.639,outward=-side,yaw=math.pi/2, font_size=.139,height=.234)
    # A warmer pool on the turning tread helps locate the stairs from the rear.
    light("PassageStairFootLight",(side*11.89,33.31,5.476),97,(1,.82,.62),.83,6.5,
          target=(side*11.30,36.05,4.11),unity=2.52,angle=94)

# A programme display closes the sightline along the public annex without occupying the hall.
box(pa,"AnnexEndWainscot","GalleryWalnut",(22.300,4.102,.581),
    (.095,2.112,.871),bevel=.028)
for y in (3.638,4.56):
    box(pa,"AnnexEndWainscotInsets","WorkOak",(22.239,y,.587),(.064,.724,.609),bevel=.019)
box(pa,"AnnexEndWainscotBead","VaultMoulding",(22.233,4.106,1.041),
    (.079,2.106,.108),bevel=.017)
box(pa,"AnnexProgrammeCase","GalleryWalnut",(22.307,4.105,2.018),
    (.151,1.262,1.443),bevel=.045)
box(pa,"AnnexProgrammeMat","Enamel",(22.210,4.103,2.019),
    (.042,1.084,1.231),bevel=.018)
box(pa,"AnnexProgrammePaper","ScorePaper",(22.184,4.105,2.021),
    (.015,.870,1.038),bevel=.005)
tube(pa,"AnnexProgrammeInnerBead","Brass",[(22.187,3.579,1.418),
    (22.187,4.628,1.418),(22.187,4.628,2.618),(22.187,3.579,2.618),
    (22.187,3.579,1.418)],.016,8,frame=(1,0,0))
staff_plaque(pa,"AnnexProgrammeHeading","PROGRAMME",22.170,4.105,2.366,.837,
            outward=-1,yaw=math.pi/2,font_size=.094,height=.154)
for z,caption in ((2.143,"ACT I"),(1.951,"INTERVAL"),(1.759,"ACT II")):
    staff_plaque(pa,"AnnexProgramme"+caption.replace(" ",""),caption,22.158,4.102,z,.475,
                outward=-1,yaw=math.pi/2,font_size=.065,height=.113)
for y in (3.352,4.865):
    x=22.105
    box(pa,"AnnexEndWallLightMount","GalleryWalnut",(22.287,y,2.735),
        (.116,.147,.230),bevel=.024)
    tube(pa,"AnnexEndWallLightArm","Brass",[(22.231,y,2.698),(22.129,y,2.705),
         (x,y,2.769)],.029,8)
    lamp(pa,"AnnexEndWallLamp",(x,y,2.874),57,"AnnexEndWallLight",.21,4.3,.072)
light("AnnexProgrammeWash",(21.174,4.019,3.45),112,(1,.89,.74),.87,4.6,
      target=(22.184,4.106,2.015),unity=2.67,angle=83)
for x in (13.40,16.72,20.31):
    y=5.066 if x<17 else 3.187
    sign=-1 if y>4.0 else 1
    box(pa,"AnnexPassageRaisedPanel","GalleryWalnut",(x,y,.566),
        (1.149,.068,.563),bevel=.023)
    for z in (.326,.798):
        tube(pa,"AnnexPassagePanelBeads","PatinatedTrim",
             [(x-.452,y+sign*.039,z),(x+.452,y+sign*.039,z)],.013,8)


def finalize():
    for (area,part,finish),bm in meshes.items():
        if not len(bm.faces):
            bm.free()
            continue
        bmesh.ops.recalc_face_normals(bm,faces=list(bm.faces))
        if normal := plaque_normals.get((area,part,finish)):
            bmesh.ops.reverse_faces(bm,faces=[face for face in bm.faces if face.normal.dot(normal)<0])
            bm.normal_update()
        uv = bm.loops.layers.uv.verify()
        if bm not in authored_uvs:
            for f in bm.faces:
                major=max(range(3),key=lambda i: abs(f.normal[i]))
                u,v=[i for i in range(3) if i!=major]
                scale=(.37,.37)
                if finish in {"ServiceTiles","RoomStone"}:
                    scale=(.96,.96)
                elif finish=="RoomBarMarble":
                    scale=(.57,.47)
                elif finish=="SalonWallpaper":
                    scale=(.42,.42)
                elif finish=="SalonSide":
                    scale=(.84,.76)
                elif finish in green_salon.UPHOLSTERY:
                    scale=(1.15,1.15)
                elif finish in {"Damask","Green","Carpet"}:
                    scale=(.81,.81)
                elif finish=="Wood":
                    scale=(1.27,.34) if major!=2 else (1.4,.25)
                elif finish=="TicketPageBlock":
                    scale=(.94,11.2) if major!=2 else (.82,.82)
                elif finish in {"GalleryWalnut","BoxInteriorWalnut"}:
                    scale=(.72,.43) if major!=2 else (.84,.35)
                elif finish in {"StageWood","SceneryPine"}:
                    scale=(.37,.92)
                elif finish=="BackstageOak":
                    scale=(.38,.83)
                elif finish=="Parquet":
                    scale=(.49,.68)
                elif finish=="Marble":
                    scale=(.89,.27)
                elif finish in {"LandingPlaster","LandingLimestone","LandingGilt"}:
                    scale=(1.18,1.18)
                elif finish in {"StageGilding","StageValance"}:
                    scale=(2.05,1.18)
                for loop in f.loops:
                    co=loop.vert.co
                    # Vertical image panels need a dedicated plane projection.
                    fixed_uv=uv_assignment.get(loop.vert)
                    if fixed_uv is not None:
                        raw=fixed_uv
                        if (finish=="Fresco" and major!=2) or (finish in {"Sky","ScenicGlass","MirrorGlass","VanityMirrorPane"} and major!=1) or (finish=="Painting" and major!=0):
                            raw=(co[u]*.5,co[v]*.5)
                    elif finish in {"TicketCabinetWalnut","TicketCabinetBacking"}:
                        vertical="Stile" in part or finish=="TicketCabinetBacking"
                        if major==0:
                            raw=(co.y*2.35,co.z*1.53)
                        elif vertical and major==1:
                            raw=(co.x*1.05,co.z*.70)
                        else:
                            raw=(co[v]*1.88,co.x*.63)
                    elif finish=="SalonCeilingPlaster" and major==2:
                        raw=((co.x-10.59)/(15.341-10.59), (co.y-7.077)/(11.887-7.077))
                    else:
                        raw=(co[u]*scale[0],co[v]*scale[1])
                    loop[uv].uv=raw
        landing = (area==ga and part!="MezzPortalRunner"
                   and part.startswith(("Mezz","Niche","WallNiche","StairNewel",
                                        "ColumnFloorCollar","LandingSconce","LandingSkirting"))
                   or area==fo and "Landing" in part)
        for side in ((-1,1) if landing else (0,)):
            section = bm
            label = ""
            if landing:
                # Landing pieces are disjoint and mirrored across the central foyer.
                section = bm.copy()
                bmesh.ops.delete(section,geom=[v for v in section.verts if side*v.co.x<0],context="VERTS")
                if not section.faces:
                    section.free()
                    continue
                label = "LandingEast_" if side>0 else "LandingWest_"
            name = f"{'COL' if area==ph else 'SM'}_{area.name[:2]}_{label}{part}_{finish}"
            data = bpy.data.meshes.new(name)
            section.to_mesh(data)
            if landing:
                section.free()
            data.validate()
            data.update()
            slots = material_slots.get(bm,[finish])
            for material in slots:
                data.materials.append(mats[material])
            data.calc_loop_triangles()
            if len(slots) > 1 or slots[0] != finish:
                counts = [0]*len(slots)
                for triangle in data.loop_triangles:
                    counts[triangle.material_index] += 1
                render_material_slots.append({"renderer":name,"slots":[mats[key].name for key in slots],
                                              "triangles":counts})
            ob = bpy.data.objects.new(name,data)
            area.objects.link(ob)
        bm.free()


def camera(name,p,t,lens=24):
    data=bpy.data.cameras.new(name)
    data.lens=lens
    data.clip_end=120
    obj=bpy.data.objects.new(name,data)
    look.objects.link(obj)
    obj.location=p
    obj.rotation_euler=(Vector(t)-obj.location).to_track_quat("-Z","Y").to_euler()
    return obj

for fixture in backstage_lighting.work_lights():
    light(fixture["name"],fixture["position"],fixture["intensity"]*52,
          fixture["color"],.42,fixture["range"],target=fixture["target"],
          unity=fixture["intensity"],angle=fixture["angle"])


finalize()
# Camera position and targets are kept with the editable scene.
cameras=[
    camera("Foyer",(0,.73,1.68),(0,13.55,4.29),19),
    camera("GrandStair",(-5.70,3.76,1.64),(-7.15,12.0,5.12),20),
    camera("Fresco",(0,5.14,3.41),(0,7.12,10.2),24),
    camera("Auditorium",(0,17.75,1.65),(0,39.93,5.05),19),
    camera("Circle",(5.24,19.26,4.60),(0,40.89,5.68),19),
    camera("PrivateBox",(9.16,32.07,4.81),(-4.67,40.69,4.96),23),
    camera("Stage",(0,38.83,1.77),(0,48.70,3.82),23),
    camera("GreenSalon",(10.91,9.38,1.53),(14.91,9.45,1.69),23),
]
world=bpy.data.worlds.new("Opera house late evening")
scene.world=world
background=next(n for n in world.node_tree.nodes if n.type=="BACKGROUND")
background.inputs[0].default_value=(.25,.30,.42,1)
background.inputs[1].default_value=.21
scene.camera=cameras[0]
scene.render.engine="CYCLES"
scene.cycles.samples=24
scene.cycles.use_denoising=True
scene.render.resolution_x=1280
scene.render.resolution_y=720
scene.render.image_settings.file_format="PNG"
scene.view_settings.view_transform="AgX"
scene.render.resolution_percentage=100
scene.render.threads_mode="FIXED"
scene.render.threads=6
ph.hide_render=True
ph.hide_viewport=True
visible=[o for area in zones for o in area.objects]
collision=list(ph.objects)


def export(name, objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active=objects[0]
    path=OUT/(name+".fbx")
    res=bpy.ops.export_scene.fbx(filepath=str(path),use_selection=True,object_types={"MESH"},
       apply_unit_scale=True,apply_scale_options="FBX_SCALE_ALL",bake_space_transform=True,
       axis_forward="-Z",axis_up="Y",use_triangles=True,add_leaf_bones=False,mesh_smooth_type="FACE")
    assert res=={"FINISHED"} and path.stat().st_size>0


final_details.light_profile(point_lights,bpy.data.lights)
bpy.ops.wm.save_as_mainfile(filepath=str(OUT/"C7_OperaReference.blend"))
landing = [o for o in visible if o.name.split("_")[2] in {"LandingEast","LandingWest"}]
stage_receivers = ("MainCurtain","ValanceScallops","ValanceFoldLining","BowedStageDeck",
                   "Proscenium","MoonBackdrop","SceneryPillars","ScenicPedestals","SceneryCapitals",
                   "ScenicColumnCollars","ScenicFrame")
stage_look = [o for o in st.objects if o.name.split("_")[2].startswith(stage_receivers)]
separate = set(landing+stage_look)
export("C7_OperaReference",[o for o in visible if o not in separate])
export("C7_OperaReference_Landings",landing)
export("C7_OperaReference_StageLook",stage_look)
ph.hide_viewport=False
bpy.context.view_layer.update()
export("C7_OperaReference_Collision",collision)
ph.hide_viewport=True
stats={"mesh_objects":len(visible),"collision_meshes":len(collision),
       "triangles":sum(len(o.data.loop_triangles) for o in visible),
       "landing_meshes":len(landing),"stage_look_meshes":len(stage_look),
       "landing_triangles":sum(len(o.data.loop_triangles) for o in landing),
       "collision_triangles":sum(len(o.data.loop_triangles) for o in collision),
       "bounds":[[round(min(v.co[i] for o in visible for v in o.data.vertices),3),
                  round(max(v.co[i] for o in visible for v in o.data.vertices),3)] for i in range(3)]}
(OUT/"Stats.json").write_text(json.dumps(stats,indent=2)+"\n")
data={"materials":[{"name":"M_C7R_"+key,"color":v[0],"metallic":v[1],"smoothness":1-v[2],
                    "baseMap":("T_Opera_"+v[3]+".png") if v[3] and (TEX/("T_Opera_"+v[3]+".png")).is_file() else "",
                    "normalMap":f"T_Opera_{key}_N.png" if key in normal_strength else "",
                    "maskMap":f"T_Opera_{key}_Mask.png" if key in normal_strength else "",
                    "emissionMap":f"T_Opera_{emission_textures[key]}.png"
                        if key in emission_textures and (TEX/f"T_Opera_{emission_textures[key]}.png").is_file() else "",
                    "normalStrength":normal_strength.get(key,0),"emission":v[4]} for key,v in palette.items()],
      "meshMaterials":render_material_slots,
      "lights":point_lights,
      "stallCenterSteps":opera_rake.core_steps(0),
      "stallSideSteps":opera_rake.SIDE_STEPS,
      "stallRowHeights":[opera_rake.row_height(row) for row in range(opera_rake.ROW_COUNT)],
      "upperBoxSeats":upper_box_aims,
      "privateBoxes":private_boxes,
      "galleryStairCenter":box_samples.GALLERY_STAIR_CENTER,
      "boxRearJoints":box_back_joints,
      "foyerStair":[{"x":p.x,"y":p.z,"z":p.y} for p in foyer_stair]}
(OUT/"SceneData.json").write_text(json.dumps(data,indent=2)+"\n")
print("OPERA_REFERENCE_STATS",stats,flush=True)
