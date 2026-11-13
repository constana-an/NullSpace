"""Chapter 3 art direction CONCEPT, round 4 — G: LIGNE CLAIRE (Franco-Belgian clear-line comic, after Hergé, Moebius,
Joost Swarte). Concept render only, not the Unity pipeline.

Picture language: one uniform black contour on every silhouette, crease and material boundary; flat colour fills
with exactly one shade step; cast shadows as flat hard-edged shapes; bright warm palette (sky blue, ochre, cream,
teal); printed-paper feel. The sun shaft is a flat pale-yellow wedge with its own outline, the way a comic panel
draws light. Through the West window: a flat Moebius-like desert with stepped mesas.

The Blender part only renders flat buffers (see c3_style_G_room.py); the look is composed in
Tools/Blender/c3_style_G_post.py.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_G_ligneclaire.py -- <shot 1|2> <out.png> [--preview]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c3_style_G_room as room  # noqa: E402

PALETTE = {
    "wall_n": "#F3E6C4",      # cream
    "wall_side": "#AED8EA",   # sky blue
    "dado": "#3E9E9A",        # teal band
    "floor_a": "#E3A94B",     # ochre
    "floor_b": "#F1DCAA",     # pale ochre
    "ceiling": "#F6EED6",
    "beam": "#C98A42",
    "cut": "#E8D3A2",
    "red": "#D0352C",         # THE accent
    "frame": "#27406F",       # navy (fixed frames, mullions)
    "plate": "#FBF5E4",
    "letter": "#1E2846",
    "seal": "#E9C98C",
    "seal_line": "#C9A266",
    "membrane": "#FFFCEB",
    "exit": "#2F8F83",
    "exit_letter": "#FBF5E4",
    "sensor_base": "#27406F",
    "sensor_ring": "#F2C53D",
    "sensor_eye": "#FFF3B8",
    "crate": "#D99A4E",
    "crate_band": "#8E5A2E",
    "bench": "#B8743C",
    "bench_leg": "#27406F",
    "pot": "#3E9E9A",
    "leaves": "#6FAE4E",
    "lamp": "#3E9E9A",
    "sand": "#F1B57A",
    "mesa": "#D9733F",
    "mesa_b": "#C9603A",
    "mesa_cap": "#E9A06A",
    "mesa_far": "#C7A2C2",
}

room.run("G", PALETTE, os.path.join(os.path.dirname(os.path.abspath(__file__)), "c3_style_G_post.py"))
