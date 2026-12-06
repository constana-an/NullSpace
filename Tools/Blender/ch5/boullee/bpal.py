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
    # prints and the bake uses BAKE_ALBEDO; u = BOOK_SPAN metres per repeat, v = one atlas band: bpal.book_band_v)
    "books": (TEX["Books"], "#969696", None),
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
    # round 4 (§21.11): page tops toned down (#8E8370 read as card box lids), the back = the texture's empty shelf
    "book_top": (TEX["Smooth"], "#5E5446", 0.6),
    "book_back": (TEX["Smooth"], "#54473A", 1.5),     # round 4b (was #3A322A) = gen_books.BACK
    # W2 night look (bshapes.library_night_lamps): dark bronze wall lanterns; the glass a warm pale tone (lit by the
    # lantern's own light just in front of it)
    "lamp_bronze": (TEX["Smooth"], "#3E3124", 0.6),
    "lamp_glass": (TEX["Smooth"], "#F4DDB0", 0.6),
    # the colonnade over the top terrace (bshapes.library_colonnade): a darker wall behind pale columns, the loggia's
    # floor and soffit; the terraces' balustrades (pale balusters before the same dark wall), library ladders (dark oak,
    # brass hooks)
    "loggia": (TEX["Ashlar"], "#77736C", ASHLAR_MODULE),
    "loggia_soffit": (TEX["Smooth"], "#8E8A83", 2.0),
    # round 4: the balusters in old dark bronze-oak (white #A6A29A read as skittles on the shelves): case carving
    "baluster": (TEX["Smooth"], "#5A4632", 1.0),
    "ladder": (TEX["Smooth"], "#6E5038", 0.8),
    "brass": (FLAT, "#8A6D3B", None),
    "slab_floor": (TEX["Slab"], "#B8B4AC", SLAB_TILE),
    # C5M look pass (2026-11-29): E1's wide square slabs (3 m; W1 has narrow strips), N5's stone crown, the star map
    "slab_square": (TEX["Slab"], "#C6C1B6", 6.0),
    "crown": (TEX["Smooth"], "#A9A49A", 3.0),
    # E1's court (Ch5_Study_v1 §7 A): the ground outside the east windows, the fixed podiums, the cut footprints
    "court_ground": (TEX["Slab"], "#7C7871", 6.0),
    "court_podium": (TEX["Ashlar"], "#8E897F", ASHLAR_MODULE),
    "court_riser": (TEX["Ashlar"], "#7E7A73", ASHLAR_MODULE),
    "court_line": (TEX["Dark"], "#141312", 1.2),
    # C5M E-zone courtyard (2026-12-05, brief C5_E_Courtyard.md): the enclosure (A4 mid stone for the coursed body, a
    # step darker plinth and niche backs, a step lighter string course and cornice), the walks and their kerbs, E5's
    # outer shell door stone
    "court_wall": (TEX["Ashlar"], "#A39F97", ASHLAR_MODULE),
    "court_niche": (TEX["Ashlar"], "#8F8B83", ASHLAR_MODULE),
    "court_plinth": (TEX["Ashlar"], "#7F7B74", ASHLAR_MODULE),
    "court_string": (TEX["Smooth"], "#B9B5AC", 2.0),
    "court_cornice": (TEX["Smooth"], "#BDB9B0", 3.0),
    "court_walk": (TEX["Slab"], "#B4AFA5", SLAB_TILE),
    "court_kerb": (TEX["Dark"], "#3A3936", 1.2),
    "court_door": (TEX["Dark"], "#383735", 1.2),
    "bore": (TEX["Smooth"], "#1E1C1B", 1.0),
    "brass_dark": (TEX["Smooth"], "#4A3A22", 0.8),
    "brass_bright": (TEX["Smooth"], "#B58F4E", 0.8),
    "ceiling": (TEX["Smooth"], "#B3AB9A", 3.0),
    "star": (FLAT, "#EAF0FF", None),
    "moon": (FLAT, "#F4F1E4", None),      # C5M H1 night: the moon disc in the moon coffer (emissive)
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


# C5M (S1 night): the open court's night dome, 32 bands from a moonlit horizon (ng0) to the deep zenith (ng31)
for _j in range(32):
    _t = _j / 31.0
    _c = [round(a + (b - a) * (_t ** 0.7)) for a, b in ((0x34, 0x0C), (0x42, 0x13), (0x5C, 0x24))]
    KEYS[f"nsky_g{_j}"] = (FLAT, "#%02X%02X%02X" % tuple(_c), None)


