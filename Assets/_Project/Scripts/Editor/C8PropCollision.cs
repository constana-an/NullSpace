using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Playtests;
using UnityEngine;

namespace NullSpace.EditorTools
{
    /// <summary>
    /// 借景 campaign: walk-up furniture and timber that the art pass draws without collision (writing desk, open
    /// gate leaves, carved posts, the scholar's rock, the study's octagon and roof posts). Rasterises the drawn
    /// triangles on a 0.1 m world grid, measures each column against the floor collider under it and merges equal
    /// columns into BoxColliders under <c>Collision/ArtProps</c>, fitted to the drawn extent. Foliage, rain and
    /// paper stay soft. Walk clip audit 2026-12-15.
    /// </summary>
    static class C8PropCollision
    {
        const float Cell = 0.1f, Band0 = 0.30f, Band1 = 1.9f;

        /// <summary>Renderer path fragments that are solid furniture or timber.</summary>
        static readonly string[] Solid =
        {
            "Desk/", "Carved/", "StudyFurnish/", "Octagon/", "Study roof frame", "Study/SM_C8_M5_H02_Octagon",
            "RainGate/Garden/SM_C8_M2_A01_GateBay", "RainGate/Garden/SM_C8_A01_GateBay_Detail",
            "RainGate/Garden/SM_C8_A04_ThreeBores", "RainGate/Garden/SM_C8_A05_NotchedLeaf_Detail",
            "RainGate/Garden/SM_C8_A04_Limestone_Detail", "RainGate/Carved/",
        };
        static readonly string[] Soft = { "paper", "silk", "paint", "frond", "rain", "glass", "light", "blue", "lakelet" };

