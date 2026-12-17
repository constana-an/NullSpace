"""从冻结的歌剧院参考场景生成 Opera_v1 房间、图集和清单。"""
import argparse
import fnmatch
import importlib
import json
import math
import os
import re
import sys
import tempfile
import time
from pathlib import Path

import bpy
import numpy as np
from mathutils import Vector

sys.path.insert(0, str(Path(__file__).resolve().parent))

from geometry import Mesh, WALLS, openings, xyz
from interiors import finish, holes_for, wall_shell
from ohash import ROOT, SCENE_DATA, SOURCE, TEXTURES, config_path, read
from uv_atlas import unwrap

TEXT = re.compile(r"lettering|text|numbers|scoreleaves|sign|plaque|print|caption", re.I)


def srgb(color):
    channels = [int(color.lstrip("#")[i:i+2], 16) / 255 for i in (0,2,4)]
    return tuple(c/12.92 if c <= .04045 else ((c+.055)/1.055)**2.4 for c in channels)


def select(*objects):
    bpy.ops.object.select_all(action="DESELECT")
    for obj in objects:
        obj.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]


def principled(material):
    return next(n for n in material.node_tree.nodes if n.type == "BSDF_PRINCIPLED")


class Materials:
    def __init__(self, config):
        self.records = {item["name"]: item for item in read(ROOT / SCENE_DATA)["materials"]}
        self.overrides = config.get("materials", {})
        self.made = {}

    def get(self, slot):
        if not slot.startswith("M_C7R_"):
            slot = "M_C7R_" + slot
        if slot in self.made:
            return self.made[slot]
        source = self.overrides.get(slot, {}).get("source", slot)
        if source not in self.records:
            raise ValueError(f"参考材质未登记：{slot}")
        m = self.made[slot] = bpy.data.materials.new(slot)
        p = principled(m)
        rec = self.record(m)
        tree = m.node_tree
        tint = (*srgb(rec["tint"]),1)
        m.diffuse_color = tint
        p.inputs["Base Color"].default_value = tint
        p.inputs["Metallic"].default_value = rec["metallic"]
        p.inputs["Roughness"].default_value = 1 - rec["smoothness"]
        uv = tree.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "UV0"
        p.inputs["Sheen Weight"].default_value = .24 if "Velvet" in slot or "Damask" in slot else 0
        for key in ("baseMap","normalMap","maskMap"):
            if not rec[key]:
                continue
            img = bpy.data.images.load(str(ROOT / "Assets" / rec[key]),check_existing=True)
            img.colorspace_settings.name = "sRGB" if key == "baseMap" else "Non-Color"
            img.alpha_mode = "CHANNEL_PACKED"
            tex = tree.nodes.new("ShaderNodeTexImage")
            tex.image = img
            tree.links.new(uv.outputs["UV"],tex.inputs["Vector"])
            if key == "baseMap":
                mix = tree.nodes.new("ShaderNodeMixRGB")
                mix.blend_type = "MULTIPLY"
                mix.inputs[0].default_value = 1
                mix.inputs[1].default_value = tint
                tree.links.new(tex.outputs["Color"],mix.inputs[2])
                tree.links.new(mix.outputs[0],p.inputs["Base Color"])
            elif key == "normalMap":
                n = tree.nodes.new("ShaderNodeNormalMap")
                n.uv_map = "UV0"
                n.inputs["Strength"].default_value = self.overrides.get(slot, {}).get(
                    "normalStrength", self.records[source]["normalStrength"])
                tree.links.new(tex.outputs["Color"],n.inputs["Color"])
                tree.links.new(n.outputs["Normal"],p.inputs["Normal"])
            else:
                red = tree.nodes.new("ShaderNodeSeparateColor")
                tree.links.new(tex.outputs["Color"],red.inputs[0])
                metal = tree.nodes.new("ShaderNodeMath")
                metal.operation = "MULTIPLY"
                metal.inputs[1].default_value = rec["metallic"]
                tree.links.new(red.outputs[0],metal.inputs[0])
                tree.links.new(metal.outputs[0],p.inputs["Metallic"])
                smooth = tree.nodes.new("ShaderNodeMath")
                smooth.operation = "MULTIPLY"
                smooth.inputs[1].default_value = rec["smoothness"]
                tree.links.new(tex.outputs["Alpha"],smooth.inputs[0])
                invert = tree.nodes.new("ShaderNodeMath")
                invert.operation = "SUBTRACT"
                invert.inputs[0].default_value = 1
                tree.links.new(smooth.outputs[0],invert.inputs[1])
                tree.links.new(invert.outputs[0],p.inputs["Roughness"])
        return m

    def record(self, material):
        slot = material.name
        override = self.overrides.get(slot, {})
        src = self.records[override.get("source", slot)]
        rec = {key: f"{TEXTURES.removeprefix('Assets/')}/{src[key]}" if src[key] else ""
               for key in ("baseMap","normalMap","maskMap")}
        rec.update(slot=slot,smoothness=src["smoothness"],metallic=src["metallic"],tint="#" + src["color"])
        return rec | {key: override[key] for key in rec if key in override}