FINISH = {"band": POLISHED, "tablet": POLISHED, "darkstone": POLISHED, "sill": POLISHED, "coping": HONED, "pit_coping": HONED,
          "pit": PIT, "pit_low": PIT, "pit_ledge": PIT, "pit_floor": PIT}

FINISH["brass"] = HONED     # W2 round 3: the ladders' hooks
FINISH["brass_dark"] = FINISH["brass_bright"] = HONED


def finish(key):
    return FINISH.get(key, MATTE)


def palette_overrides(entry, where):
    """A room entry's "palette": {key: "#RRGGBB"} (BoulleeRooms.json): its own tints for palette keys, so a colour
    tuned for one room stales only that room (the compile scripts are in every room's hash, the entry only in its own).
    Unknown keys / bad colours raise, naming the room (<where>)."""
    over = entry.get("palette", {})
    if not isinstance(over, dict):
        raise ValueError(f"{where}: palette must be an object of key: \"#RRGGBB\"")
    bad = sorted(k for k in over if k not in KEYS)
    if bad:
        raise ValueError(f"{where}: palette: unknown keys {bad}")
    for k, v in over.items():
        h = str(v)
        if len(h) != 7 or h[0] != "#" or any(c not in "0123456789abcdefABCDEF" for c in h[1:]):
            raise ValueError(f"{where}: palette {k}: not #RRGGBB: {v!r}")
    return over


def apply_palette(entry, where):
    """Applies the entry's palette overrides to KEYS (one room per compile process). Returns the keys changed."""
    over = palette_overrides(entry, where)
    for k, v in over.items():
        t = KEYS[k]
        KEYS[k] = (t[0], v.upper()) + tuple(t[2:])
    return sorted(over)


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
BAKE_ALBEDO = {"books": (0.1165, 0.0783, 0.0491)}   # round 4b atlas (gen_books.py prints it)
# W2 round 4 (§21.11): TEX_Boullee_Books is an atlas of NBANDS book rows stacked in v (gen_books.py), each BOOK_SPAN
# wide in u (tiles) and one shelf row in v, BOOK_BAND_PAD texels of copied edge rows above and below each band
BOOK_BANDS = 4
BOOK_ATLAS = 2048
BOOK_BAND_PAD = 16
BOOK_BAND_FORMAT = ["folio", "folio", "quarto", "octavo"]


def book_band_v(band):
    """(v at the board, v at the board above) of an atlas band."""
    h = BOOK_ATLAS // BOOK_BANDS
    return ((band * h + BOOK_BAND_PAD) / BOOK_ATLAS, ((band + 1) * h - BOOK_BAND_PAD) / BOOK_ATLAS)


