"""SnowInn_v1 palette (ArtBible/Chapter6_SnowInn_Direction.md §2). Keys -> display (sRGB) colour + emission.

Vertex colour = sRGB albedo bytes (SHD_SnowInn_Compiled linearises); alpha = emission strength / EMIT_MAX (the shader
adds albedo x alpha x EMIT_MAX on top of the baked light; Cycles uses the same emission when baking).
Signal Red only on reconfigurable frames and the rotation axis disc; Japanese small objects are indigo.
"""

EMIT_MAX = 8.0

HEX = {
    # architecture
    "plaster": "#E6D8C3",       # warm ivory plaster (walls)
    "plaster_out": "#D9CDBA",   # outside plaster, a touch darker
    "wood": "#3A2A24",          # posts, nageshi, eaves (Navy-brown)
    "wood_l": "#6B4B38",        # rails, engawa boards, sills
    "wood_m": "#4E3A2E",        # ceiling coffer frames
    "dado": "#A99A90",           # 石灰泥下墙，和深木腰线分层
    "dado_seam": "#95867D",
    "work_oak": "#896747",       # 两板色的线性相对亮度差小于 10%
    "work_oak_alt": "#8D6A49",
    "work_seam": "#604B3B",
    "clerestory": "#8290A8",     # 不自发光的磨砂高窗实面
    "coffer": "#8A6A4C",        # coffer panels (review r1 P0-6: darker, apart from the plaster)
    "tatami": "#B5AE84",        # review r1 P0-6
    "heri": "#2E3326",          # tatami border cloth
    "paper": "#EFE3CE",         # shoji paper seen from inside (faint glow)
    "lattice": "#4A3426",       # shoji kumiko
    "shoji_out": "#FFC27A",     # shoji seen from outside at dusk (amber, emissive)
    "stone": "#5A5870",
    "stone_d": "#454359",
    "plinth": "#4D4A5E",
    "snow": "#ECE6F4",          # ivory snow with a violet cast (round 2: brighter)
    "snow_shade": "#D2CCE6",
    "ice": "#A9C4DE",
    "roof_edge": "#2A211D",
    # props
    "indigo": "#2F3566",        # cushions, noren, umbrellas: the chapter's "red substitute"
    "navy": "#1F2A3C",
    "amber": "#FFC27A",         # lamps (emissive)
    "ember": "#FF7A3A",
    "ash_l": "#8A8488",         # ash drifts between the coals
    "indigo_l": "#3D4C96",      # zabuton (review r1 P1-6: brighter than the noren indigo)
    "stone_l": "#76748C",       # stepping stones (review r1 P1-2: brighter than the snow's shadow)
    "ink": "#3A3640",           # the scroll's brush stroke
    "ash": "#6E6A70",
    "needle": "#1C2738",
    "bark": "#3A2A24",
    "mountain": "#3A4378",
    "water": "#24405A",
    "bamboo": "#5F6B47",
    "red": "#C8322B",           # ONLY the rotation axis bearing's ring here (door frames are gameplay renderers)
    "iron": "#2B3140",          # the bearing's hub and axle cap (navy iron)
    "brass": "#B08A4A",         # the bearing's studs and boss
    "scroll": "#E8E0CC",
    "black": "#16141C",
    # bath hall (Ch6 P2 §9 water)
    "bath_stone": "#6C6A7C",    # deck / pool walls
    "coping": "#8E8A9C",        # the stone rim round every deck top (lighter: the pool edge reads)
    "pool_tile": "#4A5E6A",     # floor = pool bottoms (cool grey-teal stone; the water darkens it with depth)
    "pool_tile2": "#4F636D",
    "hinoki": "#B48F66",        # deck boards
    "hinoki_d": "#A68259",
}

# emission strength (Cycles units) per key; everything else 0
EMIT = {
    "shoji_out": 1.6,
    "amber": 3.0,
    "ember": 3.0,
    "paper": 0.12,
}


# detail class per key (UV1.x; SHD_SnowInn_Compiled.Detail): 1 plaster, 2 tatami, 3 wood, 4 snow, 5 stone, 0 none
DETAIL = {
    "plaster": 1, "plaster_out": 1, "paper": 0,
    "tatami": 2, "dado": 1, "dado_seam": 1,
    "work_oak": 3, "work_oak_alt": 3, "work_seam": 3,
    "wood": 3, "wood_l": 3, "wood_m": 3, "coffer": 3, "bark": 3, "lattice": 3, "roof_edge": 3,
    "snow": 4, "snow_shade": 4,
    "stone": 5, "stone_d": 5, "stone_l": 5, "plinth": 5, "mountain": 5, "ash_l": 5,
    "bath_stone": 5, "coping": 5, "pool_tile": 5, "pool_tile2": 5, "hinoki": 3, "hinoki_d": 3,
}


def detail(key):
    return DETAIL.get(key, 0)


def srgb(key):
    h = HEX[key].lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))


def emit(key):
    return EMIT.get(key, 0.0)


def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def linear(key):
    return tuple(lin(c) for c in srgb(key))
