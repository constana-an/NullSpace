using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §2.3 anamorph paint baking, pure (no GameObjects, EditMode-testable). The figure's outline is a set of stroke
    /// rectangles (<see cref="AnamorphMath.DoorFrameStrokes"/> / <see cref="AnamorphMath.BridgeStrokes"/>); each stroke is
    /// cut into cells, and a ray from the eye through each cell corner lands on the first <b>render mesh</b> it meets
    /// (<see cref="Target"/>: world-space triangles, not colliders — the art line's meshes are not boxes). A cell whose
    /// four corners land on the same target and the same face becomes one paint quad; otherwise it is split (down to
    /// <see cref="DefaultMinCell"/>), so paint follows edges between objects at different depths. At the smallest size a
    /// cell is still kept when its corners land on one target with roughly agreeing normals (curved meshes).
    /// </summary>
    public static class AnamorphPaintBaker
    {
        /// <summary>Cell edge (m) a stroke starts with, smallest edge after splitting, and how far paint floats above the surface.</summary>
        public const float DefaultCell = 0.15f, DefaultMinCell = 0.02f, DefaultLift = 0.015f;
        public const float DefaultMaxDistance = 200f;
        const float SameFaceDot = 0.999f, CurvedFaceDot = 0.9f;

        /// <summary>One render mesh in world space. <see cref="Id"/> is the caller's key (which object it is).</summary>
        public sealed class Target
        {
            public readonly int Id;
            public readonly Vector3[] Vertices;
            public readonly int[] Triangles;
            public readonly Bounds Bounds;

            public Target(int id, Vector3[] worldVertices, int[] triangles)
            {
                Id = id;
                Vertices = worldVertices ?? throw new ArgumentNullException(nameof(worldVertices));
                Triangles = triangles ?? throw new ArgumentNullException(nameof(triangles));
                if (worldVertices.Length == 0) { Bounds = new Bounds(); return; }
                var b = new Bounds(worldVertices[0], Vector3.zero);
                foreach (Vector3 v in worldVertices) b.Encapsulate(v);
                b.Expand(1e-3f);
                Bounds = b;
            }

            TriangleTree tree;
            bool treeBuilt;

            /// <summary>Triangle BVH, built on first use; null for small meshes (brute force is as fast).</summary>
            internal TriangleTree Tree
            {
                get
                {
                    if (!treeBuilt) { tree = Triangles.Length / 3 > TriangleTree.MinTriangles ? new TriangleTree(Vertices, Triangles) : null; treeBuilt = true; }
                    return tree;
                }
            }
        }

        /// <summary>
        /// Bounding-volume tree over one target's triangles (median split, leaf ≤ <see cref="LeafSize"/>). Only prunes:
        /// every triangle that could beat the current best is still tested with the same <see cref="RayTriangle"/>, and
        /// ties keep the lowest triangle index, so <see cref="Cast"/> returns exactly what the plain loop returned.
        /// </summary>
        public sealed class TriangleTree
        {
            public const int MinTriangles = 64, LeafSize = 8;
            // node arrays: bounds; a leaf (left = −1) owns order[start, start + count); an inner node has left / right children
            readonly Vector3[] min, max;
            readonly int[] left, right, start, count;
            readonly int[] order; // triangle indices (0-based triangle number), leaves own contiguous ranges
            int nodes;

            public TriangleTree(Vector3[] v, int[] tri)
            {
                int n = tri.Length / 3;
                order = new int[n];
                var cmin = new Vector3[n];
                var cmax = new Vector3[n];
                var centre = new Vector3[n];
                for (int i = 0; i < n; i++)
                {
                    order[i] = i;
                    Vector3 a = v[tri[3 * i]], b = v[tri[3 * i + 1]], c = v[tri[3 * i + 2]];
                    cmin[i] = Vector3.Min(a, Vector3.Min(b, c));
                    cmax[i] = Vector3.Max(a, Vector3.Max(b, c));
                    centre[i] = (cmin[i] + cmax[i]) * 0.5f;
                }
                int cap = n + 2; // leaves hold ≥ LeafSize / 2 triangles, so nodes < n / 2
                min = new Vector3[cap]; max = new Vector3[cap];
                left = new int[cap]; right = new int[cap]; start = new int[cap]; count = new int[cap];
                Build(0, n, cmin, cmax, centre);
            }

            int Build(int from, int to, Vector3[] cmin, Vector3[] cmax, Vector3[] centre)
            {
                int node = nodes++;
                Vector3 lo = cmin[order[from]], hi = cmax[order[from]];
                Vector3 clo = centre[order[from]], chi = clo;
                for (int i = from + 1; i < to; i++)
                {
                    int t = order[i];
                    lo = Vector3.Min(lo, cmin[t]); hi = Vector3.Max(hi, cmax[t]);
                    clo = Vector3.Min(clo, centre[t]); chi = Vector3.Max(chi, centre[t]);
                }
                min[node] = lo - Vector3.one * 1e-3f;
                max[node] = hi + Vector3.one * 1e-3f;
                Vector3 ext = chi - clo;
                int axis = ext.x >= ext.y && ext.x >= ext.z ? 0 : ext.y >= ext.z ? 1 : 2;
                if (to - from <= LeafSize || ext[axis] <= 0f)
                {
                    left[node] = -1; start[node] = from; count[node] = to - from;
                    return node;
                }
                int mid = (from + to) / 2;
                Array.Sort(order, from, to - from, new AxisComparer(centre, axis));
                left[node] = Build(from, mid, cmin, cmax, centre);
                right[node] = Build(mid, to, cmin, cmax, centre);
                return node;
            }

            sealed class AxisComparer : IComparer<int>
            {
                readonly Vector3[] c; readonly int axis;
                public AxisComparer(Vector3[] c, int axis) { this.c = c; this.axis = axis; }
                public int Compare(int x, int y) { int r = c[x][axis].CompareTo(c[y][axis]); return r != 0 ? r : x.CompareTo(y); }
            }

            /// <summary>
            /// Nearest hit in this target that the plain loop would have taken: t &lt; <paramref name="best"/>, or (when
            /// <paramref name="haveOwn"/>, i.e. best came from this target) t == best with a lower triangle index.
            /// </summary>
            public void Cast(Vector3[] v, int[] tri, Vector3 origin, Vector3 dir, ref float best, ref int bestTri, ref Vector3 bestNormal, ref bool haveOwn)
            {
                int[] stack = new int[64]; // depth ≤ log2(n) + 1 for a median split
                int sp = 0;
                stack[sp++] = 0;
                while (sp > 0)
                {
                    int node = stack[--sp];
                    if (!RayBounds(origin, dir, new Bounds { min = min[node], max = max[node] }, best)) continue;
                    if (left[node] < 0)
                    {
                        for (int i = start[node], e = start[node] + count[node]; i < e; i++)
                        {
                            int t3 = order[i] * 3;
                            Vector3 a = v[tri[t3]], b = v[tri[t3 + 1]], c = v[tri[t3 + 2]];
                            if (!RayTriangle(origin, dir, a, b, c, out float t)) continue;
                            if (t > best || (t == best && (!haveOwn || order[i] > bestTri))) continue;
                            Vector3 n = Vector3.Cross(b - a, c - a);
                            if (n.sqrMagnitude < 1e-12f) continue;
                            n.Normalize();
                            if (Vector3.Dot(n, dir) > 0f) n = -n;
                            best = t; bestTri = order[i]; bestNormal = n; haveOwn = true;
                        }
                        continue;
                    }
                    stack[sp++] = right[node];
                    stack[sp++] = left[node];
                }
            }
        }

        /// <summary>Where a ray landed: target index (into the list passed in), point, normal facing the ray, distance.</summary>
        public struct Hit
        {
            public int Target;
            public Vector3 Point;
            public Vector3 Normal;
            public float Distance;
        }

        /// <summary>
        /// One paint quad (world, lifted off the surface), the target it lies on, and the area of the stroke cell it came
        /// from (in the outline's plane: the weight of this quad when judging alignment from elsewhere).
        /// </summary>
        public struct Quad
        {
            public int Target;
            public Vector3 A, B, C, D;
            public Vector3 Normal;
            public float SourceArea;
            public Vector3 Centre => (A + B + C + D) * 0.25f;
        }

        /// <summary>The nearest triangle hit along the ray (either side of the triangle; the normal faces the ray origin).</summary>
        public static bool Cast(IReadOnlyList<Target> targets, Vector3 origin, Vector3 direction, float maxDistance, out Hit hit)
        {
            hit = default;
            Vector3 dir = direction.normalized;
            float best = maxDistance;
            bool found = false;
            for (int i = 0; i < targets.Count; i++)
            {
                Target target = targets[i];
                if (target == null || !RayBounds(origin, dir, target.Bounds, best)) continue;
                Vector3[] v = target.Vertices;
                int[] tri = target.Triangles;
                TriangleTree tree = target.Tree;
                if (tree != null)
                {
                    float t = best; int bestTri = -1; Vector3 n = default; bool own = false;
                    tree.Cast(v, tri, origin, dir, ref t, ref bestTri, ref n, ref own);
                    if (own)
                    {
                        best = t;
                        found = true;
                        hit = new Hit { Target = i, Point = origin + dir * t, Normal = n, Distance = t };
                    }
                    continue;
                }
                for (int k = 0; k + 2 < tri.Length; k += 3)
                {
                    Vector3 a = v[tri[k]], b = v[tri[k + 1]], c = v[tri[k + 2]];
                    if (!RayTriangle(origin, dir, a, b, c, out float t) || t >= best) continue;
                    Vector3 n = Vector3.Cross(b - a, c - a);
                    if (n.sqrMagnitude < 1e-12f) continue;
                    n.Normalize();
                    if (Vector3.Dot(n, dir) > 0f) n = -n;
                    best = t;
                    found = true;
                    hit = new Hit { Target = i, Point = origin + dir * t, Normal = n, Distance = t };
                }
            }
            return found;
        }

        /// <summary>
        /// Paints one stroke rectangle (<paramref name="origin"/> + s·<paramref name="along"/> + r·<paramref name="across"/>,
        /// s, r ∈ [0, 1]): <paramref name="ray"/> maps a point on the outline to the ray that carries it (from the eye
        /// through the point, or straight down for floor markers). Quads are appended to <paramref name="output"/>;
        /// returns how many.
        /// </summary>
        public static int PaintStroke(IReadOnlyList<Target> targets, Vector3 origin, Vector3 along, Vector3 across,
            Func<Vector3, (Vector3 origin, Vector3 direction)> ray, List<Quad> output, float cell = DefaultCell,
            float minCell = DefaultMinCell, float lift = DefaultLift, float maxDistance = DefaultMaxDistance)
        {
            if (output == null) throw new ArgumentNullException(nameof(output));
            int before = output.Count;
            int nu = Mathf.Max(1, Mathf.CeilToInt(along.magnitude / cell));
            int nv = Mathf.Max(1, Mathf.CeilToInt(across.magnitude / cell));
            Vector3 u = along / nu, v = across / nv;
            for (int i = 0; i < nu; i++)
                for (int j = 0; j < nv; j++)
                    Cell(targets, origin + u * i + v * j, u, v, ray, output, minCell, lift, maxDistance);
            return output.Count - before;
        }

        static void Cell(IReadOnlyList<Target> targets, Vector3 a, Vector3 u, Vector3 v,
            Func<Vector3, (Vector3, Vector3)> ray, List<Quad> output, float minCell, float lift, float maxDistance)
        {
            Vector3[] corners = { a, a + u, a + u + v, a + v };
            var hits = new Hit[4];
            bool all = true;
            for (int k = 0; k < 4 && all; k++)
            {
                (Vector3 o, Vector3 d) = ray(corners[k]);
                all = Cast(targets, o, d, maxDistance, out hits[k]);
            }
            bool sameTarget = all && hits[1].Target == hits[0].Target && hits[2].Target == hits[0].Target && hits[3].Target == hits[0].Target;
            float agreement = 1f;
            if (sameTarget)
                for (int k = 1; k < 4; k++) agreement = Mathf.Min(agreement, Vector3.Dot(hits[k].Normal, hits[0].Normal));
            if (sameTarget && agreement > SameFaceDot)
            {
                Emit(hits, Vector3.Cross(u, v).magnitude, output, lift);
                return;
            }
            bool smallest = u.magnitude * 0.5f < minCell && v.magnitude * 0.5f < minCell;
            if (smallest)
            {
                if (sameTarget && agreement > CurvedFaceDot) Emit(hits, Vector3.Cross(u, v).magnitude, output, lift);
                return;
            }
            Vector3 hu = u * 0.5f, hv = v * 0.5f;
            Cell(targets, a, hu, hv, ray, output, minCell, lift, maxDistance);
            Cell(targets, a + hu, hu, hv, ray, output, minCell, lift, maxDistance);
            Cell(targets, a + hv, hu, hv, ray, output, minCell, lift, maxDistance);
            Cell(targets, a + hu + hv, hu, hv, ray, output, minCell, lift, maxDistance);
        }

        static void Emit(Hit[] hits, float sourceArea, List<Quad> output, float lift)
        {
            Vector3 normal = (hits[0].Normal + hits[1].Normal + hits[2].Normal + hits[3].Normal).normalized;
            output.Add(new Quad
            {
                Target = hits[0].Target,
                A = hits[0].Point + hits[0].Normal * lift,
                B = hits[1].Point + hits[1].Normal * lift,
                C = hits[2].Point + hits[2].Normal * lift,
                D = hits[3].Point + hits[3].Normal * lift,
                Normal = normal,
                SourceArea = sourceArea
            });
        }

        /// <summary>Slab test: does the ray enter <paramref name="b"/> before <paramref name="maxDistance"/>?</summary>
        public static bool RayBounds(Vector3 origin, Vector3 dir, Bounds b, float maxDistance)
        {
            float tMin = 0f, tMax = maxDistance;
            Vector3 min = b.min, max = b.max;
            for (int i = 0; i < 3; i++)
            {
                float o = origin[i], d = dir[i];
                if (Mathf.Abs(d) < 1e-9f)
                {
                    if (o < min[i] || o > max[i]) return false;
                    continue;
                }
                float t1 = (min[i] - o) / d, t2 = (max[i] - o) / d;
                if (t1 > t2) (t1, t2) = (t2, t1);
                tMin = Mathf.Max(tMin, t1);
                tMax = Mathf.Min(tMax, t2);
                if (tMin > tMax) return false;
            }
            return true;
        }

        /// <summary>Möller–Trumbore, both sides; t &gt; 1e-5 along a unit <paramref name="dir"/>.</summary>
        public static bool RayTriangle(Vector3 origin, Vector3 dir, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a;
            Vector3 p = Vector3.Cross(dir, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-10f) return false;
            float inv = 1f / det;
            Vector3 s = origin - a;
            float bu = Vector3.Dot(s, p) * inv;
            if (bu < -1e-6f || bu > 1f + 1e-6f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float bv = Vector3.Dot(dir, q) * inv;
            if (bv < -1e-6f || bu + bv > 1f + 1e-6f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 1e-5f;
        }
    }
}
