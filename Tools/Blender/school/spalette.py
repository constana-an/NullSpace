"""School_v1 palette: textures (id, file, metres per repeat, mean albedo for the bake's bounce light) and tints.

Tints are sRGB hex; the shader multiplies texture x tint (both linearised). Texture ids are the order of TEXTURES and
must match SHD_School_Compiled (_Tex0 .. _Tex6) and SchoolLevelStyle.TextureNames.
"""

TEXTURES = [   # (name, metres per repeat, mean sRGB grey of the texture for the bake's bounce albedo)
    ("Terrazzo", 1.1, 0.66),   # 1.1 not 1.0: the brass grid is 1 m, so tiles do not repeat cell by cell
    ("Plaster", 2.0, 0.90),
    ("DadoPaint", 1.5, 0.92),
    ("FacadeTile", 1.2, 0.88),
    ("Ceiling", 2.0, 0.93),
    ("DeskWood", 1.0, 0.76),
    ("Blackboard", 4.0, 0.25),
]
TEX = {name: i for i, (name, _, _) in enumerate(TEXTURES)}
FLAT = 7   # no texture: tint only

# surface modes (UV2.y): light-map / glows / far things (hazed) / sky dome / light baked per vertex (fine parts)
BAKED, EMISSIVE, UNLIT, SKY, VERTEX = 0, 1, 2, 3, 4


def srgb(h):
    h = h.lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255 for i in (0, 2, 4))


def lin(c):
    return tuple(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4 for x in c)


# Dado colour per storey (contract: each floor its own dado; the user picks a set from the swatch sheet).
# Set A (default): the concept's green on 5F, then calm institutional paints.
DADO_SETS = {
    "A": {1: "#7E9AAE", 2: "#C9A66B", 3: "#8FA87A", 4: "#B98378", 5: "#5F9E80"},   # director 2026-11-15: set A (blue-grey, ochre, sage, brick pink, green)
    "B": {1: "#6E8FA8", 2: "#6FA39A", 3: "#5F9E80", 4: "#8C9A6A", 5: "#A88E6A"},   # cool -> warm: steel blue .. teal .. green .. olive .. tan
    "C": {1: "#4F7FA6", 2: "#D0A548", 3: "#5F9E80", 4: "#C26A55", 5: "#7D6FA0"},   # strong: blue, yellow, green, red-brown, violet
}
DADO_SET = "A"
DADO_LINE_DARKEN = 0.55

KEYS = {
    # key: (texture id, sRGB tint)
    "terrazzo": (TEX["Terrazzo"], "#F0EEE8"),
    "brass": (FLAT, "#8A7650"),
    "plaster": (TEX["Plaster"], "#FFFFFF"),
    "reveal": (TEX["Plaster"], "#F2EFE8"),
    "ceiling": (TEX["Ceiling"], "#E6E5E0"),      # distemper a shade below the walls, so the ceiling reads as a plane
    "skirting": (FLAT, "#3E4A46"),
    "steel": (FLAT, "#6F9F94"),          # painted steel window frames (concept #7FA9A0, a touch deeper)
    "sill": (TEX["Terrazzo"], "#D8D3C6", 0.45),
    "frosted": (FLAT, "#DCE4E2"),
    "coping": (TEX["Terrazzo"], "#CFCBC0", 0.45),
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
    "stand_panel": (FLAT, "#C6D0C2"),   # 503 display stand: pale grey-green painted board
    "paper": (FLAT, "#F5F2E8"),
    "desk_wood": (TEX["DeskWood"], "#FFFFFF"),     # light honey wood (the texture carries the colour)
    "desk_box": (TEX["DeskWood"], "#EBD9C0"),
    "desk_steel": (FLAT, "#4E7268"),               # painted steel tube, the concept's green
    "rubber": (FLAT, "#2B2B2A"),
    "podium_top": (TEX["DeskWood"], "#D9B48C"),
    "podium_nosing": (TEX["DeskWood"], "#C9A078"),
    "podium_side": (FLAT, "#6E5A48"),
    "nosing": (FLAT, "#A9AEAC"),
    "lectern": (TEX["DeskWood"], "#DDB48A"),
    "lectern_top": (TEX["DeskWood"], "#EFD2AC"),
    "lectern_trim": (TEX["DeskWood"], "#CFA378"),
    "chalk_box": (FLAT, "#C9B48A"),
    "felt": (FLAT, "#3A3F4A"),
    "lab_door": (FLAT, "#EDEDE6"),
    "cabinet_back": (FLAT, "#E4E2D6"),
    "bottle_green": (FLAT, "#5C8A6A"),
    "bottle_cap": (FLAT, "#33302C"),
    "sash": (FLAT, "#7FA9A0"),
    "handle": (FLAT, "#2F3533"),
    "clock_tick": (FLAT, "#1F2224"),
    "alu": (FLAT, "#B9BEBD"),
    "eraser_wood": (TEX["DeskWood"], "#D9B48C"),
    "lectern_line": (FLAT, "#5B4636"),
    "lectern_dark": (FLAT, "#3A2E26"),
    "lab_cab": (FLAT, "#E2E2DA"),
    "lab_plinth": (FLAT, "#3A3F3E"),
    "lab_top": (FLAT, "#24282B"),
    "lab_sink": (FLAT, "#C4CACA"),
    "cabinet": (FLAT, "#C8CCC4"),
    "cabinet_door": (FLAT, "#BCC1B8"),
    "cab_glass": (FLAT, "#8DA3A5"),
    "bottle_brown": (FLAT, "#7A5030"),
    "bottle_clear": (FLAT, "#D8E2E0"),
    "bottle_blue": (FLAT, "#4F7894"),
    "chalk_yellow": (FLAT, "#F1DB7A"),
    "chalk_pink": (FLAT, "#E9A6B4"),
    "chalk_blue": (FLAT, "#9CC8E4"),
    "slogan_board": (FLAT, "#6E2A25"),     # wine red (not the gameplay signal red)
    "slogan_gold": (FLAT, "#D8B45A"),
    "plaque": (FLAT, "#F3F1EA"),
    "plaque_text": (FLAT, "#7A2A22"),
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
    "leaf2": (FLAT, "#6F9048"),
    "leaf3": (FLAT, "#4E7038"),
    "far_band": (FLAT, "#B9B2A4"),
    "door_wood": (FLAT, "#7A5236"),
    "wall_grey": (FLAT, "#B8B4AA"),
    "far_block": (FLAT, "#D9D2C4"),
    "far_block2": (FLAT, "#C9BFAE"),
    "far_window": (FLAT, "#9AA3A6"),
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


def metres_for(key):
    """Metres per texture repeat for a key: the key's own override (fine terrazzo on copings / sills) or the texture's."""
    if not isinstance(key, tuple) and len(KEYS[key]) > 2:
        return KEYS[key][2]
    return metres(tex(key))
