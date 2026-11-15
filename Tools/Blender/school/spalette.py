"""School_v1 palette: textures (id, file, metres per repeat, mean albedo for the bake's bounce light) and tints.

Tints are sRGB hex; the shader multiplies texture x tint (both linearised). Texture ids are the order of TEXTURES and
must match SHD_School_Compiled (_Tex0 .. _Tex6) and SchoolLevelStyle.TextureNames.
"""

TEXTURES = [   # (name, metres per repeat, mean sRGB grey of the texture for the bake's bounce albedo)
    ("Terrazzo", 1.6, 0.66),
    ("Plaster", 2.0, 0.90),
    ("DadoPaint", 1.5, 0.92),
    ("FacadeTile", 1.2, 0.88),
    ("Ceiling", 2.0, 0.93),
    ("DeskWood", 1.0, 0.70),
    ("Blackboard", 4.0, 0.25),
]
TEX = {name: i for i, (name, _, _) in enumerate(TEXTURES)}
FLAT = 7   # no texture: tint only

BAKED, EMISSIVE, UNLIT = 0, 1, 2   # surface modes (UV2.y): baked light / glows / sky & far things


def srgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def lin(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


# Dado colour per storey (contract: each floor its own dado; the user picks a set from the swatch sheet).
# Set A (default): the concept's green on 5F, then calm institutional paints.
DADO_SETS = {
    "A": {1: "#7E9AAE", 2: "#C9A66B", 3: "#8FA87A", 4: "#B98378", 5: "#5F9E80"},   # blue-grey, ochre, sage, brick pink, green
    "B": {1: "#6E8FA8", 2: "#6FA39A", 3: "#5F9E80", 4: "#8C9A6A", 5: "#A88E6A"},   # cool -> warm: steel blue .. teal .. green .. olive .. tan
    "C": {1: "#4F7FA6", 2: "#D0A548", 3: "#5F9E80", 4: "#C26A55", 5: "#7D6FA0"},   # strong: blue, yellow, green, red-brown, violet
}
DADO_SET = "A"
DADO_LINE_DARKEN = 0.55

KEYS = {
    # key: (texture id, sRGB tint)
    "terrazzo": (TEX["Terrazzo"], "#E4E0D6"),
    "brass": (FLAT, "#8A7650"),
    "plaster": (TEX["Plaster"], "#FFFFFF"),
    "reveal": (TEX["Plaster"], "#F2EFE8"),
    "ceiling": (TEX["Ceiling"], "#FFFFFF"),
    "skirting": (FLAT, "#3E4A46"),
    "steel": (FLAT, "#6F9F94"),          # painted steel window frames (concept #7FA9A0, a touch deeper)
    "sill": (TEX["Terrazzo"], "#D8D3C6"),
    "frosted": (FLAT, "#DCE4E2"),
    "coping": (TEX["Terrazzo"], "#CFCBC0"),
    "facade": (TEX["FacadeTile"], "#FFFFFF"),
    "facade_band": (FLAT, "#C9CCC8"),
    "board": (TEX["Blackboard"], "#FFFFFF"),
    "board_frame": (FLAT, "#8E9A9A"),
    "chalk": (FLAT, "#E8E6DE"),
    "motto": (FLAT, "#8A3B2A"),          # school motto letters: deep brown-red (the signal red is for doors only)
    "clock_face": (FLAT, "#F3F1EA"),
    "clock_rim": (FLAT, "#2A2D30"),
    "notice": (FLAT, "#C7B48E"),         # cork notice board
    "notice_frame": (FLAT, "#6B5442"),
    "paper": (FLAT, "#F5F2E8"),
    "lamp_body": (FLAT, "#E9E9E4"),
    "lamp_rod": (FLAT, "#9A9A96"),
    "tube": (FLAT, "#F7FAFF"),           # emissive
    "exit_green": (FLAT, "#1FA457"),     # emissive
    "exit_white": (FLAT, "#F4FFF6"),     # emissive
    "outer": (TEX["FacadeTile"], "#F4F2EC"),
    "roof": (FLAT, "#9C9890"),
    "ground": (FLAT, "#9A968C"),
    "courtyard": (TEX["Terrazzo"], "#BDB7AA"),
    "grass": (FLAT, "#6E8F4A"),
    "track": (FLAT, "#B5523F"),
    "lane": (FLAT, "#EDEBE4"),
    "glass_blue": (FLAT, "#6F9DB8"),
    "glass_dark": (FLAT, "#4E6E80"),
    "trunk": (FLAT, "#6A5A48"),
    "leaf": (FLAT, "#5E7F3E"),
    "wall_grey": (FLAT, "#B8B4AA"),
    "far_block": (FLAT, "#D9D2C4"),
    "far_block2": (FLAT, "#C9BFAE"),
    "far_window": (FLAT, "#7F8C93"),
}


def dado(floor_no, dado_set=None):
    return srgb(DADO_SETS[dado_set or DADO_SET][floor_no])


def dado_line(floor_no, dado_set=None):
    return tuple(c * DADO_LINE_DARKEN for c in dado(floor_no, dado_set))


def tint(key):
    if isinstance(key, tuple):   # ("rgb", (r, g, b), tex)
        return key[1]
    return srgb(KEYS[key][1])


def tex(key):
    if isinstance(key, tuple):
        return key[2]
    return KEYS[key][0]


def albedo_linear(key):
    """Bounce albedo (linear) = tint x texture mean."""
    t = tex(key)
    m = TEXTURES[t][2] if t < len(TEXTURES) else 1.0
    return tuple(c * m for c in lin(tint(key)))


def metres(texture_id):
    return TEXTURES[texture_id][1] if texture_id < len(TEXTURES) else 1.0