def matching(objects, pattern):
    return (obj for obj in objects if obj.type == "MESH" and not TEXT.search(obj.name)
            and fnmatch.fnmatchcase(obj.name,pattern))


def room_bounds(room, margin):
    h = xyz(room["size"]) / 2
    return (Vector((-h.x-margin,-h.y-margin,-margin)),
            Vector((h.x+margin,h.y+margin,2*h.z+margin)))


def hole_boxes(room):
    half = xyz(room["size"]) / 2
    for wall, (axis, sign) in WALLS.items():
        for a,b,c,d in holes_for(room,wall,trim=True):
            low = Vector((0,0,c))
            high = Vector((0,0,d))
            low[1-axis], high[1-axis] = a,b
            low[axis], high[axis] = sorted((sign*(half[axis]-.32),sign*(half[axis]+.30)))
            yield low, high


def reference_meshes(buffer, objects, entries, origin, bounds, holes=()):
    for spec in entries:
        translation = Vector(spec.get("shift",(0,0,0))) - origin
        cut = spec.get("bounds")
        if cut:
            cut = tuple(Vector(p) - origin for p in cut)
            if bounds:
                cut = tuple(Vector(f(p,q) for p,q in zip(a,b)) for f,a,b in zip((max,min),bounds,cut))
        else:
            cut = bounds
        found = list(matching(objects,spec["objects"]))
        if not found:
            raise ValueError(f"参考地图无匹配对象：{spec['objects']}")
        omit_planes = [(axis, value+translation[axis]) for axis, value in spec.get("omitPlanes", [])]
        for obj in found:
            buffer.reference(obj,translation,cut,holes=holes,substitute=spec.get("material"),
                             omit_planes=omit_planes,preserve_islands=spec.get("preserveIslands",False))


def sconces(sources, config, placements, shell, glow):
    parts = list(matching(sources,config["sourceSconces"]))
    if not parts:
        raise ValueError("找不到参考壁灯")
    pivot = Vector((-5.68,13.783,4.56))
    for wall, anchor in placements:
        axis, sign = WALLS[wall]
        spin = math.atan2(-sign if axis == 0 else 0, sign if axis == 1 else 0)
        sin, cos = math.sin(spin),math.cos(spin)
        def place(p):
            x,y,z = p
            return Vector(anchor)+Vector((x*cos-y*sin,x*sin+y*cos,z))
        for part in parts:
            (glow if "Mantle" in part.name else shell).reference(part,-pivot,transform=place)


