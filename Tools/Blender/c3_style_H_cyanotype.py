"""Chapter 3 art direction CONCEPT, round 4 — H: CYANOTYPE / ARCHITECT'S BLUEPRINT. Concept render only, not the
Unity pipeline.

Picture language: the whole frame is Prussian-blue sun-print paper (uneven exposure, paper fibre) and the room is
drawn on it in white technical line: line-weight hierarchy, construction lines running past the corners, dimension
chains in millimetres, section hatching on cut wall thickness, 45-degree hatching for cast shadows, a title block.
Tone comes only from line density and pale washes. The single colour is a red-pencil correction: H-1's frame and the
floor sensor. The H-2 membrane is the brightest pure white on the sheet; the sun shaft is a translucent white wedge
with dashed ray lines.

Same room / cameras / buffers as G (c3_style_G_room.py); the drawing is composed in c3_style_H_post.py.

Headless:  Blender -b --factory-startup -P Tools/Blender/c3_style_H_cyanotype.py -- <shot 1|2> <out.png> [--preview]
"""
import os
import sys

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import c3_style_G_room as room  # noqa: E402

# Only the buffers matter for H (albedo is unused by the post); a neutral palette keeps the albedo pass harmless.
PALETTE = {k: "#808080" for k in (
    "wall_n", "wall_side", "dado", "floor_a", "floor_b", "ceiling", "beam", "cut", "red", "frame", "plate", "letter",
    "seal", "seal_line", "membrane", "exit", "exit_letter", "sensor_base", "sensor_ring", "sensor_eye", "crate",
    "crate_band", "bench", "bench_leg", "pot", "leaves", "lamp", "sand", "mesa", "mesa_b", "mesa_cap", "mesa_far")}
PALETTE["membrane"] = "#FFFFFF"

room.run("H", PALETTE, os.path.join(os.path.dirname(os.path.abspath(__file__)), "c3_style_H_post.py"))
