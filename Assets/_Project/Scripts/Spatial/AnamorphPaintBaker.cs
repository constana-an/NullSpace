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
