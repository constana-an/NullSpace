"""用 Unity 导出的实际烘焙遮挡网格检查大厅直射光；在 Blender 后台执行。
Blender -b -P trace_review3_hall.py -- HallBakeInput.json
"""
from collections import Counter
import json
import sys
from mathutils import Vector
from mathutils.bvhtree import BVHTree

with open(sys.argv[sys.argv.index("--") + 1]) as src:
    j = json.load(src)
assert j["room"] == "Room_HALL" and j["keepDirectSun"]
vertices, faces = [], []
for group in j["occluders"]:
    v = group["v"]
    for i in range(0, len(v), 9):
        n = len(vertices)
        vertices.extend(tuple(v[k:k+3]) for k in range(i,i+9,3))
        faces.append((n+2,n+1,n))
tree = BVHTree.FromPolygons(vertices, faces, all_triangles=True)
sun = Vector(j["sun"]["toSun"])
hits, other, counts = [], [], Counter()
for ix in range(119):
    x = -11.8 + 0.2*ix
    for iz in range(159):
        z = -15.8 + .2*iz
        if tree.ray_cast(Vector((x, -29.95, z)), sun, 200)[0] is not None:
            continue
        at_wall = (12.0-x)/sun.x
        wy = .05 + at_wall*sun.y
        wz = z + at_wall*sun.z
        apertures = (-13.5, -9.25, -5.0, -.75)
        pane = next((i for i,c in enumerate(apertures) if 5.24 < wy < 7.85 and abs(wz-c)<1.4), None)
        if pane is None:
            other.append((x,z))
        else:
            hits.append((x,z))
            counts[pane + 1] += 1
bounds = lambda pts: [[round(min(a),3), round(max(a),3)] for a in zip(*pts)]
central = [v for v in hits if -4 <= v[0] <= 4]
print("HALL_OPTICS", json.dumps(dict(hash=j["hash"], toSun=j["sun"]["toSun"], samples=119*159,
    window_hits=len(hits), central_hits=len(central), central_x=[-4,4], other_hits=len(other),
    per_aperture=dict(counts), footprint_xz=bounds(hits), central_footprint_xz=bounds(central),
    other_footprint_xz=bounds(other), area_m2=round(len(hits)*.04,2))))