def doorway_context(room, config, buffer):
    """门后相邻空间的反弹面。随房间烘焙，出口不另外塞一层门板。"""
    half = xyz(room["size"])/2
    for wall, (axis, sign) in WALLS.items():
        for a,b,c,d,frame,kind in openings(room,wall):
            if kind == "windows" and wall not in config.get("partitionContext",[]):
                continue
            tangent = 1-axis
            mid = (a+b)/2
            depth = 2.63 if kind == "doors" else 2.03
            # 反弹面的盒子沿深度各加宽 0.05 m。近端退进墙内，避免顶面露成门楣上的横条。
            room_edge = half[axis]+.075
            def box(across,away,z,w,thick,h,mat):
                center,size = Vector((0,0,z)),Vector((0,0,h))
                center[axis],center[tangent] = sign*(room_edge+away),mid+across
                size[axis],size[tangent] = thick,w
                buffer.box(center,size,mat,uv_scale=1.1)
            width = b-a+.64
            box(0,depth/2,c-.049,width,depth+.10,.095,"Parquet")
            box(0,depth/2,d+.63,width,depth+.10,.17,"BoxInteriorPlaster")
            dado = c+.72
            soffit = d+.545
            box(0,depth,c+.36,width,.14,.72,"BoxInteriorWalnut")
            box(0,depth,(dado+soffit)/2,width,.14,soffit-dado,"LandingLimestone")
            box(0,depth-.087,dado+.009,width,.039,.065,"BoxFasciaGilt")
            for side in (-1,1):
                box(side*width/2,depth/2,(c+d)/2+.2,.14,depth,d-c+.4,"GalleryWalnut")


def atlas(shell, settings):
    scene = bpy.context.scene
    data = shell.data
    # 图集宽高按内容定（各不超过 maxSide，Unity 导入上限 8192）；旧的 resolution / maxResolution 不再决定尺寸。
    settings["atlas"] = unwrap(data,settings["margin"],settings["texelsPerMetre"],settings.get("maxSide",8192))[:2]
    scene.render.engine = "CYCLES"
    scene.cycles.device = "CPU"
    scene.cycles.samples = settings["samples"]
    scene.cycles.use_denoising = False
    scene.cycles.use_adaptive_sampling = False
    scene.cycles.sample_clamp_indirect = 8.0
    scene.cycles.max_bounces = 6
    scene.cycles.diffuse_bounces = 5
    scene.cycles.glossy_bounces = 2
    scene.world = bpy.data.worlds.new("Opera 环境")
    bg = next(n for n in scene.world.node_tree.nodes if n.type == "BACKGROUND")
    bg.inputs[0].default_value = (.27,.33,.43,1)
    bg.inputs[1].default_value = settings.get("worldStrength", .13)
    if settings.get("device","CPU") == "METAL":
        use_metal(scene)
    scene.view_settings.view_transform = "AgX"
    scene.view_settings.look = "None"
    return data.uv_layers["LightUV"]


def use_metal(scene):
    prefs = bpy.context.preferences.addons["cycles"].preferences
    if sys.platform != "darwin":
        return
    prefs.compute_device_type = "METAL"
    prefs.refresh_devices()
    for device in prefs.devices:
        device.use = device.type == "METAL"
    if any(device.use for device in prefs.devices):
        scene.cycles.device = "GPU"


def add_light(spec):
    scene = bpy.context.scene
    light = bpy.data.lights.new(spec["name"],spec.get("kind","point").upper())
    obj = bpy.data.objects.new(spec["name"],light)
    scene.collection.objects.link(obj)
    x, y, z = spec["position"]
    obj.location = (x, z, y)
    light.color = srgb(spec["color"])
    light.energy = spec["watts"]
    light.specular_factor = spec.get("specular",1.0)
    radius = spec.get("radius",.16)
    if light.type == "AREA":
        light.shape = "DISK"
        light.size = radius * 2
    else:
        light.shadow_soft_size = radius
    if light.type in {"AREA","SPOT"}:
        x,y,z = spec["target"]
        obj.rotation_euler = (Vector((x,z,y))-obj.location).to_track_quat("-Z","Y").to_euler()
    if light.type == "SPOT":
        light.spot_size = math.radians(spec.get("angle",80))
        light.spot_blend = spec.get("blend", .7)
    return obj


