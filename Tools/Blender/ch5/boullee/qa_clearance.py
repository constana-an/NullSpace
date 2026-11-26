"""Measure compiled Boullee art clearance in room-local metres."""

import argparse
from collections import defaultdict
from itertools import product
import json
import math
import os
from pathlib import Path
import sys
import traceback

import bpy
from mathutils.kdtree import KDTree
import numpy as np

HERE = Path(__file__).resolve().parent
ROOT = HERE.parents[3]
PROJECT = ROOT / "Assets/_Project"

sys.path.insert(0, str(HERE))
sys.dont_write_bytecode = True
from bshapes import Room, _u2b  # noqa: E402


def mesh_samples(obj):
    mesh = obj.data
    vertices = np.empty((len(mesh.vertices), 3), dtype=np.float32)
    mesh.vertices.foreach_get("co", vertices.ravel())
    matrix = np.asarray(obj.matrix_world, dtype=np.float64)
    vertices = vertices @ matrix[:3, :3].T + matrix[:3, 3]
    if not mesh.polygons:
        return vertices

    # Area-weight the triangle centres to get one centroid per FBX polygon.
    mesh.calc_loop_triangles()
    triangles = mesh.loop_triangles
    indices = np.empty((len(triangles), 3), dtype=np.int32)
    faces = np.empty(len(triangles), dtype=np.int32)
    triangles.foreach_get("vertices", indices.ravel())
    triangles.foreach_get("polygon_index", faces)
    a, b, c = vertices[indices.T]
    weights = np.linalg.norm(np.cross(b - a, c - a), axis=1)
    face_count = len(mesh.polygons)
    areas = np.bincount(faces, weights=weights, minlength=face_count)
    centers = (a + b + c) / 3
    sums = np.column_stack([
        np.bincount(faces, weights=weights * coord, minlength=face_count)
        for coord in centers.T
    ])
    valid = areas > 0
    sums[valid] /= areas[valid, None]
    for i in np.flatnonzero(~valid):
        sums[i] = vertices[list(mesh.polygons[i].vertices)].mean(axis=0)
    return np.vstack((vertices, sums))


def scene_samples():
    shell = bpy.data.objects.get("Shell")
    if shell is None or shell.type != "MESH" or not shell.data.vertices:
        raise ValueError("Missing or empty Shell mesh")
    parts = [obj for obj in bpy.data.objects
             if obj.type == "MESH" and obj.name.startswith(("Stone_", "Conceal_"))]
    objects = [shell, *parts]
    samples = [mesh_samples(obj) for obj in objects]
    return (np.concatenate(samples), np.repeat(np.arange(len(objects)), [len(p) for p in samples]),
            [obj.name for obj in objects])


def clearance(pts, room):
    x, y, z = pts.T
    depth = np.minimum(np.minimum(room.sx / 2 - np.abs(x), room.sy / 2 - np.abs(y)), z)
    if room.ceiling:
        np.minimum(depth, room.H - z, out=depth)
    np.maximum(depth, 0, out=depth)

    surface = np.zeros(len(pts))
    for fixture in room.fixtures:
        if fixture["type"] != "Block":
            continue
        center = np.asarray(_u2b(fixture["center"]), dtype=np.float64)
        half = np.asarray(_u2b(fixture["size"]), dtype=np.float64) / 2
        delta = np.abs(pts - center) - half
        distance = np.linalg.norm(np.maximum(delta, 0), axis=1)
        np.minimum(depth, distance, out=depth)

        top = center[2] + half[2]
        above = (delta[:, 0] <= 0) & (delta[:, 1] <= 0) & (z >= top)
        surface[above] = np.maximum(surface[above], top)
    return depth, z - surface


def door_mask(pts, room, margin):
    mask = np.zeros(len(pts), dtype=bool)
    for wall in dict.fromkeys(door["wall"] for door in room.doors if door["wall"] != "Ceiling"):
        origin, along, normal, _ = room.wall_frame(wall)
        relative = pts - np.asarray(origin)
        u = relative @ np.asarray(along)
        inward = relative @ -np.asarray(normal)
        inside = (inward >= 0) & (inward <= margin)
        z = pts[:, 2]
        for u0, u1, z0, z1, _ in room.door_holes(wall):
            mask |= (inside & (u >= u0 - margin) & (u <= u1 + margin)
                     & (z >= z0 - margin) & (z <= z1 + margin))
    x, y, z = pts.T
    for x0, x1, y0, y1, _ in room.hatches():
        mask |= ((x >= x0 - margin) & (x <= x1 + margin)
                 & (y >= y0 - margin) & (y <= y1 + margin)
                 & (z >= room.H - margin) & (z <= room.H))
    return mask


