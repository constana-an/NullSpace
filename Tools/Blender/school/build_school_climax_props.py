"""Headless Blender builder for Chapter 4 climax props & architectural dressing (Stage 4+ polish).

Runs standalone (zero modification to compiled school room hashes):
  /Applications/Blender.app/Contents/MacOS/Blender -b --factory-startup -P Tools/Blender/school/build_school_climax_props.py

Outputs FBX meshes into Assets/_Project/Art/Models/SchoolProps/ in Unity (+X right, +Y up, +Z forward) space
via the same U2B + winding convention as Tools/Blender/build_kit.py so ModuleImportPostprocessor imports them 1:1
without colliders or materials.
"""
import math
import os
import bpy
import bmesh

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT = os.path.join(ROOT, "Assets", "_Project", "Art", "Models", "SchoolProps")


def u2b(v):
    return (v[0], v[2], v[1])


class MeshData:
    def __init__(self):
        self.verts = []
        self.faces = []

    def quad(self, a, b, c, d, mat=0):
        base = len(self.verts)
        self.verts += [a, b, c, d]
        self.faces.append(((base, base + 1, base + 2, base + 3), mat))

    def box(self, mn, mx, mat=0, skip=()):
        x0, y0, z0 = mn
        x1, y1, z1 = mx
        if "+z" not in skip:
            self.quad((x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1), mat)
        if "-z" not in skip:
            self.quad((x1, y0, z0), (x0, y0, z0), (x0, y1, z0), (x1, y1, z0), mat)
        if "+x" not in skip:
            self.quad((x1, y0, z1), (x1, y0, z0), (x1, y1, z0), (x1, y1, z1), mat)
        if "-x" not in skip:
            self.quad((x0, y0, z0), (x0, y0, z1), (x0, y1, z1), (x0, y1, z0), mat)
        if "+y" not in skip:
            self.quad((x0, y1, z1), (x1, y1, z1), (x1, y1, z0), (x0, y1, z0), mat)
        if "-y" not in skip:
            self.quad((x0, y0, z0), (x1, y0, z0), (x1, y0, z1), (x0, y0, z1), mat)

    def frame_rect_xy(self, iw, ih, border, z0, z1, bevel=0.015, mat=0):
        """Four-bar rectangular collar around an iw x ih opening in XY spanning z in [z0, z1]."""
        hw, hh = iw * 0.5, ih * 0.5
        ow, oh = hw + border, hh + border
        # Top, bottom, left, right outer bars
        self.box((-ow, hh, z0), (ow, oh, z1), mat=mat)
        self.box((-ow, -oh, z0), (ow, -hh, z1), mat=mat)
        self.box((-ow, -hh, z0), (-hw, hh, z1), mat=mat)
        self.box((hw, -hh, z0), (ow, hh, z1), mat=mat)
        if bevel > 0.0:
            # Raised outer trim lip on front (+z) face without narrowing inner hole
            lip_z0, lip_z1 = z1, z1 + bevel
            lip_b = border * 0.55
            self.box((-hw - lip_b, hh, lip_z0), (hw + lip_b, hh + lip_b, lip_z1), mat=mat)
            self.box((-hw - lip_b, -hh - lip_b, lip_z0), (hw + lip_b, -hh, lip_z1), mat=mat)
            self.box((-hw - lip_b, -hh, lip_z0), (-hw, hh, lip_z1), mat=mat)
            self.box((hw, -hh, lip_z0), (hw + lip_b, hh, lip_z1), mat=mat)

    def cylinder_y(self, cx, cz, y0, y1, r0, r1, segs=18, mat=0):
        pts0, pts1 = [], []
        for i in range(segs):
            a = 2.0 * math.pi * i / segs
            ca, sa = math.cos(a), math.sin(a)
            pts0.append((cx + r0 * ca, y0, cz + r0 * sa))
            pts1.append((cx + r1 * ca, y1, cz + r1 * sa))
        for i in range(segs):
            j = (i + 1) % segs
            self.quad(pts0[i], pts0[j], pts1[j], pts1[i], mat=mat)
        # Caps
        base0 = len(self.verts)
        self.verts += pts0[::-1]
        self.faces.append((tuple(range(base0, base0 + segs)), mat))
        base1 = len(self.verts)
        self.verts += pts1
        self.faces.append((tuple(range(base1, base1 + segs)), mat))


def build_aperture_intake():
    """Square sun-intake housing around 0.60 m hole in XY (+Z points into room), shell-flush z in [-0.07, +0.07]."""
    m = MeshData()
    m.frame_rect_xy(0.604, 0.604, 0.16, -0.068, 0.068, bevel=0.018, mat=0)
    # 4 corner steel bolt plates on front +z face
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * 0.39, sy * 0.39
            m.box((cx - 0.045, cy - 0.045, 0.068), (cx + 0.045, cy + 0.045, 0.088), mat=0)
    return m


def build_aperture_exit():
    """Distinct bronze optical exit housing around 0.60 m hole with twin guide fins outside the hole perimeter."""
    m = MeshData()
    m.frame_rect_xy(0.604, 0.604, 0.18, -0.068, 0.068, bevel=0.022, mat=0)
    # Asymmetric optical guide slats mounted outside the 0.60 m opening along +-X & +-Y margins
    for sy in (-0.42, -0.35, 0.35, 0.42):
        m.box((-0.47, sy - 0.018, 0.068), (0.47, sy + 0.018, 0.105), mat=0)
    for sx in (-0.44, 0.44):
        m.box((sx - 0.024, -0.33, 0.068), (sx + 0.024, 0.33, 0.100), mat=0)
    return m