def denoise_atlas(raw, target):
    """在线性 HDR 图集上去噪。独立合成场景保留烘焙场景的灯和相机设置。"""
    img = bpy.data.images.load(str(raw),check_existing=False)
    scene = bpy.data.scenes.new("图集去噪")
    camera_data = bpy.data.cameras.new("图集相机")
    camera = bpy.data.objects.new("图集相机",camera_data)
    scene.collection.objects.link(camera)
    scene.camera = camera
    nodes = bpy.data.node_groups.new("Light 图集去噪","CompositorNodeTree")
    scene.compositing_node_group = nodes
    nodes.interface.new_socket(name="Image",in_out="OUTPUT",socket_type="NodeSocketColor")
    source = nodes.nodes.new("CompositorNodeImage")
    source.image = img
    denoise = nodes.nodes.new("CompositorNodeDenoise")
    output = nodes.nodes.new("NodeGroupOutput")
    nodes.links.new(source.outputs["Image"],denoise.inputs["Image"])
    nodes.links.new(denoise.outputs["Image"],output.inputs[0])
    scene.render.engine = "BLENDER_WORKBENCH"
    scene.render.resolution_x,scene.render.resolution_y = img.size
    scene.render.resolution_percentage = 100
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.image_settings.color_depth = "16"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.exr_codec = "ZIP"
    scene.render.filepath = str(target)
    try:
        if bpy.ops.render.render(scene=scene.name,write_still=True)!={"FINISHED"}:
            raise RuntimeError("Light 图集去噪未完成")
    finally:
        bpy.data.scenes.remove(scene)
        bpy.data.node_groups.remove(nodes)
        bpy.data.objects.remove(camera,do_unlink=True)
        bpy.data.cameras.remove(camera_data)
        bpy.data.images.remove(img)


def bake(shell, environment, settings, path):
    scene = bpy.context.scene
    width,height = settings["atlas"]
    image = bpy.data.images.new("Light",width,height,alpha=False,float_buffer=True)
    image.colorspace_settings.name = "Non-Color"
    original = list(shell.data.materials)
    swapped = {}
    for obj in (shell, *environment):
        for i, mat in enumerate(obj.data.materials):
            if mat not in swapped:
                copy = mat.copy()
                p = principled(copy)
                tree = copy.node_tree
                diffuse = tree.nodes.new("ShaderNodeBsdfDiffuse")
                for link in p.inputs["Base Color"].links:
                    tree.links.new(link.from_socket,diffuse.inputs["Color"])
                diffuse.inputs["Color"].default_value = p.inputs["Base Color"].default_value
                output = next(n for n in tree.nodes if n.type == "OUTPUT_MATERIAL")
                tree.links.new(diffuse.outputs[0],output.inputs["Surface"])
                target = tree.nodes.new("ShaderNodeTexImage")
                target.image = image
                tree.nodes.active = target
                swapped[mat] = copy
            obj.data.materials[i] = swapped[mat]
    shell.data.uv_layers["LightUV"].active_render = True
    select(shell)
    bpy.context.view_layer.update()
    bk = scene.render.bake
    bk.target = "IMAGE_TEXTURES"
    bk.use_clear = True
    bk.use_selected_to_active = False
    bk.use_pass_direct = True
    bk.use_pass_indirect = True
    bk.use_pass_color = False
    bk.margin_type = "EXTEND"
    bk.margin = settings["margin"]
    if bpy.ops.object.bake(type="DIFFUSE",uv_layer="LightUV") != {"FINISHED"}:
        raise RuntimeError("Cycles 烘焙未完成")
    pixels = np.empty(len(image.pixels),dtype=np.float32)
    image.pixels.foreach_get(pixels)
    finite = np.isfinite(pixels)
    if not finite.all():
        # Cycles 穿过薄几何时可能给少量未定义采样。只补这些采样，保留有效像素。
        rgba = pixels.reshape(height,width,4)
        bad = ~finite.reshape(height,width,4).all(axis=2)
        bad_count = int(bad.sum())
        if bad_count > width*height*.002:
            raise ValueError(f"图集有 {bad_count} 个非有限像素")
        y,x = np.nonzero(bad)
        padded = np.pad(rgba,((1,1),(1,1),(0,0)),mode="edge")
        nearby = np.stack([padded[y+dy,x+dx] for dx,dy in ((0,1),(2,1),(1,0),(1,2))])
        nearby[~np.isfinite(nearby)] = np.nan
        rgba[y,x] = np.nan_to_num(np.nanmedian(nearby,axis=0))
        image.pixels.foreach_set(pixels)
        image.update()
        print(f"BAKE 非有限像素已补：{bad_count}",flush=True)
    if pixels.reshape(-1,4)[:,:3].max() <= 0:
        raise ValueError(f"图集为空，采样范围 {pixels.min():.5f}..{pixels.max():.5f}")
    shell.data.uv_layers["UV0"].active_render = True
    raw = path.with_name("RawLight.exr")
    image.filepath_raw = str(raw)
    scene.render.image_settings.file_format = "OPEN_EXR"
    scene.render.image_settings.color_depth = "16"
    scene.render.image_settings.color_mode = "RGB"
    scene.render.image_settings.exr_codec = "ZIP"
    image.save_render(str(raw),scene=scene)
    denoise_atlas(raw,path)
    for i, mat in enumerate(original):
        shell.data.materials[i] = mat
    for obj in environment:
        for i, mat in enumerate(obj.data.materials):
            obj.data.materials[i] = next(src for src, copy in swapped.items() if mat == copy)
    return image


