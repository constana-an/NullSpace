"""Boullee_v1 palette (chapter 5): textures (id, name, mean linear value), surface keys (texture, sRGB tint, how the
texture is laid on the face) and surface modes. Texture ids are the order of TEXTURES and must match
SHD_Boullee_Compiled (_Tex0 .. _Tex3) and BoulleeLevelStyle.TextureNames.

Colours are the concept palette (Screenshots/ch5_concept/README.md). The shader computes albedo = tint x texture /
mean(texture), so a key's tint is its average colour whatever the texture's own brightness; the bake uses the tint.
"""

# (name, mean linear value of the texture: filled in by gen_textures.py's report, used by the bake and the shader)
TEXTURES = ["Ashlar", "Smooth", "HallFloor", "Slab", "Dark", "Brick", "Books"]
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
# A7 (Ch5_A7_Plan P1.3 / P3.1-2): ONE neutral limestone family for every room, night and day (pale grey-beige; the
# light makes it blue-grey under the moon or warm white in the sun, never the albedo): chroma cut to about a third of
# A4-A6's, the value ranges kept. Mouldings (string course, pilaster bases and caps) are the wall's own stone, a step
# lighter or darker, reading by their volume; the dark polished family stays only for the door's threshold, socles and
# plaque bed (the door language). The pit is the same ashlar, darker only by its light (bake + depth gradient).
KEYS = {
    # key: (texture id, sRGB tint, (block width, row height) in metres for Ashlar | metres per repeat | None)
    "wall": (TEX["Ashlar"], "#AAA69E", ASHLAR_MODULE),
    # A5 (review ②): the dome hall's lower order is 10-15 % darker than A4 (plinth, risers, treads) so the sun pool and
    # the dome carry the value range; treads stay lighter than risers (separate treads at eye level)
    "riser": (TEX["Ashlar"], "#8B8881", ASHLAR_MODULE),
    "tread": (TEX["Ashlar"], "#BAB6AE", ASHLAR_MODULE),
    "drum": (TEX["Ashlar"], "#A09C94", ASHLAR_MODULE),
    "plinth": (TEX["Ashlar"], "#928E86", ASHLAR_MODULE),
    "entab": (TEX["Smooth"], "#D2CEC6", 3.0),
    "column": (TEX["Smooth"], "#D0CCC3", 2.0),
    "dome": (TEX["Smooth"], "#A8A49C", 3.0),
    # dark stone family (A4): one polished near-black stone for bands, socles, thresholds, plaque beds
    "band": (TEX["Dark"], "#383735", 1.6),
    "tablet": (TEX["Dark"], "#363533", 1.2),
    "darkstone": (TEX["Dark"], "#343331", 1.2),
    "sill": (TEX["Dark"], "#3A3936", 1.0),
    # A5 architecture (review ③): mouldings in dressed limestone; the shadow hall's string course is a matte (not
    # polished: no sky-blue reflection lines) dark stone band, proud of the wall
    "cornice": (TEX["Smooth"], "#B6B2AA", 1.5),
    "pilaster": (TEX["Smooth"], "#B0ACA4", 2.0),
    "coffer": (TEX["Smooth"], "#B6B2AA", 2.0),
    "coffer_back": (TEX["Smooth"], "#A29E96", 2.0),
    "string": (TEX["Smooth"], "#9E9A92", 1.6),
    # door surrounds: a slightly warmer, finer dressed limestone than the coursed walls (reads as a separate stone set in)
    "surround": (TEX["Smooth"], "#CFCBC3", 1.2),
    "coping": (TEX["Smooth"], "#CCC8C0", 1.5),
    # pit (A5, review ①): dark, rough, no reflection (finish PIT); the top course under the coping is the chapter's
    # large ashlar, everything below is small brick-stone, the floor ~#2A2622; the shader darkens below walkway - 1 m
    "pit": (TEX["Ashlar"], "#7A7770", ASHLAR_MODULE),
    "pit_low": (TEX["Ashlar"], "#5A5853", ASHLAR_MODULE),
    "pit_ledge": (TEX["Smooth"], "#64625C", 2.0),
    # A10 (P0.2): the floor far below is one rough dark stone (A5's small brick at #4A4844 read as lit tiles)
    "pit_floor": (TEX["Ashlar"], "#34322E", ASHLAR_MODULE),
    # A11 (Ch5_A11_Plan P0.1): the shadow hall's banks were 2 m cream slabs (slab_floor), a pool deck brighter than the
    # walls; they are now paved in the walls' own ashlar (same module, joints and bevels), a step darker than the wall,
    # and the coping over the pit is a mid honed stone instead of a pale lip
    "bank_floor": (TEX["Ashlar"], "#76736C", ASHLAR_MODULE),
    "pit_coping": (TEX["Smooth"], "#6E6B65", 1.5),
    # A15 P1: the back of the end wall's arched recess, one step darker than the wall (#AAA69E: the recess reads as a face in shadow), courses half a course off the front wall
    "niche_back": (TEX["Ashlar"], "#96928A", ASHLAR_MODULE),
    "hall_floor": (TEX["HallFloor"], "#BCB8B0", None),
    # C5M (N5 cenotaph): the sphere's shell, the chapter's ashlar a step darker than the pit's top courses (the dark
    # interior is the light's doing; the stone stays the same limestone family)
    "sphere": (TEX["Ashlar"], "#8A867F", ASHLAR_MODULE),
    # C5M (W2 library): book rows (gen_books.py: the colour is the texture's own, so the tint is the neutral grey it
    # prints and the bake uses BAKE_ALBEDO; u = BOOK_SPAN metres per repeat, v = one shelf row: bshapes.book_cell)
    "books": (TEX["Books"], "#9F9F9F", None),
    # the bookcases' frame (uprights, shelf boards, the socle and the coping of each case): the walls' dressed stone a
    # step lighter at the front, darker in the reveals
    "case": (TEX["Smooth"], "#C2BEB6", 1.5),
    "case_in": (TEX["Smooth"], "#8A867E", 1.5),
    # W2 round 3 (§21.10, user: Boullee's own scheme): the frames go dark (a dark oiled oak / dark stone tone below the
    # books' value: the white net is gone and the books carry the wall), the reveals darker still, the case socle a dark
    # stone; near rows are real books (bshapes.book_blocks): their page tops, a near-black back between them
    "case_dark": (TEX["Smooth"], "#4C4239", 1.5),
    "case_dark_in": (TEX["Smooth"], "#2E2823", 1.5),
    "case_socle": (TEX["Smooth"], "#57524B", 1.5),
    "book_top": (TEX["Smooth"], "#8E8370", 0.6),
    "book_back": (TEX["Smooth"], "#1E1915", 1.5),
    # the colonnade over the top terrace (bshapes.library_colonnade): a darker wall behind pale columns, the loggia's
    # floor and soffit; the terraces' balustrades (pale balusters before the same dark wall), library ladders (dark oak,
    # brass hooks)
    "loggia": (TEX["Ashlar"], "#77736C", ASHLAR_MODULE),
    "loggia_soffit": (TEX["Smooth"], "#8E8A83", 2.0),
    "baluster": (TEX["Smooth"], "#A6A29A", 1.0),
    "ladder": (TEX["Smooth"], "#6E5038", 0.8),
    "brass": (FLAT, "#8A6D3B", None),
    "slab_floor": (TEX["Slab"], "#B8B4AC", SLAB_TILE),
    "ceiling": (TEX["Smooth"], "#B3AB9A", 3.0),
    "star": (FLAT, "#EAF0FF", None),
    "sky": (FLAT, "#8FB2DC", None),
    # A7 (P3.7): the shadow hall's skylight is graded (pale near the sun, deeper blue away from it)
    "sky_hi": (FLAT, "#AFC8E4", None),
    "sky_lo": (FLAT, "#5E86B8", None),
    # C5M (S1): the open court's sky dome, 32 bands from the horizon (g0) to the zenith (g31)
    "sky_g0": (FLAT, "#DEE6EA", None),
    "sky_g1": (FLAT, "#D5E0E7", None),
    "sky_g2": (FLAT, "#D0DCE6", None),
    "sky_g3": (FLAT, "#CBD8E4", None),
    "sky_g4": (FLAT, "#C7D5E3", None),
    "sky_g5": (FLAT, "#C3D2E2", None),
    "sky_g6": (FLAT, "#BFD0E0", None),
    "sky_g7": (FLAT, "#BBCDDF", None),
    "sky_g8": (FLAT, "#B8CBDE", None),
    "sky_g9": (FLAT, "#B5C9DD", None),
    "sky_g10": (FLAT, "#B2C6DC", None),
    "sky_g11": (FLAT, "#AFC4DB", None),
    "sky_g12": (FLAT, "#ACC2DB", None),
    "sky_g13": (FLAT, "#A9C0DA", None),
    "sky_g14": (FLAT, "#A6BED9", None),
    "sky_g15": (FLAT, "#A3BCD8", None),
    "sky_g16": (FLAT, "#A0BAD7", None),
    "sky_g17": (FLAT, "#9EB8D6", None),
    "sky_g18": (FLAT, "#9BB6D5", None),
    "sky_g19": (FLAT, "#98B4D5", None),
    "sky_g20": (FLAT, "#96B2D4", None),
    "sky_g21": (FLAT, "#93B1D3", None),
    "sky_g22": (FLAT, "#91AFD2", None),
    "sky_g23": (FLAT, "#8EADD2", None),
    "sky_g24": (FLAT, "#8CABD1", None),
    "sky_g25": (FLAT, "#8AAAD0", None),
    "sky_g26": (FLAT, "#87A8CF", None),
    "sky_g27": (FLAT, "#85A6CF", None),
    "sky_g28": (FLAT, "#83A5CE", None),
    "sky_g29": (FLAT, "#80A3CD", None),
    "sky_g30": (FLAT, "#7EA2CD", None),
    "sky_g31": (FLAT, "#7CA0CC", None),
    # A6 night dome: the moonlit sky in the oculus (x _UnlitLight), the low warm guide-light slots / lamp lenses
    # (x _Emissive: about 1.7 / 0.9 / 0.4 linear, a 2000-2400 K glow)
    "night_sky": (FLAT, "#1B2538", None),
    "glow": (FLAT, "#18130E", None),
    "lens": (FLAT, "#221B14", None),
}


