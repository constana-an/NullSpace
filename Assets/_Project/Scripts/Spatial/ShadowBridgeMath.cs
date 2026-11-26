using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §3.3 shadow bridge, pure deterministic geometry, no GameObjects. Ported from the chapter 5 prototype
    /// (<c>Ch5_Proto_ShadowBridge.md</c>). The light is directional and takes a few discrete directions (one per mirror
    /// step: the level <c>sun</c> reflected by the mirror). Each caster is an axis-aligned box; its shadow on the surface
    /// plane y = surfaceY is the convex hull of its corners projected along the light (exact). The surface is a grid of
    /// square <see cref="CellSize"/> cells; a cell is solid when all four of its corners are in shadow ("shadow is floor")
    /// or none is ("light is floor", the second material, O4), so the collider never reaches into the wrong region.
    /// Solid cells merge greedily into rectangles, one BoxCollider each. Coordinates are (x, z) on the surface plane.
    /// </summary>
    public static class ShadowBridgeMath
    {
        /// <summary>§3.3: the solid-cell grid pitch (the prototype used 0.125 m).</summary>
        public const float CellSize = 0.0625f;

        /// <summary>Mirror normal from its tilt (elevation of the normal above horizontal) and yaw (0 = facing +Z).</summary>
        public static Vector3 MirrorNormal(float tiltDegrees, float yawDegrees)
        {
            float t = tiltDegrees * Mathf.Deg2Rad, y = yawDegrees * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(t) * Mathf.Sin(y), Mathf.Sin(t), Mathf.Cos(t) * Mathf.Cos(y));
        }

        /// <summary>Direction of travel after a mirror (d − 2(d·n)n), normalized.</summary>
        public static Vector3 Reflect(Vector3 incoming, Vector3 normal)
        {
            Vector3 d = incoming.normalized, n = normal.normalized;
            return (d - 2f * Vector3.Dot(d, n) * n).normalized;
        }

        /// <summary>The light of one mirror step: <paramref name="sun"/> (direction of travel) reflected by the mirror.</summary>
        public static Vector3 StepLight(Vector3 sun, float tiltDegrees, float yawDegrees) =>
            Reflect(sun, MirrorNormal(tiltDegrees, yawDegrees));

        /// <summary>
        /// Ch5_Night_Amendment §2.2: a reflection with <c>L.y</c> above this is no light (the day rule's flat limit; the
        /// day validation keeps every sun reflection below it, so only the moon can produce "no light").
        /// </summary>
        public const float NoLightY = -0.2f;

        /// <summary>
        /// Ch5_Night_Amendment §2 (check_ch5.light_at): the mirror's reflected light. Day: exactly
        /// <see cref="StepLight"/> of <paramref name="light"/> (the sun), always true. Night: <paramref name="light"/> is
        /// the moon; false (no light) when it hits the mirror's back (dot(moon, normal) ≥ 0) or the reflection is (nearly)
        /// flat or rising (<c>reflected.y &gt; </c><see cref="NoLightY"/>).
        /// </summary>
        public static bool TryLight(Vector3 light, float tiltDegrees, float yawDegrees, bool night, out Vector3 reflected)
        {
            if (!night)
            {
                reflected = StepLight(light, tiltDegrees, yawDegrees);
                return true;
            }
            Vector3 n = MirrorNormal(tiltDegrees, yawDegrees);
            if (Vector3.Dot(light.normalized, n) >= 0f)
            {
                reflected = Vector3.zero;
                return false;
            }
            reflected = Reflect(light, n);
            if (reflected.y > NoLightY)
            {
                reflected = Vector3.zero;
                return false;
            }
            return true;
        }

        /// <summary>
        /// Shadow of an axis-aligned box on the plane y = <paramref name="planeY"/> under directional light travelling
        /// along <paramref name="light"/> (must point down). The part of the box below the plane casts nothing on it.
        /// Returns a counter-clockwise convex polygon in (x, z), or an empty array when the box is entirely below.
        /// </summary>
        public static Vector2[] ShadowPolygon(Vector2 center, Vector2 half, float bottom, float top, Vector3 light, float planeY)
        {
            if (light.y >= -1e-4f) throw new ArgumentException("Light must travel downward.", nameof(light));
            float lo = Mathf.Max(bottom, planeY);
            if (top <= lo) return Array.Empty<Vector2>();
            var points = new List<Vector2>(8);
            foreach (float y in new[] { lo, top })
            foreach (float sx in new[] { -half.x, half.x })
            foreach (float sz in new[] { -half.y, half.y })
            {
                float k = (planeY - y) / light.y; // >= 0: back along the ray down to the plane
                points.Add(new Vector2(center.x + sx + light.x * k, center.y + sz + light.z * k));
            }
            return ConvexHull(points);
        }

        /// <summary>Andrew's monotone chain; counter-clockwise, collinear points dropped.</summary>
        public static Vector2[] ConvexHull(List<Vector2> input)
        {
            var pts = new List<Vector2>(input);
            pts.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            if (pts.Count < 3) return pts.ToArray();
            var hull = new Vector2[pts.Count * 2];
            int k = 0;
            for (int i = 0; i < pts.Count; i++)
            {
                while (k >= 2 && Cross(hull[k - 2], hull[k - 1], pts[i]) <= 0f) k--;
                hull[k++] = pts[i];
            }
            for (int i = pts.Count - 2, t = k + 1; i >= 0; i--)
            {
                while (k >= t && Cross(hull[k - 2], hull[k - 1], pts[i]) <= 0f) k--;
                hull[k++] = pts[i];
            }
            Array.Resize(ref hull, k - 1);
            return hull;
        }

        static float Cross(Vector2 o, Vector2 a, Vector2 b) => (a.x - o.x) * (b.y - o.y) - (a.y - o.y) * (b.x - o.x);

        /// <summary>Inside or on the edge of a counter-clockwise convex polygon.</summary>
        public static bool Inside(Vector2[] poly, Vector2 p)
        {
            if (poly.Length < 3) return false;
            for (int i = 0; i < poly.Length; i++)
                if (Cross(poly[i], poly[(i + 1) % poly.Length], p) < -1e-5f) return false;
            return true;
        }

        /// <summary>
        /// Solid cells of the surface grid. Only cells of the chasm (<see cref="ShadowGrid.IsChasm"/>, i.e. not a
        /// platform) can be solid. Cell (i, j) spans x ∈ [x0 + i·c, x0 + (i+1)·c], z likewise.
        /// </summary>
        public static bool[] SolidCells(ShadowGrid grid, IReadOnlyList<Vector2[]> shadows, bool lightIsSolid)
        {
            int cx = grid.Nx + 1, cz = grid.Nz + 1;
            var corner = new bool[cx * cz];
            for (int j = 0; j < cz; j++)
            for (int i = 0; i < cx; i++)
            {
                var p = new Vector2(grid.X0 + i * grid.Cell, grid.Z0 + j * grid.Cell);
                bool shade = false;
                for (int s = 0; s < shadows.Count && !shade; s++) shade = Inside(shadows[s], p);
                corner[i + j * cx] = shade;
            }
            var solid = new bool[grid.Nx * grid.Nz];
            for (int j = 0; j < grid.Nz; j++)
            for (int i = 0; i < grid.Nx; i++)
            {
                int idx = i + j * grid.Nx;
                if (!grid.IsChasm[idx]) continue;
                bool a = corner[i + j * cx], b = corner[i + 1 + j * cx], c = corner[i + (j + 1) * cx], d = corner[i + 1 + (j + 1) * cx];
                solid[idx] = lightIsSolid ? !(a || b || c || d) : a && b && c && d;
            }
            return solid;
        }

        /// <summary>
        /// §3.3 StuckSolver upper estimate: a cell is solid in the union when it is solid in any mirror step. All arrays
        /// must have the same length (one grid).
        /// </summary>
        public static bool[] UnionCells(IReadOnlyList<bool[]> steps)
        {
            if (steps == null || steps.Count == 0) throw new ArgumentException("At least one step is needed.", nameof(steps));
            var union = new bool[steps[0].Length];
            foreach (bool[] step in steps)
            {
                if (step.Length != union.Length) throw new ArgumentException("Steps of different grids.", nameof(steps));
                for (int k = 0; k < union.Length; k++) union[k] |= step[k];
            }
            return union;
        }

        /// <summary>True when at least one chasm cell is lit (no corner in shadow) — §3.2's "every step lets light in" warning.</summary>
        public static bool AnyLitCell(ShadowGrid grid, IReadOnlyList<Vector2[]> shadows) =>
            Array.IndexOf(ShadowMask.SolidCells(grid, shadows, lightIsSolid: true), true) >= 0;   // same cells, bounded per polygon

        /// <summary>Greedy merge of true cells into rectangles (x, z, width, depth in cells); covers each true cell once.</summary>
        public static List<RectInt> MergeRects(bool[] cells, int nx, int nz)
        {
            var used = new bool[cells.Length];
            var rects = new List<RectInt>();
            for (int j = 0; j < nz; j++)
            for (int i = 0; i < nx; i++)
            {
                if (!cells[i + j * nx] || used[i + j * nx]) continue;
                int w = 1;
                while (i + w < nx && cells[i + w + j * nx] && !used[i + w + j * nx]) w++;
                int h = 1;
                while (j + h < nz)
                {
                    bool full = true;
                    for (int k = 0; k < w && full; k++) full = cells[i + k + (j + h) * nx] && !used[i + k + (j + h) * nx];
                    if (!full) break;
                    h++;
                }
                for (int b = 0; b < h; b++)
                for (int a = 0; a < w; a++) used[i + a + (j + b) * nx] = true;
                rects.Add(new RectInt(i, j, w, h));
            }
            return rects;
        }

        /// <summary>
        /// Which platforms a body of <paramref name="radius"/> can walk to from <paramref name="start"/> (x, z) when the
        /// walkable set is platforms ∪ solid cells: flood fill over cell centres whose whole disc is walkable. Used by
        /// design tests (each mirror step opens exactly the intended crossing) and, on <see cref="UnionCells"/>, by the
        /// stuck check's upper estimate.
        /// </summary>
        public static HashSet<string> ReachablePlatforms(ShadowGrid grid, bool[] solid, Vector2 start, float radius)
        {
            bool Walk(int i, int j) => i >= 0 && j >= 0 && i < grid.Nx && j < grid.Nz && (!grid.IsChasm[i + j * grid.Nx] || solid[i + j * grid.Nx]);
            int r = Mathf.CeilToInt(radius / grid.Cell);
            bool Fits(int i, int j)
            {
                for (int b = -r; b <= r; b++)
                for (int a = -r; a <= r; a++)
                    if ((a * a + b * b) * grid.Cell * grid.Cell <= radius * radius + 1e-6f && !Walk(i + a, j + b)) return false;
                return true;
            }
            var reached = new HashSet<string>();
            Vector2Int s = grid.CellOf(start);
            if (!Fits(s.x, s.y)) return reached;
            var seen = new bool[grid.Nx * grid.Nz];
            var stack = new Stack<Vector2Int>();
            stack.Push(s);
            seen[s.x + s.y * grid.Nx] = true;
            while (stack.Count > 0)
            {
                Vector2Int c = stack.Pop();
                string platform = grid.PlatformAt(grid.CenterOf(c.x, c.y));
                if (platform != null) reached.Add(platform);
                foreach (var d in new[] { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down })
                {
                    Vector2Int n = c + d;
                    if (n.x < 0 || n.y < 0 || n.x >= grid.Nx || n.y >= grid.Nz || seen[n.x + n.y * grid.Nx] || !Fits(n.x, n.y)) continue;
                    seen[n.x + n.y * grid.Nx] = true;
                    stack.Push(n);
                }
            }
            return reached;
        }
    }
}