def bake_preview(obj, image, exposure):
    for i, old in enumerate(obj.data.materials):
        mat = old.copy()
        obj.data.materials[i] = mat
        tree = mat.node_tree
        p = principled(mat)
        uv = tree.nodes.new("ShaderNodeUVMap")
        uv.uv_map = "LightUV"
        tex = tree.nodes.new("ShaderNodeTexImage")
        tex.image = image
        tex.extension = "EXTEND"
        tree.links.new(uv.outputs["UV"],tex.inputs["Vector"])
        multiply = tree.nodes.new("ShaderNodeMixRGB")
        multiply.blend_type = "MULTIPLY"
        multiply.inputs[0].default_value = 1
        multiply.inputs[1].default_value = p.inputs["Base Color"].default_value
        for link in p.inputs["Base Color"].links:
            tree.links.new(link.from_socket,multiply.inputs[1])
        tree.links.new(tex.outputs["Color"],multiply.inputs[2])
        emission = tree.nodes.new("ShaderNodeEmission")
        # 图集只供相机取样，避免把每张贴了图集的面又当成发光体参与间接光。
        mat.cycles.emission_sampling = "NONE"
        rays = tree.nodes.new("ShaderNodeLightPath")
        gain = tree.nodes.new("ShaderNodeMath")
        gain.operation = "MULTIPLY"
        gain.inputs[1].default_value = exposure
        tree.links.new(rays.outputs["Is Camera Ray"],gain.inputs[0])
        tree.links.new(gain.outputs[0],emission.inputs["Strength"])
        tree.links.new(multiply.outputs[0],emission.inputs["Color"])
        # 图集提供漫反射；实际灯光只在粗糙的镜面闭合项上出高光。
        gloss = tree.nodes.new("ShaderNodeBsdfGlossy")
        reflectance = tree.nodes.new("ShaderNodeMixRGB")
        reflectance.inputs[0].default_value = p.inputs["Metallic"].default_value
        reflectance.inputs[1].default_value = (.04,.04,.04,1)
        reflectance.inputs[2].default_value = p.inputs["Base Color"].default_value
        for link in p.inputs["Metallic"].links:
            tree.links.new(link.from_socket, reflectance.inputs[0])
        for link in p.inputs["Base Color"].links:
            tree.links.new(link.from_socket, reflectance.inputs[2])
        occlusion = tree.nodes.new("ShaderNodeMath")
        occlusion.operation = "MULTIPLY"
        occlusion.use_clamp = True
        occlusion.inputs[1].default_value = 1 / .6
        tree.links.new(tex.outputs["Color"], occlusion.inputs[0])
        reflection = tree.nodes.new("ShaderNodeMixRGB")
        reflection.inputs[1].default_value = (0,0,0,1)
        tree.links.new(occlusion.outputs[0], reflection.inputs[0])
        tree.links.new(reflectance.outputs[0], reflection.inputs[2])
        tree.links.new(reflection.outputs[0], gloss.inputs["Color"])
        gloss.inputs["Roughness"].default_value = p.inputs["Roughness"].default_value
        for name in ("Normal","Roughness"):
            for link in p.inputs[name].links:
                tree.links.new(link.from_socket,gloss.inputs[name])
        add = tree.nodes.new("ShaderNodeAddShader")
        tree.links.new(emission.outputs[0],add.inputs[0])
        tree.links.new(gloss.outputs[0],add.inputs[1])
        tree.links.new(add.outputs[0],next(n for n in tree.nodes if n.type=="OUTPUT_MATERIAL").inputs["Surface"])