# the books of each band as blocks along one BOOK_SPAN tile: (u0, u1 metres, top as a fraction of the row, kind 0
# upright / 1 flat stack / 2 leaning group / 3 laid on top, base fraction); written by books_layout.py --write (rerun
# whenever gen_books.py changes)
# BOOK_BLOCKS begin
BOOK_BLOCKS = [
    [
        (0.0, 0.0439, 0.923, 0, 0.0), (0.0449, 0.1152, 0.844, 0, 0.0), (0.1152, 0.1748, 0.921, 0, 0.0), (0.1748, 0.2363, 0.89, 0, 0.0),
        (0.2373, 0.29, 0.865, 0, 0.0), (0.291, 0.3438, 0.867, 0, 0.0), (0.3447, 0.3984, 0.867, 0, 0.0), (0.3994, 0.4512, 0.863, 0, 0.0),
        (0.4512, 0.502, 0.869, 0, 0.0), (0.502, 0.5537, 0.869, 0, 0.0), (0.5547, 0.6064, 0.863, 0, 0.0), (0.6074, 0.6602, 0.863, 0, 0.0),
        (0.6611, 0.7148, 0.867, 0, 0.0), (0.7158, 0.7705, 0.869, 0, 0.0), (0.7715, 0.8262, 0.865, 0, 0.0), (0.8271, 0.8818, 0.867, 0, 0.0),
        (0.8818, 0.9414, 0.765, 0, 0.0), (0.9434, 0.9854, 0.85, 0, 0.0), (0.9863, 1.0439, 0.867, 0, 0.0), (1.0449, 1.0801, 0.796, 0, 0.0),
        (1.0811, 1.1562, 0.948, 0, 0.0), (1.1572, 1.2197, 0.902, 0, 0.0), (1.4482, 1.4932, 0.758, 0, 0.0), (1.4951, 1.5361, 0.771, 0, 0.0),
        (1.5371, 1.5996, 0.769, 0, 0.0), (1.5996, 1.6758, 0.808, 0, 0.0), (1.6768, 1.7109, 0.852, 0, 0.0), (1.7119, 1.7832, 0.823, 0, 0.0),
        (1.7832, 1.8574, 0.779, 0, 0.0), (1.8584, 1.9199, 0.896, 0, 0.0), (1.9209, 1.9648, 0.873, 0, 0.0), (1.9658, 1.999, 0.94, 0, 0.0),
    ],
    [
        (0.0, 0.0693, 0.765, 0, 0.0), (0.0703, 0.1094, 0.871, 0, 0.0), (0.1104, 0.1768, 0.935, 0, 0.0), (0.1777, 0.2246, 0.969, 0, 0.0),
        (0.2256, 0.2773, 0.804, 0, 0.0), (0.2773, 0.3291, 0.808, 0, 0.0), (0.3291, 0.3799, 0.808, 0, 0.0), (0.3818, 0.4336, 0.79, 0, 0.0),
        (0.4336, 0.4844, 0.792, 0, 0.0), (0.4844, 0.5352, 0.792, 0, 0.0), (0.5361, 0.5801, 0.923, 0, 0.0), (0.5801, 0.6191, 0.923, 0, 0.0),
        (0.6191, 0.8135, 0.0, 2, 0.0), (0.8135, 0.8809, 0.823, 0, 0.0), (0.8828, 0.9521, 0.823, 0, 0.0), (0.9531, 1.0195, 0.825, 0, 0.0),
        (1.0205, 1.0889, 0.823, 0, 0.0), (1.0898, 1.1562, 0.823, 0, 0.0), (1.1582, 1.2227, 0.823, 0, 0.0), (1.2227, 1.2881, 0.827, 0, 0.0),
        (1.2891, 1.3545, 0.827, 0, 0.0), (1.3555, 1.4238, 0.827, 0, 0.0), (1.4248, 1.4932, 0.823, 0, 0.0), (1.4951, 1.5635, 0.823, 0, 0.0),
        (1.5635, 1.6299, 0.825, 0, 0.0), (1.6309, 1.6738, 0.819, 0, 0.0), (1.6748, 1.7207, 0.823, 0, 0.0), (1.7217, 1.7666, 0.819, 0, 0.0),
        (1.7676, 1.8408, 0.965, 0, 0.0), (1.8418, 1.8984, 0.823, 0, 0.0), (1.8994, 1.9551, 0.819, 0, 0.0), (1.957, 1.999, 0.819, 0, 0.0),
    ],
    [
        (0.0, 0.0469, 0.608, 0, 0.0), (0.0479, 0.0957, 0.604, 0, 0.0), (0.0957, 0.1426, 0.604, 0, 0.0), (0.1436, 0.1914, 0.604, 0, 0.0),
        (0.1924, 0.2432, 0.606, 0, 0.0), (0.2441, 0.2939, 0.608, 0, 0.0), (0.2939, 0.3242, 0.637, 0, 0.0), (0.3252, 0.3799, 0.6, 0, 0.0),
        (0.3809, 0.3945, 0.377, 0, 0.0), (0.5088, 0.5547, 0.698, 0, 0.0), (0.5557, 0.6025, 0.629, 0, 0.0), (0.6035, 0.6494, 0.629, 0, 0.0),
        (0.6504, 0.6963, 0.633, 0, 0.0), (0.6963, 0.752, 0.583, 0, 0.0), (0.752, 0.8057, 0.617, 0, 0.0), (0.8066, 0.8447, 0.585, 0, 0.0),
        (0.8457, 0.874, 0.621, 0, 0.0), (0.875, 0.9004, 0.665, 0, 0.0), (0.9023, 0.9512, 0.675, 0, 0.0), (0.9512, 1.001, 0.683, 0, 0.0),
        (1.002, 1.0303, 0.679, 0, 0.0), (1.0322, 1.0703, 0.625, 0, 0.0), (1.0713, 1.1172, 0.681, 0, 0.0), (1.1182, 1.1768, 0.635, 0, 0.0),
        (1.1777, 1.2275, 0.7, 0, 0.0), (1.2275, 1.2559, 0.577, 0, 0.0), (1.2568, 1.2891, 0.631, 0, 0.0), (1.29, 1.3408, 0.658, 0, 0.0),
        (1.3428, 1.3838, 0.6, 0, 0.0), (1.3857, 1.6914, 0.427, 1, 0.0), (1.6963, 1.7451, 0.7, 0, 0.0), (1.7461, 1.7969, 0.704, 0, 0.0),
        (1.7969, 1.8467, 0.7, 0, 0.0), (1.8477, 1.8906, 0.66, 0, 0.0), (1.8916, 1.9492, 0.598, 0, 0.0), (1.9492, 1.9727, 0.66, 0, 0.0),
        (1.9736, 1.999, 0.652, 0, 0.0),
    ],
    [
        (0.0, 0.0479, 0.529, 0, 0.0), (0.0488, 0.082, 0.475, 0, 0.0), (0.083, 0.1094, 0.552, 0, 0.0), (0.1104, 0.1348, 0.552, 0, 0.0),
        (0.1348, 0.1602, 0.552, 0, 0.0), (0.1611, 0.1865, 0.554, 0, 0.0), (0.1875, 0.2109, 0.552, 0, 0.0), (0.2119, 0.2373, 0.554, 0, 0.0),
        (0.2373, 0.2617, 0.554, 0, 0.0), (0.2627, 0.2891, 0.552, 0, 0.0), (0.2891, 0.3145, 0.546, 0, 0.0), (0.3154, 0.3418, 0.523, 0, 0.0),
        (0.3428, 0.3887, 0.54, 0, 0.0), (0.3896, 0.4346, 0.523, 0, 0.0), (0.4355, 0.459, 0.485, 0, 0.0), (0.46, 0.4795, 0.569, 0, 0.0),
        (0.4805, 0.5264, 0.456, 0, 0.0), (0.5273, 0.5684, 0.502, 0, 0.0), (0.5693, 0.6143, 0.54, 0, 0.0), (0.6143, 0.6367, 0.479, 0, 0.0),
        (0.6377, 0.6621, 0.477, 0, 0.0), (0.6631, 0.6865, 0.479, 0, 0.0), (0.6875, 0.7119, 0.481, 0, 0.0), (0.7129, 0.7363, 0.479, 0, 0.0),
        (0.7363, 0.7666, 0.504, 0, 0.0), (0.7676, 0.8115, 0.577, 0, 0.0), (0.8125, 0.8555, 0.579, 0, 0.0), (0.8359, 1.1152, 0.656, 3, 0.579),
        (0.8564, 0.9023, 0.577, 0, 0.0), (0.9033, 0.9482, 0.577, 0, 0.0), (0.9492, 0.9951, 0.577, 0, 0.0), (0.9961, 1.04, 0.577, 0, 0.0),
        (1.04, 1.084, 0.577, 0, 0.0), (1.084, 1.1279, 0.579, 0, 0.0), (1.1289, 1.1621, 0.56, 0, 0.0), (1.1631, 1.1982, 0.558, 0, 0.0),
        (1.1992, 1.2344, 0.558, 0, 0.0), (1.2363, 1.2695, 0.56, 0, 0.0), (1.2695, 1.3027, 0.558, 0, 0.0), (1.3027, 1.3379, 0.56, 0, 0.0),
        (1.3379, 1.373, 0.558, 0, 0.0), (1.374, 1.4111, 0.452, 0, 0.0), (1.4121, 1.4492, 0.452, 0, 0.0), (1.4502, 1.4873, 0.45, 0, 0.0),
        (1.4883, 1.5264, 0.452, 0, 0.0), (1.5273, 1.5566, 0.448, 0, 0.0), (1.5576, 1.582, 0.594, 0, 0.0), (1.583, 1.6084, 0.59, 0, 0.0),
        (1.7178, 1.7568, 0.594, 0, 0.0), (1.7578, 1.8057, 0.454, 0, 0.0), (1.8066, 1.8389, 0.569, 0, 0.0), (1.8389, 1.8848, 0.575, 0, 0.0),
        (1.8857, 1.9219, 0.544, 0, 0.0), (1.9229, 1.957, 0.542, 0, 0.0), (1.958, 1.9912, 0.542, 0, 0.0),
    ],
]
# BOOK_BLOCKS end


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
