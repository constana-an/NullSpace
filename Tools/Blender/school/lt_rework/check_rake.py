"""Blender-only geometric checks for Lecture.blend. Does not test Unity physics."""
import json
from pathlib import Path
import bpy
from mathutils import Vector

scene = bpy.context.scene
graph = bpy.context.evaluated_depsgraph_get()
out = Path(bpy.data.filepath).parent / "section.json"
data = {}
seats = next(c for c in scene.collection.children if c.name.startswith("03 "))
data["seats"] = sum(o.name.split(".")[0] == "Seat" for o in seats.objects)
assert data["seats"] == 32


def ray(p, d, distance):
    hit, point, _, _, obj, _ = scene.ray_cast(graph, Vector(p), Vector(d).normalized(), distance=distance)
    return (obj.name, tuple(round(f, 4) for f in point)) if hit else None


for x, z, name in [(-2.5, 5.2, "U"), (2., 1.1, "F")]:
    hits = [ray((x+i, 3.51, z+j), (0, 1, 0), .67)
            for i in (-1., 0, 1.) for j in (-1., 0, 1.)]
    assert not any(hits), (name, hits)
    data[name+"_open_samples"] = len(hits)
# GDD Zone_C_v0.2 beam seed, converted to local Blender coordinates.
data["beam_obstruction"] = ray((2.2374, 1.4249, 7.8752), (.5, .5, -1), 4.4)
assert data["beam_obstruction"] is None, data["beam_obstruction"]
data["treads_m"] = []
for i in range(8):
    x = -3.40 if i == 7 else -.90-(2.05/7)*(i+.5)
    line = [ray((x, y, 3.15), (0, 0, -1), 3.2) for y in (-.7, -.3, .3, .7)]
    assert all(hit and abs(hit[1][2]-.15*(i+1)) < .001 for hit in line), line
    data["treads_m"].append(line[0][1][2])

# Axis-aligned bounding boxes at the three centre poses, checking the new seating only.
bounds = []
for obj in seats.objects:
    corners = [obj.matrix_world @ Vector(p) for p in obj.bound_box]
    bounds.append([(min(axis), max(axis)) for axis in zip(*corners)])
data["min_gap_to_seating_m"] = {}
for pose, center, half in [
        ("20", (-2.95,0,3.85), (.9,.35,.35)),
        ("11", (0,-2.95,3.85), (.35,.9,.35)),
        ("0", (0,0,.9), (.35,.35,.9))]:
    gap = min(max(max(a-c-h, c-h-b) for (a,b), c,h in zip(bb,center,half)) for bb in bounds)
    data["min_gap_to_seating_m"][pose] = round(gap, 4)
    assert gap > .40, (pose, gap)

with out.open("x") as f:
    json.dump(data, f, indent=2)
print(data)