        static string PathOf(Transform t, Transform root)
        {
            var parts = new List<string>();
            for (; t && t != root; t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        public static string Build(Transform yard)
        {
            Transform collision = yard.Find("Collision");
            if (!collision) throw new InvalidOperationException("C8 yard has no Collision group");
            var floors = collision.GetComponentsInChildren<Collider>(false).Where(c => c.enabled && !c.isTrigger).ToArray();
            var sources = yard.GetComponentsInChildren<MeshRenderer>(false).Where(r =>
            {
                if (!r.enabled || !r.TryGetComponent(out MeshFilter f) || !f.sharedMesh) return false;
                if (r.transform.IsChildOf(collision)) return false;
                if (r.GetComponentInParent<C8Window>() || r.GetComponentInParent<Rigidbody>()) return false;
                string p = PathOf(r.transform, yard);
                return Solid.Any(p.Contains) && !Soft.Any(s => r.name.EndsWith("_" + s, StringComparison.Ordinal));
            }).ToList();
            if (sources.Count == 0) throw new InvalidOperationException("C8PropCollision: no solid art found");

            // Voxels of 0.1 m holding drawn triangles, each with the x/z extent drawn inside it.
            var vox = new Dictionary<(int, int, int), (float x0, float x1, float z0, float z1)>();
            foreach (var r in sources)
            {
                var mesh = r.GetComponent<MeshFilter>().sharedMesh;
                var v = mesh.vertices;
                var m = r.transform.localToWorldMatrix;
                for (int i = 0; i < v.Length; i++) v[i] = m.MultiplyPoint3x4(v[i]);
                int[] tri = mesh.triangles;
                for (int t = 0; t < tri.Length; t += 3)
                {
                    Vector3 a = v[tri[t]], b = v[tri[t + 1]], c = v[tri[t + 2]];
                    if (Vector3.Cross(b - a, c - a).magnitude * .5f > .9f) continue;
                    float len = Mathf.Max((b - a).magnitude, Mathf.Max((c - b).magnitude, (a - c).magnitude));
                    int steps = Mathf.Clamp(Mathf.CeilToInt(len / (Cell * .5f)), 1, 400);
                    for (int u = 0; u <= steps; u++)
                        for (int w = 0; w <= steps - u; w++)
                        {
                            Vector3 p = a + (b - a) * (u / (float)steps) + (c - a) * (w / (float)steps);
                            var key = (Mathf.FloorToInt(p.x / Cell), Mathf.FloorToInt(p.z / Cell), Mathf.FloorToInt(p.y / Cell));
                            vox[key] = vox.TryGetValue(key, out var e)
                                ? (Mathf.Min(e.x0, p.x), Mathf.Max(e.x1, p.x), Mathf.Min(e.z0, p.z), Mathf.Max(e.z1, p.z))
                                : (p.x, p.x, p.z, p.z);
                        }
                }
            }

            // Each column splits into solid runs wherever the drawing leaves a gap the body could use (> 0.3 m):
            // the octagon's sill and the lattice above it, a desk and the lantern hanging over it.
            var keep = new Dictionary<(int, int), List<(int lo, int hi, float x0, float x1, float z0, float z1)>>();
            foreach (var column in vox.Keys.GroupBy(k => (k.Item1, k.Item2)))
            {
                var ys = column.Select(k => k.Item3).OrderBy(y => y).ToList();
                for (int a = 0; a < ys.Count;)
                {
                    int b = a;
                    while (b + 1 < ys.Count && ys[b + 1] - ys[b] <= 3) b++;
                    float lo = ys[a] * Cell, hi = (ys[b] + 1) * Cell;
                    float x0 = float.PositiveInfinity, x1 = float.NegativeInfinity, z0 = float.PositiveInfinity, z1 = float.NegativeInfinity;
                    for (int q = a; q <= b; q++)
                    {
                        if (ys[q] < ys[b] - 2) continue;   // extent of the run's upper 0.3 m
                        var e = vox[(column.Key.Item1, column.Key.Item2, ys[q])];
                        x0 = Mathf.Min(x0, e.x0); x1 = Mathf.Max(x1, e.x1); z0 = Mathf.Min(z0, e.z0); z1 = Mathf.Max(z1, e.z1);
                    }
                    a = b + 1;
                    Vector3 c = new((column.Key.Item1 + .5f) * Cell, lo + .05f, (column.Key.Item2 + .5f) * Cell);
                    float floor = float.NegativeInfinity;
                    foreach (var f in floors)
                        if (f.Raycast(new Ray(c, Vector3.down), out var hit, 3f) && hit.point.y > floor) floor = hit.point.y;
                    if (float.IsNegativeInfinity(floor)) continue;
                    // Overhead timber (lintels, roof frame) is out of the body's reach; the rest keeps its full drawn
                    // height, so no run ends in a flat invisible top.
                    if (hi - floor < Band0 || lo - floor > Band1) continue;
                    float bottom = lo - floor < .7f ? floor : lo;
                    if (hi <= bottom + .05f) continue;
                    Vector3 probe = new(c.x, hi - .06f, c.z);
                    if (floors.Any(f => !(f is MeshCollider mc && !mc.convex) && (f.ClosestPoint(probe) - probe).sqrMagnitude < 1e-6f)) continue;
                    if (!keep.TryGetValue(column.Key, out var list)) keep[column.Key] = list = new();
                    list.Add((Mathf.RoundToInt(bottom / .05f), Mathf.RoundToInt(hi / .05f), x0, x1, z0, z1));
                }
            }
            // A run needs a neighbour (no stray vertices).
            var solid = keep.ToDictionary(kv => kv.Key, kv => kv.Value.Where(run => Enumerable.Range(-1, 3).Any(di =>
                Enumerable.Range(-1, 3).Any(dk => (di != 0 || dk != 0) && keep.ContainsKey((kv.Key.Item1 + di, kv.Key.Item2 + dk)))))
                .ToList());

            var group = new GameObject("ArtProps").transform;
            group.SetParent(collision, false);
            group.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            var used = new HashSet<(int, int, int, int)>();   // cell + run lo/hi
            int count = 0;
            foreach (var key in solid.Keys.OrderBy(k => k.Item2).ThenBy(k => k.Item1).ToList())
            foreach (var s in solid[key])
            {
                if (used.Contains((key.Item1, key.Item2, s.lo, s.hi))) continue;
                bool Same((int, int) k) => !used.Contains((k.Item1, k.Item2, s.lo, s.hi)) && solid.TryGetValue(k, out var o)
                    && o.Any(run => run.lo == s.lo && run.hi == s.hi);
                int w = 1;
                while (Same((key.Item1 + w, key.Item2))) w++;
                int d = 1;
                while (Enumerable.Range(0, w).All(q => Same((key.Item1 + q, key.Item2 + d)))) d++;
                float x0 = float.PositiveInfinity, x1 = float.NegativeInfinity, z0 = float.PositiveInfinity, z1 = float.NegativeInfinity;
                for (int q = 0; q < w; q++) for (int r = 0; r < d; r++)
                {
                    var k = (key.Item1 + q, key.Item2 + r);
                    used.Add((k.Item1, k.Item2, s.lo, s.hi));
                    var e = solid[k].First(run => run.lo == s.lo && run.hi == s.hi);
                    x0 = Mathf.Min(x0, e.x0); x1 = Mathf.Max(x1, e.x1); z0 = Mathf.Min(z0, e.z0); z1 = Mathf.Max(z1, e.z1);
                }
                if (x1 - x0 < .02f) { float m = (x0 + x1) * .5f; x0 = m - .01f; x1 = m + .01f; }
                if (z1 - z0 < .02f) { float m = (z0 + z1) * .5f; z0 = m - .01f; z1 = m + .01f; }
                float y0 = s.lo * .05f, y1 = s.hi * .05f;
                var go = new GameObject($"Prop_{count++:000}");
                go.transform.SetParent(group, false);
                var bc = go.AddComponent<BoxCollider>();
                go.transform.position = new Vector3((x0 + x1) * .5f, (y0 + y1) * .5f, (z0 + z1) * .5f);
                bc.size = new Vector3(x1 - x0, y1 - y0, z1 - z0);
            }
            Physics.SyncTransforms();
            return $"[C8PropCollision] {count} prop collider(s) from {sources.Count} renderer(s)";
        }
    }
}