def render_shots(shell,image,room,settings,exposure,output,draft,exposure_tests=()):
    scene = bpy.context.scene
    if os.environ.get("OPERA_PREVIEW_DEVICE") == "METAL":
        use_metal(scene)
    shot_data = read(ROOT / "Tools/ArtShots/c7_m1.json")
    output.mkdir(parents=True,exist_ok=True)
    bake_preview(shell,image,exposure)
    camera = bpy.data.objects.new("M1 相机",bpy.data.cameras.new("M1 相机"))
    scene.collection.objects.link(camera)
    scene.camera = camera
    camera.data.sensor_fit = "HORIZONTAL"
    camera.data.angle = 2*math.atan(math.tan(math.radians(60)/2)*shot_data["width"]/shot_data["height"])
    camera.data.clip_start = .025
    camera.data.clip_end = 85
    scene.render.resolution_x = shot_data["width"]
    scene.render.resolution_y = shot_data["height"]
    scene.render.resolution_percentage = 40 if draft else 100
    scene.render.image_settings.file_format = "PNG"
    scene.render.image_settings.color_depth = "8"
    scene.cycles.samples = 12 if draft else settings.get("previewSamples",32)
    scene.cycles.use_denoising = True
    scene.cycles.use_adaptive_sampling = True
    scene.cycles.adaptive_threshold = .025
    scene.cycles.adaptive_min_samples = 4
    scene.cycles.max_bounces = 3
    scene.cycles.diffuse_bounces = 2
    scene.cycles.glossy_bounces = 1
    for shot in shot_data["shots"]:
        if shot["room"] != room["roomId"]:
            continue
        camera.location = xyz(shot["eye"])
        yaw,pitch = (math.radians(shot[k]) for k in ("yaw","pitch"))
        direction = Vector((math.sin(yaw)*math.cos(pitch),math.cos(yaw)*math.cos(pitch),math.sin(pitch)))
        camera.rotation_euler = direction.to_track_quat("-Z","Y").to_euler()
        bpy.ops.render.render()
        for ev in (exposure_tests or [0]):
            scene.view_settings.exposure = ev  # EV 只用于看样，EXR 保留原始入射光。
            suffix = f"_ev{ev:+.2f}" if exposure_tests else ""
            path = output / f'{shot["name"]}{suffix}.png'
            bpy.data.images["Render Result"].save_render(str(path), scene=scene)