def cluster_members(pts):
    """Connected components of the graph of sample pairs at most 0.5 m apart."""
    radius = 0.5
    cell_size = radius / math.sqrt(3)
    cells = {}
    for i, key in enumerate(np.floor(pts / cell_size).astype(int).tolist()):
        cells.setdefault(tuple(key), []).append(i)

    # Each cell is a clique. Its neighbours only join when a pair is within reach.
    # Only one of each pair of offsets needs checking.
    offsets = [offset for offset in product(range(-2, 3), repeat=3)
               if offset > (0, 0, 0) and sum(max(abs(d) - 1, 0)**2 for d in offset) < 3]
    parent = {key: key for key in cells}
    coords = pts.tolist()
    trees = {}

    def find(key):
        while parent[key] != key:
            parent[key] = parent[parent[key]]
            key = parent[key]
        return key

    for key, members in cells.items():
        for dx, dy, dz in offsets:
            neighbor = (key[0] + dx, key[1] + dy, key[2] + dz)
            others = cells.get(neighbor)
            if others is None:
                continue
            root, other_root = find(key), find(neighbor)
            if root == other_root:
                continue
            tree_key, target, query = (key, members, others)
            if len(others) > len(members):
                tree_key, target, query = neighbor, others, members
            if tree_key not in trees:
                tree = KDTree(len(target))
                for i in target:
                    tree.insert(coords[i], i)
                tree.balance()
                trees[tree_key] = tree
            tree = trees[tree_key]
            if any(tree.find(coords[i])[2] <= radius for i in query):
                parent[other_root] = root

    groups = defaultdict(list)
    for key, members in cells.items():
        groups[find(key)].extend(members)
    return groups.values()


def evaluate(room, tol, reach, margin):
    pts, object_ids, names = scene_samples()
    depth, height = clearance(pts, room)
    doors = door_mask(pts, room, margin)
    intrusions = (depth > tol) & (height <= reach) & ~doors
    points = pts[intrusions]
    depths = depth[intrusions]
    objects = object_ids[intrusions]

    clusters = []
    for members in cluster_members(points):
        cluster = points[members]
        clusters.append({
            "objects": sorted(names[i] for i in np.unique(objects[members])),
            "bbox_min": cluster.min(axis=0).tolist(),
            "bbox_max": cluster.max(axis=0).tolist(),
            "max_depth": float(depths[members].max()),
            "sample_count": len(members),
        })
    clusters.sort(key=lambda c: (-c["max_depth"], -c["sample_count"], c["bbox_min"], c["objects"]))
    return {
        "total_samples": len(pts),
        "door_samples": int(doors.sum()),
        "max_depth": clusters[0]["max_depth"] if clusters else 0.0,
        "clusters": clusters,
    }


def print_result(level_id, room_id, result):
    clusters = result["clusters"]
    print(f"CLEARANCE {level_id}/{room_id}: {len(clusters)} intrusion cluster(s), "
          f"max depth {result['max_depth']:.4f} m, {result['door_samples']} door samples skipped, "
          f"{result['total_samples']} samples")
    for i, cluster in enumerate(clusters, 1):
        lo = ", ".join(f"{v:.2f}" for v in cluster["bbox_min"])
        hi = ", ".join(f"{v:.2f}" for v in cluster["bbox_max"])
        print(f"  cluster {i}: {', '.join(cluster['objects'])}, bbox ({lo}) to ({hi}), "
              f"max depth {cluster['max_depth']:.4f} m, {cluster['sample_count']} samples")


