"""Chapter 3 comic (ligne claire, concept G) palette for the comic room compiler.

Colours are display (sRGB) hex values, from Tools/Blender/c3_style_G_ligneclaire.py where the concept has them
(ArtBible/Chapter3_Comic_Direction.md). Rotating cubes use the same face colours as the other rooms (N / S cream, E / W sky blue); a turned room is read
from its structure (checker floor face, dado, painted beam stripes, one poster), not from extra hues.

Every key has an outline id (1..31): the Unity comic edge pass draws an ink line wherever the id changes between two
neighbouring pixels at the same depth (colour boundaries), so neighbouring regions must have different ids.
"""

PAL = {
    # room faces (interior). Non-rotating rooms: N / S cream family, E / W sky blue (the concept).
    "wall_n": "#F3E6C4",      # cream (concept North wall)
    "wall_s": "#F3E6C4",      # cream (Comic_v1 / the concept's warm walls; peach read as mauve in shade)
    "wall_e": "#AED8EA",      # sky blue (concept side walls)
    "wall_w": "#AED8EA",
    # rotating cube (Comic_v3, user 2026-11-13: six face colours were too rich): the same concept palette as every
    # other room of the chapter. Orientation comes from structure, not hues: the initial floor face is the checker,
    # the dado runs only along the four initial walls, the initial ceiling carries flat painted beam stripes.
    "rot_n": "#F3E6C4",       # cream
    "rot_s": "#F3E6C4",       # cream
    "rot_e": "#AED8EA",       # sky blue
    "rot_w": "#AED8EA",       # sky blue
    "rot_c": "#F6EED6",       # = ceiling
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
    # decorative floor furniture "crates" look: since 2026-11-17 a painted cupboard (review item 6: the old orange
    # crate stacks were the puzzle box's colour and players pushed them). Never the puzzle box's #D99A4E.
    "crate": "#5BA3B5",       # cupboard paint (teal blue)
    "crate_band": "#2F6F86",  # door panels / plinth
    "shelf": "#B8743C",
    "lamp": "#3E9E9A",
    "lamp_in": "#FFF3B8",
    "leaves": "#6FAE4E",
    "leaves_b": "#5E9A42",
    "pot": "#D9733F",
    "pot_teal": "#2F7F86",    # floor plant pot (concept G_1 / G_2)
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

# Per-wing themes (2026-11-17, chapter 3 review item 7: "every room looks the same"). A level's rooms take the theme
# of its part of the chapter, picked from the level id (Level_C3_<part><n>_...). Only existing keys are overridden,
# so outline ids are unchanged. All stay bright (user 2026-11-13: keep the cheerful palette, do not mute it). The wings
# with the light beam (B, finale) use cool walls: the yellow beam is the complement and reads as the clearest thing.
THEMES = {
    # teaching (FOLD): the concept palette above
    "T": {},
    # wing A (dual-axis cubes): peach cream and mint, coral dado, teal checker
    "A": {"wall_n": "#F7DFC8", "wall_s": "#F7DFC8", "wall_e": "#BFE5CC", "wall_w": "#BFE5CC",
          "rot_n": "#F7DFC8", "rot_s": "#F7DFC8", "rot_e": "#BFE5CC", "rot_w": "#BFE5CC",
          "dado": "#E07A5F", "floor_a": "#4FA59B", "floor_b": "#CDEBE2", "ext_base": "#E07A5F"},
    # wing B (light beams): periwinkle and cornflower, indigo dado, blue checker
    "B": {"wall_n": "#E3E8F6", "wall_s": "#E3E8F6", "wall_e": "#9DC0E6", "wall_w": "#9DC0E6",
          "rot_n": "#E3E8F6", "rot_s": "#E3E8F6", "rot_e": "#9DC0E6", "rot_w": "#9DC0E6",
          "dado": "#3D5A99", "floor_a": "#6F8BCB", "floor_b": "#D8DEF0", "ext_base": "#3D5A99"},
    # wing C (cut): warm cream and rose, plum dado, lime checker
    "C": {"wall_n": "#F7EAD6", "wall_s": "#F7EAD6", "wall_e": "#EDC3D6", "wall_w": "#EDC3D6",
          "rot_n": "#F7EAD6", "rot_s": "#F7EAD6", "rot_e": "#EDC3D6", "rot_w": "#EDC3D6",
          "dado": "#8E5BA6", "floor_a": "#B9CF5E", "floor_b": "#EEF2CC", "ext_base": "#8E5BA6"},
    # finale (sun x everything): lavender walls, coral dado, ochre checker
    "F": {"wall_n": "#ECE6F6", "wall_s": "#ECE6F6", "wall_e": "#BDB5E8", "wall_w": "#BDB5E8",
          "rot_n": "#ECE6F6", "rot_s": "#ECE6F6", "rot_e": "#BDB5E8", "rot_w": "#BDB5E8",
          "dado": "#E07A5F", "floor_a": "#F0B054", "floor_b": "#F8E4BA", "ext_base": "#E07A5F"},
}


def theme_of(level_id):
    """'T' / 'A' / 'B' / 'C' / 'F' for chapter 3 levels (Level_C3_<part><n>_...), 'T' for anything else."""
    parts = level_id.split("_")
    if len(parts) >= 3 and parts[1] == "C3" and parts[2][:1] in THEMES:
        return parts[2][:1]
    return "T"


def apply_theme(level_id):
    """Overrides PAL in place with the level's theme (call once, before anything reads a colour)."""
    for k, v in THEMES[theme_of(level_id)].items():
        assert k in PAL, f"theme key {k} is not a palette key"
        PAL[k] = v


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
    "pot_teal": ID["pipe"],   # floor pots never touch the high pipe run
})
assert max(ID.values()) <= 31, "outline ids are 1..31"
for k in PAL:
    assert k in ID, f"palette key {k} has no outline id"

# Shade depth per key (vertex colour alpha in the export; missing = 1, the full shade step). The shade tone is
# albedo x lerp(1, _ShadeMul, depth): still exactly one shade step, derived from the lit colour like every other
# prop, but shallower where a saturated mid-tone would darken to near-brown. Crates (Comic_v4 polish, 2026-11-13):
# the full step turned the #D99A4E wood into #AB7B47 brown on the shaded side of a corner stack.
SHADE_DEPTH = {
    "crate": 0.5,
    "crate_band": 0.5,
}

# Surface modes (UV1.y in the export): how the Unity shader lights a face.
BAKED = 0      # lit / shade from the baked light mask (room-fixed key + lamp)
UNLIT = 1      # always the lit tone (plates, sky, lamp bulb)
WORLD = 2      # lit / shade from the world key light direction (outside of the room box)


def rgb(key):
    h = PAL[key].lstrip("#")
    return tuple(int(h[i:i + 2], 16) / 255.0 for i in (0, 2, 4))