def marker(name, position, materials):
    mesh = Mesh()
    mesh.box(position,(.02,.02,.02),"Black")
    obj = mesh.build(name,materials.get)
    uv = obj.data.uv_layers[0]
    for i, face in enumerate(obj.data.polygons):
        x,y = (i%4)*.25,(i//4)*.25
        for loop, st in zip(face.loop_indices,((x+.02,y+.02),(x+.23,y+.02),(x+.02,y+.23))):
            uv.uv[loop].vector = st
    return obj


def tri_count(obj):
    obj.data.calc_loop_triangles()
    return len(obj.data.loop_triangles)


def run(args):
    start = time.monotonic()
    level = read(args.level)
    room = next(r for r in level["rooms"] if r["roomId"] == args.room)
    config = read(config_path(args.room))
    settings = config["bake"].copy()
    work = ROOT / "Tools/Blender/ch7/opera/.work"
    if args.draft:
        settings.update(maxSide=1024,samples=8,margin=2)
    bpy.ops.wm.open_mainfile(filepath=str(SOURCE),load_ui=False)
    scene = bpy.context.scene
    sources = list(scene.objects)
    origin = xyz(room["position"])
    shell_buf, glow_buf, vista_buf, environment_buf = Mesh(), Mesh(), Mesh(), Mesh()
    obscured_buf = Mesh()
    bounds = room_bounds(room,room.get("wallThickness",.25))
    lamp_places = finish(shell_buf,glow_buf,room,config)
    if lamp_places:
        sconces(sources,config,lamp_places,shell_buf,glow_buf)
    if config.get("doorwayContext"):
        doorway_context(room,config,environment_buf)
    if config.get("contextRoom"):
        neighbor = config["contextRoom"]["layout"]
        walls = config["contextRoom"]["walls"]
        local = Mesh()
        for wall in walls:
            wall_shell(local,neighbor,wall,0,config["contextRoom"]["wallpaper"])
        shift = xyz(neighbor["position"])-origin
        for v in local.verts:
            v += shift
        environment_buf.append(local.verts,local.faces,local.uvs,local.materials,local.smooth)
        environment_buf.groups[-len(local.groups):] = local.groups
    reference_meshes(shell_buf,sources,config.get("shellSource",[]),origin,bounds,list(hole_boxes(room)))
    reference_meshes(vista_buf,sources,config.get("vista",[]),origin,None)
    for spec in config.get("context", []):
        buffer = obscured_buf if spec.get("coveredByVista") else environment_buf
        reference_meshes(buffer,sources,[spec],origin,None,[bounds])
    # 房间专属模块：rooms/<id>.json 的 "sets": ["m2_stalls", …] → sets/<name>.py 的 build(...)。
    # 模块文件由 ohash 自动计入本房间的指纹；公共脚本不因单间房的造型而改动。
    buffers = dict(shell=shell_buf, glow=glow_buf, vista=vista_buf,
                   environment=environment_buf, obscured=obscured_buf)
    for name in config.get("sets", []):
        importlib.import_module(f"sets.{name}").build(buffers, room, config, origin, sources)
    for obj in sources:
        bpy.data.objects.remove(obj,do_unlink=True)
    # 原材质图保持在只读源文件里，编译件按 SceneData 重建可复用的贴图槽。
    for mat in list(bpy.data.materials):
        bpy.data.materials.remove(mat)
    bpy.data.orphans_purge(do_recursive=True)
    materials = Materials(config)
    shell = shell_buf.build("Shell",materials.get)
    glow = glow_buf.build("Emissive",materials.get) if glow_buf.faces else None
    vista = vista_buf.build("Vista",materials.get) if vista_buf.faces else None
    exterior = environment_buf.build("BakeContext",materials.get) if environment_buf.faces else None
    obscured = obscured_buf.build("BakeContextBehindVista",materials.get) if obscured_buf.faces else None
    scene.render.film_transparent = False
    uv1 = atlas(shell,settings)
    values = np.empty(len(uv1.uv)*2,np.float32)
    uv1.uv.foreach_get("vector", values)
    print(f"UV {args.room} {uv1.name} {len(values)//2} loops {values.min():.5f}..{values.max():.5f}",flush=True)
    if args.pack_only:
        width,height = settings["atlas"]
        print(f"PACK {args.room} {width}x{height} {time.monotonic()-start:.1f}s",flush=True)
        return
    lights = [add_light(spec) for spec in (config.get("lights",[])+config.get("contextLights",[]))]
    if glow:
        glow.hide_render = True
    if vista:
        vista.hide_render = True
    exposure = config.get("exposure",1.0)
    out = work / args.room if args.draft else ROOT / "Assets/_Project/Art/CompiledOpera" / level["levelId"] / args.room
    out.mkdir(parents=True,exist_ok=True)
    with tempfile.TemporaryDirectory(prefix=".build-",dir=out.parent) as staging:
        staging = Path(staging)
        bake(shell,[obj for obj in (exterior, obscured) if obj],settings,staging / "Light.exr")
        markers = [marker("Axis_X",(1,0,.5),materials),marker("Axis_Z",(0,1,.5),materials)]
        exported = [shell, *[obj for obj in (glow,vista) if obj], *markers]
        select(*exported)
        bpy.ops.export_scene.fbx(filepath=str(staging / "Room.fbx"),use_selection=True,object_types={"MESH"},
                                 axis_forward="-Z",axis_up="Y",apply_scale_options="FBX_SCALE_UNITS",
                                 bake_space_transform=True,mesh_smooth_type="FACE",use_tspace=True,
                                 path_mode="RELATIVE",use_custom_props=False)
        tris = sum(tri_count(obj) for obj in exported)
        cap = 600000 if args.room in {"Room_FOYER","Room_STALLS","Room_STAGE"} else 250000
        if tris > cap:
            raise ValueError(f"{args.room} {tris} 三角面超出 {cap}")
        slots = {mat.name:mat for obj in exported for mat in obj.data.materials}
        width,height = settings["atlas"]
        uv1 = shell.data.uv_layers["LightUV"]
        uv_area = 0
        for tri in shell.data.loop_triangles:
            a,b,c = [uv1.uv[i].vector for i in tri.loops]
            uv_area += abs((b-a).cross(c-a))/2
        density = math.sqrt(width*height*uv_area/sum(p.area for p in shell.data.polygons))
        print(f"DENSITY {args.room} {density:.2f} texels/m (target {settings['texelsPerMetre']})",flush=True)
        manifest = dict(hash=args.hash,room=args.room,tris=tris,
                        texelsPerMetre=round(density,1),exposure=exposure,
                        materials=[materials.record(mat) for _,mat in sorted(slots.items())],
                        hide=["Fixture_"+name for name in config.get("fixtureFinishes",[])],
                        lights=[{key:spec[key] for key in ("name","kind","position","target","color",
                                                         "intensity","range","angle","realtime")}
                                for spec in config.get("lights",[]) if spec["kind"] != "area"],
                        probes=config.get("probes",[]))
        (staging / "manifest.json").write_text(json.dumps(manifest,indent=2,ensure_ascii=False)+"\n")
        for name in ("Light.exr","Room.fbx","manifest.json"):
            os.replace(staging / name,out / name)
    print(f"COMPILED {args.room} tris={tris} materials={len(slots)} atlas={width}x{height}",flush=True)
    print(f"SECONDS {args.room} {time.monotonic()-start:.2f}",flush=True)
    if args.shots or args.draft or os.environ.get("OPERA_SHOTS") == "1":
        for marker_obj in markers:
            marker_obj.hide_render = True
        if glow:
            glow.hide_render = False
            for mat in glow.data.materials:
                p = principled(mat)
                p.inputs["Emission Color"].default_value = p.inputs["Base Color"].default_value
                p.inputs["Emission Strength"].default_value = 1.7
        # 环境为实景片，门洞外的反弹面也在镜头里提供纵深。
        if obscured:
            obscured.hide_render = True
        if vista and (obscured or not exterior):
            vista.hide_render = False
            vista.visible_shadow = False
            vista.visible_diffuse = False
            vista.visible_glossy = False
            for i, old in enumerate(vista.data.materials):
                mat = old.copy()
                vista.data.materials[i] = mat
                tree = mat.node_tree
                color = principled(mat).inputs["Base Color"]
                emiss = tree.nodes.new("ShaderNodeEmission")
                emiss.inputs["Color"].default_value = color.default_value
                for link in color.links:
                    tree.links.new(link.from_socket, emiss.inputs["Color"])
                emiss.inputs["Strength"].default_value = .6 * exposure
                mat.cycles.emission_sampling = "NONE"
                output = next(n for n in tree.nodes if n.type == "OUTPUT_MATERIAL")
                tree.links.new(emiss.outputs[0], output.inputs["Surface"])
        saved_bake = bpy.data.images.load(str(out/"Light.exr"))
        shot_dir = os.environ.get("OPERA_SHOT_DIR", "Screenshots/c7_m1b/blender")
        shot_output = work / "shots" if args.draft and "OPERA_SHOT_DIR" not in os.environ else ROOT / shot_dir
        render_shots(shell,saved_bake,room,settings,exposure,
                     shot_output,args.draft,args.exposure_tests)


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("level")
    parser.add_argument("room")
    parser.add_argument("hash")
    parser.add_argument("--shots",action="store_true")
    parser.add_argument("--draft",action="store_true")
    parser.add_argument("--pack-only",action="store_true",help="只排 LightUV 图集并报告宽高，不烘焙、不写文件")
    parser.add_argument("--exposure-tests",nargs="*",type=float,default=[])
    run(parser.parse_args(sys.argv[sys.argv.index("--")+1:]))
