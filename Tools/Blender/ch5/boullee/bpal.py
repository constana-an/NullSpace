"""Boullee_v1 palette (chapter 5): textures (id, name, mean linear value), surface keys (texture, sRGB tint, how the
texture is laid on the face) and surface modes. Texture ids are the order of TEXTURES and must match
SHD_Boullee_Compiled (_Tex0 .. _Tex3) and BoulleeLevelStyle.TextureNames.

Colours are the concept palette (Screenshots/ch5_concept/README.md). The shader computes albedo = tint x texture /
mean(texture), so a key's tint is its average colour whatever the texture's own brightness; the bake uses the tint.
"""

# (name, mean linear value of the texture: filled in by gen_textures.py's report, used by the bake and the shader)
TEXTURES = ["Ashlar", "Smooth", "HallFloor", "Slab", "Dark", "Brick"]
TEX = {name: i for i, name in enumerate(TEXTURES)}
FLAT = 7   # no texture: tint only

# surface modes (UV2.y): 0 light-map, 1 emissive (stars, A6 guide-light slots), 2 unlit (sky in the oculus), 4 light baked
# per vertex; 5 = A6 night-sky star (not in the shell: the separate "Stars" object, SHD_Boullee_Stars)
BAKED, EMISSIVE, UNLIT, VERTEX, STAR = 0, 1, 2, 4, 5

# surface finish (UV3.y; A4 value / material separation): 0 matte limestone (light, rough), 1 polished dark stone
# (near-black, glossy: reflects the room's probe at grazing angles), 2 honed (a faint sheen: coping, thresholds' tops)
MATTE, POLISHED, HONED = 0, 1, 2
# A5 (review ①): 3 = rough dark stone with no probe reflection (pit floor and walls: no wet / lacquer look); the shader
# also darkens it with depth below the walkway
PIT = 3

# Ashlar texture = 4 blocks x 4 rows (running bond); a key gives the block size in metres, so joints keep their width.
ASHLAR_BLOCKS = 4
# A5 (review ③): ONE large ashlar module for the whole chapter (every Ashlar key), so the three spaces share a scale;
# the trim map (gen_textures.py TRIM "Ashlar" = 4 x this) carries 1.5 cm bevels at this size. Small brick-stone
# (Brick texture, same 4 x 4 bond) only on the lower pit walls: solemn above, coarse below.
ASHLAR_MODULE = (1.2, 0.6)
BRICK_MODULE = (0.4, 0.2)
# Hall floor texture covers HALL_FLOOR_SPAN metres square centred on the room origin (rings round the centre).
HALL_FLOOR_SPAN = 24.0
HALL_FLOOR_RING = 1.6
SLAB_TILE = 4.0        # Slab texture: 2 x 2 slabs of 2 m

# A4 value ranges (Documentation/ArtBible/Ch5_A4_Blender_Lookdev_Rules.md §1, sRGB): light stone 195-215 (surrounds,
# treads, entablature, columns, coping), mid 150-175 (coursed walls, plinth, risers, drum, ceilings), dark 45-70
# (bands, socles, thresholds, plaque beds, pit walls). Roughness is in each texture's alpha (gen_textures.py).
KEYS = {
    # key: (texture id, sRGB tint, (block width, row height) in metres for Ashlar | metres per repeat | None)
    "wall": (TEX["Ashlar"], "#ADA493", ASHLAR_MODULE),
    # A5 (review ②): the dome hall's lower order is 10-15 % darker than A4 (plinth, risers, treads) so the sun pool and
    # the dome carry the value range; treads stay lighter than risers (separate treads at eye level)
    "riser": (TEX["Ashlar"], "#8E8676", ASHLAR_MODULE),
    "tread": (TEX["Ashlar"], "#BDB4A3", ASHLAR_MODULE),
    "drum": (TEX["Ashlar"], "#A39B8A", ASHLAR_MODULE),
    "plinth": (TEX["Ashlar"], "#958D7D", ASHLAR_MODULE),
    "entab": (TEX["Smooth"], "#D6CEBE", 3.0),
    "column": (TEX["Smooth"], "#D4CCBB", 2.0),
    "dome": (TEX["Smooth"], "#4A463F", 3.0),
    # dark stone family (A4): one polished near-black stone for bands, socles, thresholds, plaque beds
    "band": (TEX["Dark"], "#3A3632", 1.6),
    "tablet": (TEX["Dark"], "#383430", 1.2),
    "darkstone": (TEX["Dark"], "#36322E", 1.2),
    "sill": (TEX["Dark"], "#3C3833", 1.0),
    # A5 architecture (review ③): mouldings in dressed limestone; the shadow hall's string course is a matte (not
    # polished: no sky-blue reflection lines) dark stone band, proud of the wall
    "cornice": (TEX["Smooth"], "#D2C9B8", 1.5),
    "pilaster": (TEX["Smooth"], "#BFB6A5", 2.0),
    "coffer": (TEX["Smooth"], "#B9B19F", 2.0),
    "coffer_back": (TEX["Smooth"], "#A49C8B", 2.0),
    "string": (TEX["Dark"], "#4E4943", 1.6),
    # door surrounds: a slightly warmer, finer dressed limestone than the coursed walls (reads as a separate stone set in)
    "surround": (TEX["Smooth"], "#D3CAB9", 1.2),
    "coping": (TEX["Smooth"], "#CFC6B5", 1.5),
    # pit (A5, review ①): dark, rough, no reflection (finish PIT); the top course under the coping is the chapter's
    # large ashlar, everything below is small brick-stone, the floor ~#2A2622; the shader darkens below walkway - 1 m
    "pit": (TEX["Ashlar"], "#47423C", ASHLAR_MODULE),
    "pit_low": (TEX["Brick"], "#34302B", BRICK_MODULE),
    "pit_ledge": (TEX["Smooth"], "#6A645A", 2.0),
    "pit_floor": (TEX["Slab"], "#2A2622", SLAB_TILE),
    "hall_floor": (TEX["HallFloor"], "#BFB3A0", None),
    "slab_floor": (TEX["Slab"], "#BBAF9C", SLAB_TILE),
    "ceiling": (TEX["Smooth"], "#B3AB9A", 3.0),
    "star": (FLAT, "#EAF0FF", None),
    "sky": (FLAT, "#9EC4EE", None),
    # A6 night dome: the moonlit sky in the oculus (x _UnlitLight), the low warm guide-light slots / lamp lenses
    # (x _Emissive: about 1.7 / 0.9 / 0.4 linear, a 2000-2400 K glow)
    "night_sky": (FLAT, "#1B2538", None),
    "glow": (FLAT, "#2A1D10", None),
    "lens": (FLAT, "#22190F", None),
}


FINISH = {"band": POLISHED, "tablet": POLISHED, "darkstone": POLISHED, "sill": POLISHED, "coping": HONED,
          "pit": PIT, "pit_low": PIT, "pit_ledge": PIT, "pit_floor": PIT}


def finish(key):
    return FINISH.get(key, MATTE)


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
