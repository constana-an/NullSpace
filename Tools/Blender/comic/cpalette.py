"""Chapter 3 comic (ligne claire, concept G) palette for the comic room compiler.

Colours are display (sRGB) hex values, from Tools/Blender/c3_style_G_ligneclaire.py where the concept has them
(ArtBible/Chapter3_Comic_Direction.md). Faces the concept does not show (South wall, the extra faces of a rotating
cube) get colours from the same warm / sky family, all different so a turned room stays readable.

Every key has an outline id (1..31): the Unity comic edge pass draws an ink line wherever the id changes between two
neighbouring pixels at the same depth (colour boundaries), so neighbouring regions must have different ids.
"""

PAL = {
    # room faces (interior). Non-rotating rooms: N / S cream family, E / W sky blue (the concept).
    "wall_n": "#F3E6C4",      # cream (concept North wall)
    "wall_s": "#F3E6C4",      # cream (Comic_v1 / the concept's warm walls; peach read as mauve in shade)
    "wall_e": "#AED8EA",      # sky blue (concept side walls)
    "wall_w": "#AED8EA",
    # rotating cube: six different faces
    "rot_n": "#F3E6C4",       # cream
    "rot_s": "#F4C9A8",       # apricot
    "rot_e": "#AED8EA",       # sky blue
    "rot_w": "#BFE0C2",       # mint
    "rot_c": "#D8CCEA",       # lilac (ceiling of the cube)
    "dado": "#3E9E9A",        # teal band
    "floor_a": "#E3A94B",     # ochre
    "floor_b": "#F1DCAA",     # pale ochre
    "ceiling": "#F6EED6",
    "beam": "#C98A42",
    "beam_end": "#B07535",
    "cut": "#E8D3A2",         # wall thickness seen in a reveal (section cut)
    "frame": "#27406F",       # navy: fixed frames, window frames, mullions, brackets
    "red": "#D0352C",         # reserved: game-critical only (never used by props)
    "sky_cap": "#BFE6EE",
    # exterior of the room boxes (seen through other rooms' windows)
    "ext_wall": "#EBD9B0",
    "ext_base": "#3E9E9A",
    "ext_roof": "#D9C7A0",
    "ext_trim": "#27406F",
    # props
    "poster_sky": "#AED8EA",
    "poster_ground": "#E9A06A",
    "poster_mesa": "#D9733F",
    "poster_sun": "#F2C53D",
    "crate": "#D99A4E",
    "crate_band": "#8E5A2E",
    "shelf": "#B8743C",
    "lamp": "#3E9E9A",
    "lamp_in": "#FFF3B8",
    "leaves": "#6FAE4E",
    "leaves_b": "#5E9A42",
    "pot": "#D9733F",
    "clock_face": "#FBF5E4",
    "ink": "#1D1B20",
    "pipe": "#8FB3C9",
    "vent": "#C9B98F",
    "board": "#2F6F5E",
    "chalk": "#FBF5E4",
    "map_land": "#F1DCAA",
    "map_sea": "#8FC7DA",
    "rug": "#2F8F83",
    # exterior (concept G west window: flat Moebius desert)
    "sand": "#F1B57A",
    "mesa": "#D9733F",
    "mesa_b": "#C9603A",
    "mesa_cap": "#E9A06A",
    "mesa_far": "#C7A2C2",
}

# Outline ids. Keys sharing a region boundary must differ; ids may repeat for keys that never touch.
_ORDER = [
    "wall_n", "wall_s", "wall_e", "wall_w", "dado", "floor_a", "floor_b", "ceiling", "beam", "cut", "frame",
    "sky_cap", "ext_wall", "ext_base", "ext_roof", "poster_sky", "poster_ground", "poster_mesa", "poster_sun",
    "crate", "crate_band", "shelf", "lamp", "lamp_in", "leaves", "pot", "clock_face", "ink", "pipe", "vent", "board",
]
ID = {k: i + 1 for i, k in enumerate(_ORDER)}
ID.update({
    "rot_n": ID["wall_n"], "rot_s": ID["wall_s"], "rot_e": ID["wall_e"], "rot_w": ID["wall_w"], "rot_c": ID["ceiling"],
    "beam_end": ID["beam"], "red": ID["poster_mesa"], "ext_trim": ID["frame"], "leaves_b": ID["leaves"],
    "chalk": ID["clock_face"], "map_land": ID["poster_ground"], "map_sea": ID["poster_sky"], "rug": ID["dado"],
    "sand": ID["floor_a"], "mesa": ID["poster_mesa"], "mesa_b": ID["crate"], "mesa_cap": ID["poster_ground"],
    "mesa_far": ID["ceiling"],
})
assert max(ID.values()) <= 31, "outline ids are 1..31"
for k in PAL:
    assert k in ID, f"palette key {k} has no outline id"

# Surface modes (UV1.y in the export): how the Unity shader lights a face.
BAKED = 0      # lit / shade from the baked light mask (room-fixed key + lamp)
UNLIT = 1      # always the lit tone (plates, sky, lamp bulb)
WORLD = 2      # lit / shade from the world key light direction (outside of the room box)


def rgb(key):
    h = PAL[key].lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