FINISH = {"band": POLISHED, "tablet": POLISHED, "darkstone": POLISHED, "sill": POLISHED, "coping": HONED, "pit_coping": HONED,
          "pit": PIT, "pit_low": PIT, "pit_ledge": PIT, "pit_floor": PIT}

FINISH["brass"] = HONED     # W2 round 3: the ladders' hooks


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


BOOK_SPAN = 2.0
# keys whose texture carries its own colour: the bake's bounce albedo is the texture's true mean (gen_books.py prints it)
BAKE_ALBEDO = {"books": (0.1156, 0.0821, 0.0516)}
# W2 round 3: the books of TEX_Boullee_Books (variant 1) as blocks along one BOOK_SPAN tile: (u0, u1 metres, height
# as a fraction of the row, kind 0 upright / 1 flat stack / 2 leaning group); from books_layout.py (rerun when gen_books changes)
BOOK_BLOCKS = [
    (0.0, 0.04, 0.928, 0), (0.041, 0.085, 0.908, 0), (0.085, 0.1143, 0.855, 0), (0.1152, 0.1494, 0.803, 0),
    (0.1504, 0.1865, 0.91, 0), (0.1885, 0.2246, 0.891, 0), (0.2246, 0.2568, 0.898, 0), (0.2578, 0.2842, 0.91, 0),
    (0.2842, 0.3135, 0.871, 0), (0.3135, 0.3467, 0.883, 0), (0.3477, 0.3799, 0.924, 0), (0.3799, 0.4053, 0.918, 0),
    (0.4053, 0.4316, 0.863, 0), (0.4326, 0.4814, 0.844, 0), (0.4824, 0.5049, 0.861, 0), (0.5059, 0.6777, 0.461, 1),
    (0.6787, 0.7314, 0.945, 0), (0.7324, 0.7559, 0.924, 0), (0.7559, 0.8027, 0.854, 0), (0.8037, 0.8516, 0.824, 0),
    (0.8516, 0.9004, 0.824, 0), (0.9014, 0.9531, 0.807, 0), (0.9541, 1.0029, 0.881, 0), (1.0039, 1.0498, 0.883, 0),
    (1.0498, 1.1006, 0.883, 0), (1.1006, 1.1533, 0.865, 0), (1.1533, 1.1865, 0.805, 0), (1.1875, 1.2129, 0.863, 0),
    (1.2129, 1.2393, 0.881, 0), (1.2412, 1.2949, 0.871, 0), (1.2969, 1.3213, 0.889, 0), (1.3223, 1.3496, 0.895, 0),
    (1.3506, 1.376, 0.895, 0), (1.377, 1.4141, 0.875, 0), (1.4141, 1.4355, 0.928, 0), (1.4375, 1.46, 0.938, 0),
    (1.4609, 1.5068, 0.854, 0), (1.5078, 1.5439, 0.816, 0), (1.5449, 1.5723, 0.84, 0), (1.5723, 1.6152, 0.881, 0),
    (1.6152, 1.6631, 0.873, 0), (1.665, 1.6924, 0.9, 0), (1.6924, 1.7422, 0.844, 0), (1.7432, 1.79, 0.854, 0),
    (1.791, 1.8379, 0.869, 0), (1.8389, 1.8848, 0.891, 0), (1.8848, 1.9307, 0.887, 0), (1.9326, 1.9658, 0.871, 0),
    (1.9668, 2.0, 0.928, 0),
]


def albedo_linear(key):
    """Bounce albedo for the bake: the key's average colour (the shader normalises the texture to its mean)."""
    if key in BAKE_ALBEDO:
        return BAKE_ALBEDO[key]
    return lin(tint(key))


def tile(key):
    """(metres per texture repeat along u, along v) for metric keys, or None."""
    t = KEYS[key][2]
    if t is None:
        return None
    if isinstance(t, tuple):
        return (t[0] * ASHLAR_BLOCKS, t[1] * ASHLAR_BLOCKS)
    return (t, t)