def build_lobby_window_frame():
    """Deep recessed surround for Room_LOBBY's 1.60 x 1.50 west trunk window (clear 1.60 x 1.50 opening)."""
    m = MeshData()
    # Surrounds the 1.60 x 1.50 window with 0.16 m steel frame projecting beyond wall center (z = 0 at wall mid-plane)
    m.frame_rect_xy(1.604, 1.504, 0.16, -0.14, 0.16, bevel=0.03, mat=0)
    # Deep projecting bottom sill shelf (+z = into Lobby)
    m.box((-0.96, -0.92, -0.14), (0.96, -0.752, 0.24), mat=0)
    # Subtle projecting shadow lintel at top
    m.box((-0.96, 0.752, -0.14), (0.96, 0.94, 0.22), mat=0)
    return m


def build_lobby_sensor_plinth():
    """Flush chamfered bronze floor plinth framing Sensor_LOBBY (~0.78 m sensor inside, outer 1.12 m square)."""
    m = MeshData()
    # Build in XZ plane at y = [0.0, 0.022], hole = 0.78 x 0.78
    hw, ow = 0.39, 0.56
    # Outer curb frame
    m.box((-ow, 0.0, hw), (ow, 0.020, ow), mat=0)
    m.box((-ow, 0.0, -ow), (ow, 0.020, -hw), mat=0)
    m.box((-ow, 0.0, -hw), (-hw, 0.020, hw), mat=0)
    m.box((hw, 0.0, -hw), (ow, 0.020, hw), mat=0)
    # Four corner anchor lugs
    for sx in (-1, 1):
        for sz in (-1, 1):
            cx, cz = sx * 0.475, sz * 0.475
            m.box((cx - 0.045, 0.020, cz - 0.045), (cx + 0.045, 0.032, cz + 0.045), mat=0)
    return m


def build_bell_housing():
    """School dismissal bell backplate, bracket arm, and brass bell dome (centered at mounting wall, facing +Z)."""
    m = MeshData()
    # Wall backplate
    m.box((-0.11, -0.16, -0.02), (0.11, 0.16, 0.015), mat=0)
    # Top bracket arm extending +Z
    m.box((-0.028, 0.08, 0.015), (0.028, 0.125, 0.14), mat=0)
    m.box((-0.022, -0.05, 0.015), (0.022, 0.09, 0.045), mat=0)
    # Faceted brass bell bowl (axis Z: flattened dome cylinder rotated/stacked)
    m.cylinder_y(0.0, 0.115, 0.015, 0.055, 0.095, 0.072, segs=18, mat=0)
    m.cylinder_y(0.0, 0.115, 0.055, 0.082, 0.072, 0.036, segs=18, mat=0)
    m.cylinder_y(0.0, 0.115, 0.002, 0.015, 0.105, 0.095, segs=18, mat=0)
    return m


def build_bell_hammer():
    """Pivoting clapper striker arm below bell dome (pivot at local origin (0, 0, 0))."""
    m = MeshData()
    # Pivot collar
    m.box((-0.018, -0.018, -0.018), (0.018, 0.018, 0.018), mat=0)
    # Arm extending down -Y to hammer head
    m.box((-0.010, -0.105, -0.010), (0.010, 0.0, 0.010), mat=0)
    # Hammer head sphere-box
    m.box((-0.024, -0.135, -0.024), (0.024, -0.095, 0.024), mat=0)
    return m


def build_porch_architrave():
    """Deep exterior south porch portal surround around 2.20 x 2.20 exit doorway (facing -Z toward playground)."""
    m = MeshData()
    # Thick concrete/stone portal surround (2.20 clear opening)
    m.frame_rect_xy(2.208, 2.208, 0.24, -0.18, 0.18, bevel=0.05, mat=0)
    # Deep projecting lintel hood above doorway
    m.box((-1.42, 2.21 - 1.10, -0.26), (1.42, 2.46 - 1.10, 0.22), mat=0)
    return m


MODELS = {
    "SM_School_Aperture_Intake": build_aperture_intake,
    "SM_School_Aperture_Exit": build_aperture_exit,
    "SM_School_Lobby_WindowFrame": build_lobby_window_frame,
    "SM_School_Lobby_SensorPlinth": build_lobby_sensor_plinth,
    "SM_School_Bell_Housing": build_bell_housing,
    "SM_School_Bell_Hammer": build_bell_hammer,
    "SM_School_Porch_Architrave": build_porch_architrave,
}


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def export_model(name, data):
    clear_scene()
    mesh = bpy.data.meshes.new(name + "_Mesh")
    verts_b = [u2b(v) for v in data.verts]
    faces_b = [f[0][::-1] for f in data.faces]
    mesh.from_pydata(verts_b, [], faces_b)
    mesh.update()
    obj = bpy.data.objects.new(name, mesh)
    bpy.context.collection.objects.link(obj)
    obj.select_set(True)
    bpy.context.view_layer.objects.active = obj

    os.makedirs(OUT, exist_ok=True)
    path = os.path.join(OUT, name + ".fbx")
    bpy.ops.export_scene.fbx(
        filepath=path,
        use_selection=True,
        object_types={"MESH"},
        axis_forward="-Z",
        axis_up="Y",
        global_scale=1.0,
        apply_unit_scale=True,
        apply_scale_options="FBX_SCALE_ALL",
        bake_space_transform=True,
        mesh_smooth_type="FACE",
        use_mesh_modifiers=True,
        add_leaf_bones=False,
        bake_anim=False,
        path_mode="STRIP",
        embed_textures=False,
    )
    print(f"EXPORTED {path} ({len(mesh.vertices)} verts, {len(mesh.polygons)} faces)")


def main():
    for name, fn in MODELS.items():
        export_model(name, fn())


if __name__ == "__main__":
    main()
