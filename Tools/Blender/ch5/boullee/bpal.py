"""Boullee_v1 palette (chapter 5): textures (id, name, mean linear value), surface keys (texture, sRGB tint, how the
texture is laid on the face) and surface modes. Texture ids are the order of TEXTURES and must match
SHD_Boullee_Compiled (_Tex0 .. _Tex3) and BoulleeLevelStyle.TextureNames.

Colours are the concept palette (Screenshots/ch5_concept/README.md). The shader computes albedo = tint x texture /
mean(texture), so a key's tint is its average colour whatever the texture's own brightness; the bake uses the tint.
"""

# (name, mean linear value of the texture: filled in by gen_textures.py's report, used by the bake and the shader)
TEXTURES = ["Ashlar", "Smooth", "HallFloor", "Slab"]
TEX = {name: i for i, name in enumerate(TEXTURES)}
FLAT = 7   # no texture: tint only

# surface modes (UV2.y): 0 light-map, 1 emissive (stars), 2 unlit (sky in the oculus), 4 light baked per vertex
BAKED, EMISSIVE, UNLIT, VERTEX = 0, 1, 2, 4

# Ashlar texture = 4 blocks x 4 rows (running bond); a key gives the block size in metres, so joints keep their width.
ASHLAR_BLOCKS = 4
# Hall floor texture covers HALL_FLOOR_SPAN metres square centred on the room origin (rings round the centre).
HALL_FLOOR_SPAN = 24.0
HALL_FLOOR_RING = 1.6
SLAB_TILE = 4.0        # Slab texture: 2 x 2 slabs of 2 m

KEYS = {
    # key: (texture id, sRGB tint, (block width, row height) in metres for Ashlar | metres per repeat | None)
    "wall": (TEX["Ashlar"], "#D9D1C1", (1.8, 0.9)),
    # treads lighter and risers darker than the plinth (sample polish: the tiers read as separate treads at eye level)
    "riser": (TEX["Ashlar"], "#C8BFAF", (2.4, 1.0)),
    "tread": (TEX["Ashlar"], "#E2DACA", (2.4, 1.2)),
    "drum": (TEX["Ashlar"], "#D2CABA", (2.4, 1.2)),
    "plinth": (TEX["Ashlar"], "#D9D1C1", (2.0, 1.0)),
    "entab": (TEX["Smooth"], "#D6CEBE", 3.0),
    "column": (TEX["Smooth"], "#DCD4C4", 2.0),
    "dome": (TEX["Smooth"], "#4A463F", 3.0),
    "band": (FLAT, "#2A2825", None),
    "tablet": (TEX["Smooth"], "#34312C", 1.5),     # the dark stone tablet round a door's nameplate
    "pit": (TEX["Ashlar"], "#6B645A", (1.8, 1.2)),  # walls below the shadow surface: darker, the pit reads deep
    "pit_floor": (TEX["Slab"], "#3E3A34", SLAB_TILE),
    "hall_floor": (TEX["HallFloor"], "#BFB3A0", None),
    "slab_floor": (TEX["Slab"], "#BBAF9C", SLAB_TILE),
    "ceiling": (TEX["Smooth"], "#CFC7B6", 3.0),
    "star": (FLAT, "#EAF0FF", None),
    "sky": (FLAT, "#9EC4EE", None),
}


def srgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def lin(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


def tex(key):
    return KEYS[key][0]


def tint(key):
    return srgb(KEYS[key][1])


def albedo_linear(key):
    """Bounce albedo for the bake: the key's average colour (the shader normalises the texture to its mean)."""
    return lin(tint(key))


def tile(key):
    """(metres per texture repeat along u, along v) for metric keys, or None."""
    t = KEYS[key][2]
    if t is None:
        return None
    if isinstance(t, tuple):
        return (t[0] * ASHLAR_BLOCKS, t[1] * ASHLAR_BLOCKS)
    return (t, t)