def run_selftest():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    room = Room({
        "roomId": "SelfTest",
        "size": {"x": 10, "y": 4, "z": 8},
        "ceiling": True,
        "fixtures": [{
            "id": "Block_01", "type": "Block",
            "center": {"x": 2, "y": 0.5, "z": 1},
            "size": {"x": 2, "y": 1, "z": 2},
        }],
    })
    quads = [
        [(-0.2, -3.95, 0.9), (0.2, -3.95, 0.9), (0.2, -3.95, 1.1), (-0.2, -3.95, 1.1)],
        [(1.5, 0.5, 1.005), (2.5, 0.5, 1.005), (2.5, 1.5, 1.005), (1.5, 1.5, 1.005)],
        [(-0.5, 0, 3.9), (0.5, 0, 3.9), (0.5, 0, 3.95), (-0.5, 0, 3.95)],
        [(-1, -1, 0), (1, -1, 0), (1, 1, 0), (-1, 1, 0)],
    ]
    mesh = bpy.data.meshes.new("Shell")
    mesh.from_pydata([(x - 1, y, z) for quad in quads for x, y, z in quad], [],
                     [tuple(range(i, i + 4)) for i in range(0, 16, 4)])
    shell = bpy.data.objects.new("Shell", mesh)
    bpy.context.scene.collection.objects.link(shell)
    shell.location.x = 1
    bpy.context.scene.collection.objects.link(bpy.data.objects.new("Opening_Test", mesh))
    bpy.context.view_layer.update()

    result = evaluate(room, tol=0.01, reach=3.0, margin=0.6)
    assert result["total_samples"] == 20, result
    cluster, = result["clusters"]
    assert cluster["objects"] == ["Shell"] and cluster["sample_count"] == 5, cluster
    assert np.allclose(cluster["bbox_min"], [-0.2, -3.95, 0.9]), cluster
    assert np.allclose(cluster["bbox_max"], [0.2, -3.95, 1.1]), cluster
    assert math.isclose(cluster["max_depth"], 0.05, abs_tol=1e-6), cluster

    room.doors = [{"wall": "South", "offset": 0.4}, {"wall": "Ceiling", "offsetZ": 2}]
    points = np.array([(2.0, -3.6, 2.7), (0, -3.3, 1), (0, 2, 3.5), (0, 0, 3.5)])
    assert door_mask(points, room, 0.6).tolist() == [True, False, True, False]
    points = np.array([(0, 0, 0), (0.5, 0, 0), (1.01, 0, 0)])
    assert sorted(cluster_members(points)) == [[0, 1], [2]]
    print("SELFTEST OK")


def parse_args():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("levelId", nargs="?")
    parser.add_argument("roomId", nargs="*")
    parser.add_argument("--tol", type=float, default=0.01)
    parser.add_argument("--reach", type=float, default=3.0)
    parser.add_argument("--door-margin", type=float, default=0.6)
    parser.add_argument("--json", type=Path, metavar="OUT")
    parser.add_argument("--selftest", action="store_true")
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    args = parser.parse_intermixed_args(argv)
    if not args.levelId and not args.selftest:
        parser.error("provide a levelId or --selftest")
    if any(not math.isfinite(v) or v < 0 for v in (args.tol, args.reach, args.door_margin)):
        parser.error("--tol, --reach and --door-margin must be finite and non-negative")
    return args


def check_level(args):
    level_id = args.levelId
    level_file = PROJECT / "Data/Levels" / f"{level_id}.json"
    level = json.loads(level_file.read_text(encoding="utf-8"))
    rooms = {room["roomId"]: room for room in level["rooms"]}
    compiled = PROJECT / "Art/CompiledBoullee" / level_id
    room_ids = args.roomId or sorted(path.parent.name for path in compiled.glob("*/Room.fbx"))
    if not room_ids:
        raise ValueError(f"No compiled rooms in {compiled}")

    results = []
    for room_id in room_ids:
        try:
            room = Room(rooms[room_id.split("@", 1)[0]])
            fbx = compiled / room_id / "Room.fbx"
            if not fbx.is_file():
                raise FileNotFoundError(fbx)
            bpy.ops.wm.read_factory_settings(use_empty=True)
            if "FINISHED" not in bpy.ops.import_scene.fbx(filepath=str(fbx)):
                raise ValueError("FBX import failed")
            bpy.context.view_layer.update()
            result = evaluate(room, args.tol, args.reach, args.door_margin)
        except Exception as exc:
            raise RuntimeError(f"{level_id}/{room_id}: {exc}") from exc
        print_result(level_id, room_id, result)
        results.append({"level_id": level_id, "room_id": room_id, **result})
    return results


def main():
    args = parse_args()
    if args.selftest:
        run_selftest()
    results = check_level(args) if args.levelId else []
    if args.json:
        (ROOT / args.json).write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")
    return int(any(result["clusters"] for result in results))


if __name__ == "__main__":
    try:
        code = main()
    except SystemExit as exc:
        code = exc.code
    except Exception:
        traceback.print_exc()
        code = 2
    sys.stdout.flush()
    sys.stderr.flush()
    os._exit(code)
