using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// Collision for the solid props drawn inside the compiled opera shells (chairs, tables, music stands, posts,
    /// pilasters, rails). The compiled rooms are art only and the level JSON knows nothing about their furniture, so
    /// the player used to walk through it. Runs after the style (like <see cref="SchoolProps"/>): reads the room's
    /// <c>Geometry/OperaShell/Shell</c> triangles, keeps the solid ones between knee and head height that stand clear
    /// of the walls, rasterises them into <see cref="Cell"/> m floor columns and merges equal columns into
    /// BoxColliders under <c>Collision/ArtProps</c>.
    /// Never blocks: soft materials (curtains, velvet, linen, cloth), door passages, places already inside existing
    /// collision, and the column above an interactable's collider (so slots stay clickable). Rails are kept as
    /// drawn (no air wall above them).
    /// </summary>
    public static class OperaPropCollision
    {
        public const string GroupName = "ArtProps";
        public const float Cell = 0.1f;
        public static bool Verbose;
        const float Band0 = 0.30f, Band1 = 2.0f;      // y above the room floor that the body occupies (steps ≤ 0.3)
        const float WallSkin = 0.16f;                 // wall panels, skirting, dado rails stay with the wall collider
        const float DoorDepth = 1.3f, DoorMargin = 0.08f;  // covers DoorTraversalSolver's exit box (1 m from the inner face, full opening)
        const float MaxTriangleArea = 0.9f;           // big polygons are floors, walls, ceilings, set flats

        static readonly string[] Soft =
        {
            "velvet", "linen", "cyclorama", "cloth", "curtain", "drape", "masking", "glow", "flame", "light", "glass",
            "silk", "paper", "rope", "carpet", "rug",
        };

        static bool IsSoft(Material m)
        {
            if (m == null) return true;
            string n = m.name.ToLowerInvariant();
            return Soft.Any(n.Contains);
        }

        /// <summary>NULLSPACE_OPERA_PROPS_OFF=1 generates without these colliders (A/B timing, bisecting a stuck robot).</summary>
        public static string Build(LevelBuildContext ctx) =>
            Environment.GetEnvironmentVariable("NULLSPACE_OPERA_PROPS_OFF") == "1" ? null : BuildRooms(ctx.Rooms.Values);

        public static string BuildRooms(IEnumerable<Transform> rooms)
        {
            var sb = new StringBuilder();
            int total = 0;
            foreach (Transform room in rooms.OrderBy(r => r.name, StringComparer.Ordinal))
            {
                int n = BuildRoom(room);
                if (n > 0) sb.Append($" {room.name}:{n}");
                total += n;
            }
            Physics.SyncTransforms();
            return total == 0 ? null : $"[OperaPropCollision] {total} prop collider(s):{sb}";
        }

        static int BuildRoom(Transform root)
        {
            Transform shellT = root.Find($"{GreyboxRoomBuilder.GeometryName}/{OperaLevelStyle.ShellName}/Shell");
            if (shellT == null || !shellT.TryGetComponent(out MeshFilter mf) || mf.sharedMesh == null) return 0;
            if (!shellT.TryGetComponent(out MeshRenderer mr)) return 0;
            RoomShell shellInfo = root.GetComponent<RoomShell>();
            Transform collision = root.Find(GreyboxRoomBuilder.CollisionName);
            if (shellInfo == null || collision == null) return 0;
            Vector3 size = shellInfo.Size;
            Vector3 half = size * 0.5f;

            // 0.1 m voxels in room-local space holding drawn triangles, each with the x/z extent drawn inside it.
            var rows = root.name == "Room_STALLS"
                ? collision.GetComponentsInChildren<BoxCollider>().Where(c => c.name.StartsWith("Fixture_Row", StringComparison.Ordinal))
                    .Select(c => new Bounds(c.transform.localPosition + c.center, c.size)).ToArray()
                : Array.Empty<Bounds>();
            var fitted = new List<Bounds>();
            var backs = new List<Bounds>();
            Bounds? landingPost = null;
            var vox = new Dictionary<(int, int, int), Vector4>();   // min x, max x, min z, max z
            foreach (MeshRenderer src in Sources(root, mr))
            {
                Mesh mesh = src.GetComponent<MeshFilter>().sharedMesh;
                Vector3[] verts = mesh.vertices;
                Matrix4x4 toRoom = root.worldToLocalMatrix * src.transform.localToWorldMatrix;
                for (int i = 0; i < verts.Length; i++) verts[i] = toRoom.MultiplyPoint3x4(verts[i]);
                if (src == mr && rows.Length != 0)
                    foreach (var row in rows)
                        if (FitBacks(row, verts, backs)) fitted.Add(row);
                // The newel starts above the floor-based scan band. Fit it separately
                // to the landing's outer corner, clear of the lift and the 107 threshold.
                if (src == mr && root.name == "Room_PIT" &&
                    collision.Find("Fixture_PitLanding") is Transform landing)
                {
                    var bounds = landing.GetComponent<BoxCollider>().bounds;
                    Vector3 corner = root.InverseTransformPoint(bounds.max);
                    foreach (var v in verts)
                    {
                        if (v.y < corner.y || v.y > corner.y + 1.06f ||
                            v.x < corner.x - .30f || v.x > corner.x - .14f ||
                            Mathf.Abs(v.z - corner.z) > .08f) continue;
                        var post = landingPost ?? new Bounds(v,Vector3.zero);
                        post.Encapsulate(v);
                        landingPost = post;
                    }
                }
                Material[] mats = src.sharedMaterials;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    if (s < mats.Length && IsSoft(mats[s])) continue;
                    if (s >= mats.Length && mats.Length > 0 && IsSoft(mats[mats.Length - 1])) continue;
                    int[] tri = mesh.GetTriangles(s);
                    for (int t = 0; t < tri.Length; t += 3)
                    {
                        Vector3 a = verts[tri[t]], b = verts[tri[t + 1]], c = verts[tri[t + 2]];
                        float y0 = Mathf.Min(a.y, Mathf.Min(b.y, c.y)), y1 = Mathf.Max(a.y, Mathf.Max(b.y, c.y));
                        if (y1 < Band0 - 0.3f || y0 > Band1) continue;
                        if (Vector3.Cross(b - a, c - a).magnitude * 0.5f > MaxTriangleArea) continue;
                        float len = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
                        int steps = Mathf.Clamp(Mathf.CeilToInt(len / (Cell * 0.5f)), 1, 400);
                        for (int u = 0; u <= steps; u++)
                            for (int v = 0; v <= steps - u; v++)
                            {
                                Vector3 p = a + (b - a) * (u / (float)steps) + (c - a) * (v / (float)steps);
                                if (p.y < 0f || p.y > Band1) continue;
                                if (InWallSkin(p, half)) continue;
                                var key = (Mathf.FloorToInt((p.x + half.x) / Cell), Mathf.FloorToInt((p.z + half.z) / Cell),
                                           Mathf.FloorToInt(p.y / Cell));
                                vox[key] = vox.TryGetValue(key, out Vector4 e)
                                    ? new Vector4(Mathf.Min(e.x, p.x), Mathf.Max(e.y, p.x), Mathf.Min(e.z, p.z), Mathf.Max(e.w, p.z))
                                    : new Vector4(p.x, p.x, p.z, p.z);
                            }
                    }
                }
            }

            // Columns that must stay open or are already solid.
            // Membranes open and close with the room graph; inactive colliders answer ClosestPoint with the query point.
            var existing = collision.GetComponentsInChildren<Collider>(false)
                .Where(c => c.enabled && !c.isTrigger && !c.name.StartsWith("Membrane_", StringComparison.Ordinal)).ToArray();
            var interact = root.GetComponentsInChildren<Collider>(false)
                .Where(c => c.enabled && !c.isTrigger && !c.transform.IsChildOf(collision)).ToArray();
            var doorBoxes = DoorPassages(root, half);

            int cTop = 0, cExist = 0, cDoor = 0, cInter = 0;
            var interHits = new Dictionary<string, int>();
            // Each column splits into solid runs wherever the drawing leaves a gap the body could use (> 0.3 m): a
            // console table under a mirror, a desk under a lamp, a wing rail above a sandbag.
            var runs = new Dictionary<(int, int), List<(int lo, int hi, Vector4 ext)>>();
            foreach (var column in vox.Keys.GroupBy(k => (k.Item1, k.Item2)))
            {
                var ys = column.Select(k => k.Item3).OrderBy(y => y).ToList();
                int i = column.Key.Item1, k = column.Key.Item2;
                float x = -half.x + (i + 0.5f) * Cell, z = -half.z + (k + 0.5f) * Cell;
                for (int a = 0; a < ys.Count;)
                {
                    int b = a;
                    while (b + 1 < ys.Count && ys[b + 1] - ys[b] <= 3) b++;
                    float yBot = ys[a] * Cell, yTop = Mathf.Min((ys[b] + 1) * Cell, Band1);
                    var ext = new Vector4(float.PositiveInfinity, float.NegativeInfinity, float.PositiveInfinity, float.NegativeInfinity);
                    for (int q = a; q <= b; q++)
                    {
                        if (ys[q] < ys[b] - 2) continue;   // extent of the run's upper 0.3 m
                        Vector4 e = vox[(i, k, ys[q])];
                        ext = new Vector4(Mathf.Min(ext.x, e.x), Mathf.Max(ext.y, e.y), Mathf.Min(ext.z, e.z), Mathf.Max(ext.w, e.w));
                    }
                    a = b + 1;
                    if (yTop < Band0) continue;
                    // The original fixture carries the whole tread. Its curved
                    // backs are fitted individually instead of bridging the gaps
                    // and rounding their crests up to the next 10 cm voxel.
                    if (fitted.Count > 0 && yTop <= 1f && fitted.Any(row =>
                        x >= row.min.x - Cell && x <= row.max.x + Cell &&
                        z >= row.min.z - Cell && z <= row.max.z + Cell)) continue;
                    cTop++;
                    if (yBot < 0.7f) yBot = 0f;
                    Vector3 probe = root.TransformPoint(new Vector3(x, Mathf.Max(yTop - 0.06f, 0.05f), z));
                    Collider inside = existing.FirstOrDefault(c => Inside(c, probe));
                    if (inside != null) { cExist++; interHits["E:" + inside.name] = interHits.TryGetValue("E:" + inside.name, out int e0) ? e0 + 1 : 1; continue; }
                    var drawn = new Bounds();
                    drawn.SetMinMax(new Vector3(Mathf.Min(ext.x, x - Cell * 0.5f), yBot, Mathf.Min(ext.z, z - Cell * 0.5f)),
                                    new Vector3(Mathf.Max(ext.y, x + Cell * 0.5f), yTop, Mathf.Max(ext.w, z + Cell * 0.5f)));
                    if (doorBoxes.Any(d => d.Intersects(drawn))) { cDoor++; continue; }
                    float before = yTop;
                    foreach (Collider c in interact)
                    {
                        Bounds wb = c.bounds;
                        Vector3 cl = root.InverseTransformPoint(wb.center);
                        Vector3 ie = root.InverseTransformVector(wb.extents);
                        ie = new Vector3(Mathf.Abs(ie.x), Mathf.Abs(ie.y), Mathf.Abs(ie.z));
                        if (Mathf.Abs(x - cl.x) <= ie.x + Cell && Mathf.Abs(z - cl.z) <= ie.z + Cell && cl.y - ie.y - 0.01f < yTop
                            && cl.y + ie.y > yBot)
                        {
                            yTop = cl.y - ie.y - 0.01f;
                            interHits["I:" + c.name] = interHits.TryGetValue("I:" + c.name, out int n0) ? n0 + 1 : 1;
                        }
                    }
                    if (yTop < Band0 || yTop <= yBot + 0.05f) { if (yTop < before) cInter++; continue; }
                    if (!runs.TryGetValue(column.Key, out var list)) runs[column.Key] = list = new();
                    list.Add((Mathf.RoundToInt(yBot / 0.05f), Mathf.RoundToInt(yTop / 0.05f), ext));
                }
            }

            // Drop lone specks (a stray vertex of a lamp arm): a run needs a neighbouring column.
            var solid = runs.ToDictionary(kv => kv.Key, kv => kv.Value.Where(_ => Enumerable.Range(-1, 3).Any(di =>
                Enumerable.Range(-1, 3).Any(dk => (di != 0 || dk != 0) && runs.ContainsKey((kv.Key.Item1 + di, kv.Key.Item2 + dk)))))
                .ToList());

            // Greedy rectangles of equal runs.
            Transform group = collision.Find(GroupName);
            if (group == null)
            {
                group = new GameObject(GroupName).transform;
                group.SetParent(collision, false);
            }
            int count = 0;
            var used = new HashSet<(int, int, int, int)>();
            foreach (var key in solid.Keys.OrderBy(q => q.Item2).ThenBy(q => q.Item1).ToList())
            foreach (var run in solid[key])
            {
                int l = run.lo, h = run.hi;
                if (used.Contains((key.Item1, key.Item2, l, h))) continue;
                bool Same(int a, int b) => !used.Contains((a, b, l, h)) && solid.TryGetValue((a, b), out var o)
                    && o.Any(r => r.lo == l && r.hi == h);
                int w = 1;
                while (Same(key.Item1 + w, key.Item2)) w++;
                int d = 1;
                while (Enumerable.Range(0, w).All(q => Same(key.Item1 + q, key.Item2 + d))) d++;
                float bx0 = float.PositiveInfinity, bx1 = float.NegativeInfinity, bz0 = float.PositiveInfinity, bz1 = float.NegativeInfinity;
                for (int q = 0; q < w; q++) for (int r = 0; r < d; r++)
                {
                    used.Add((key.Item1 + q, key.Item2 + r, l, h));
                    Vector4 e = solid[(key.Item1 + q, key.Item2 + r)].First(o => o.lo == l && o.hi == h).ext;
                    bx0 = Mathf.Min(bx0, e.x); bx1 = Mathf.Max(bx1, e.y); bz0 = Mathf.Min(bz0, e.z); bz1 = Mathf.Max(bz1, e.w);
                }
                // Fit the drawn extent; never thinner than 2 cm (rails, posts).
                if (bx1 - bx0 < 0.02f) { float c0 = (bx0 + bx1) * 0.5f; bx0 = c0 - 0.01f; bx1 = c0 + 0.01f; }
                if (bz1 - bz0 < 0.02f) { float c0 = (bz0 + bz1) * 0.5f; bz0 = c0 - 0.01f; bz1 = c0 + 0.01f; }
                float y0 = l * 0.05f, y1 = h * 0.05f;
                var go = new GameObject($"Prop_{count:000}");
                go.transform.SetParent(group, false);
                var bc = go.AddComponent<BoxCollider>();
                bc.center = new Vector3((bx0 + bx1) * 0.5f, (y0 + y1) * 0.5f, (bz0 + bz1) * 0.5f);
                bc.size = new Vector3(bx1 - bx0, y1 - y0, bz1 - bz0);
                count++;
            }
            if (landingPost is Bounds postBounds && postBounds.size.y > .8f)
            {
                var go = new GameObject("LandingNewel");
                go.transform.SetParent(group,false);
                var box = go.AddComponent<BoxCollider>();
                box.center = postBounds.center;
                box.size = postBounds.size;
                count++;
            }
            foreach (var back in backs)
            {
                var go = new GameObject($"SeatBack_{count:000}");
                go.transform.SetParent(group, false);
                var box = go.AddComponent<BoxCollider>();
                box.center = back.center;
                box.size = back.size;
                count++;
            }
            if (count == 0) UnityEngine.Object.DestroyImmediate(group.gameObject);
            if (Verbose)
                Debug.Log($"[OperaPropCollision] {root.name}: cells={cTop} existing={cExist} door={cDoor} interact={cInter} boxes={count} " +
                          string.Join(", ", interHits.OrderByDescending(h => h.Value).Take(6).Select(h => $"{h.Key}×{h.Value}")));
            return count;
        }

        static bool FitBacks(Bounds row, Vector3[] vertices, List<Bounds> result)
        {
            // Same pitch as stalls_row in m2aud_stalls.py. Read the actual
            // outline from the imported shell, including both upholstered faces.
            int count = Mathf.Max(1, Mathf.RoundToInt(row.size.x / .56f));
            float pitch = row.size.x / count;
            float left = row.min.x, rear = row.min.z, top = row.max.y;
            var seats = new Bounds[count];
            foreach (Vector3 v in vertices)
            {
                if (v.y <= top + .01f || v.y > top + .6f || v.z < rear || v.z > rear + .16f) continue;
                int i = Mathf.FloorToInt((v.x - left) / pitch);
                if (i < 0 || i >= count) continue;
                if (seats[i].size == Vector3.zero) seats[i] = new Bounds(new Vector3(v.x, top, v.z), Vector3.zero);
                seats[i].Encapsulate(v);
            }
            // Keep voxel collision for the entire row if any back is absent.
            if (seats.Any(seat => seat.size.x <= .1f || seat.size.z <= .02f)) return false;
            result.AddRange(seats);
            return true;
        }

        /// <summary>The compiled shell plus fixed dressing placed in the room by the opera look scripts. Never anything
        /// that moves with a platform, can be carried, or is itself interactive (those have their own colliders).</summary>
        static IEnumerable<MeshRenderer> Sources(Transform root, MeshRenderer shell)
        {
            yield return shell;
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(false))
            {
                if (r == shell || !r.enabled) continue;
                if (!r.TryGetComponent(out MeshFilter f) || f.sharedMesh == null) continue;
                if (f.sharedMesh.name.StartsWith(OperaBackstage.Side13Mesh, StringComparison.Ordinal)) continue; // its greybox fixture collides
                Transform top = r.transform;
                while (top.parent != null && top.parent != root) top = top.parent;
                if (top.parent != root) continue;
                string n = top.name;
                if (n == GreyboxRoomBuilder.GeometryName || n == GreyboxRoomBuilder.CollisionName
                    || n == "InteractionPoints" || n == "DoorSockets" || n.StartsWith("Membrane_", StringComparison.Ordinal)) continue;
                if (r.GetComponentInParent<MovingPlatform>() != null || r.GetComponentInParent<Rigidbody>() != null) continue;
                if (r.GetComponentsInParent<MonoBehaviour>().Any(m => m is NullSpace.Core.IInteractable)) continue;
                if (r.GetComponentsInParent<Collider>().Any(c => !c.isTrigger)) continue;   // already collides
                yield return r;
            }
        }

        static bool InWallSkin(Vector3 p, Vector3 half) =>
            half.x - Mathf.Abs(p.x) < WallSkin || half.z - Mathf.Abs(p.z) < WallSkin;

        static bool Inside(Collider c, Vector3 world)
        {
            if (c is MeshCollider m && !m.convex) return false;
            return (c.ClosestPoint(world) - world).sqrMagnitude < 1e-6f;
        }

        /// <summary>Room-local boxes in front of every wall door (opening + margin, <see cref="DoorDepth"/> deep).</summary>
        static List<Bounds> DoorPassages(Transform root, Vector3 half)
        {
            var list = new List<Bounds>();
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
            {
                if (!t.name.StartsWith("Socket_", StringComparison.Ordinal)) continue;
                Vector3 f = root.InverseTransformDirection(t.forward);
                Vector3 up = root.InverseTransformDirection(t.up);
                Vector3 o = root.InverseTransformPoint(t.position);
                float w = DoorLayout.StandardOpening + 2 * DoorMargin, h = DoorLayout.StandardOpening + DoorMargin;
                Vector3 side = Vector3.Cross(up, f);
                Vector3 centre = o + up * (h * 0.5f) - f * (DoorDepth * 0.5f - 0.2f);
                Vector3 ext = Abs(side) * (w * 0.5f) + Abs(up) * (h * 0.5f) + Abs(f) * (DoorDepth * 0.5f + 0.2f);
                list.Add(new Bounds(centre, ext * 2f));
            }
            return list;
        }

        static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    }
}
