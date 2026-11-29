using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 B2 fix (Playtest_Ch5_ExpertReview_v1 follow-up): the analytic walkable edge of a shadow surface, pure. The cells
    /// (and the colliders) are the chasm cells whose four corners all lie in a shadow polygon (shadow rule) or none does
    /// (light rule; <see cref="ShadowMask.SolidCells"/>). A point q whose margin to every edge of a polygon is at least
    /// <c>cell (|nx| + |nz|)</c> has its whole cell (corners within one cell of q on each axis) on that side of the edge, so
    /// <see cref="Margin"/> &gt; 0 means "q lies in a solid cell": its 0 contour is the inner envelope of the cells'
    /// staircase, a straight line along every polygon edge. SHD_Boullee_ShadowSurface draws the night slab's lip and
    /// outer edge on it (smooth, never wider than the collider) from the half-planes packed by <see cref="Pack"/>.
    /// </summary>
    public static class ShadowEdgeField
    {
        public const int MaxPolygons = 32;
        public const int MaxEdges = 8;
        /// <summary>Texels per polygon row: <see cref="MaxEdges"/> half-planes (nx, nz, h, inset) + the bounding box.</summary>
        public const int Width = MaxEdges + 1;
        /// <summary>Polygons whose bounding box is farther than this (m) are skipped (their margin there is beyond
        /// <see cref="Reach"/> in magnitude: box shadows have no interior angle under 90 degrees).</summary>
        public const float SkipMetres = 1.5f;
        /// <summary>The margin is exact (for the drawing) within this distance of the edge.</summary>
        public const float Reach = 0.9f;
        static readonly Color Unused = new Color(0f, 0f, 1e6f, 0f);   // 0·q - 1e6: never the largest half-plane

        public static Color[] NewTexels() => new Color[Width * MaxPolygons];

        /// <summary>Packs counter-clockwise convex <paramref name="polygons"/> (ShadowBridgeMath.ShadowPolygon) as rows of
        /// outward half-planes n·q &lt;= h with their cell inset. Returns the row count, or 0 when a polygon does not fit
        /// (more than <see cref="MaxEdges"/> edges, or more than <see cref="MaxPolygons"/>): the shader then keeps its
        /// mask-only edge (an incomplete set would claim walkable ground that is not).</summary>
        public static int Pack(IReadOnlyList<Vector2[]> polygons, float cell, Color[] texels)
        {
            int n = 0;
            if (polygons != null)
                foreach (Vector2[] poly in polygons)
                {
                    if (poly == null || poly.Length < 3) continue;   // empty shadow (caster above the plane): no cell
                    if (poly.Length > MaxEdges || n >= MaxPolygons) { n = 0; break; }
                    int row = n * Width;
                    Vector2 min = poly[0], max = poly[0];
                    for (int i = 0; i < MaxEdges; i++)
                    {
                        if (i >= poly.Length) { texels[row + i] = Unused; continue; }
                        Vector2 a = poly[i], d = poly[(i + 1) % poly.Length] - a;
                        min = Vector2.Min(min, a);
                        max = Vector2.Max(max, a);
                        float len = d.magnitude;
                        if (len < 1e-6f) { texels[row + i] = Unused; continue; }
                        var nrm = new Vector2(d.y, -d.x) / len;   // outward for a counter-clockwise polygon
                        texels[row + i] = new Color(nrm.x, nrm.y, Vector2.Dot(nrm, a), cell * (Mathf.Abs(nrm.x) + Mathf.Abs(nrm.y)));
                    }
                    texels[row + MaxEdges] = new Color(min.x, min.y, max.x, max.y);
                    n++;
                }
            for (int k = n * Width; k < texels.Length; k++) texels[k] = Unused;
            return n;
        }

        /// <summary>
        /// Signed distance (m, exact within <see cref="Reach"/> along an edge) to the boundary of the region every point of
        /// which lies in a solid cell; &gt; 0 inside. Same arithmetic as SHD_Boullee_ShadowSurface's <c>EdgeMargin</c>.
        /// </summary>
        public static float Margin(Color[] texels, int count, Vector2 q, bool lightIsSolid)
        {
            float w = lightIsSolid ? 1e4f : -1e4f;
            for (int k = 0; k < count; k++)
            {
                Color bb = texels[k * Width + MaxEdges];
                if (q.x < bb.r - SkipMetres || q.y < bb.g - SkipMetres || q.x > bb.b + SkipMetres || q.y > bb.a + SkipMetres) continue;
                float m = -1e9f;
                for (int i = 0; i < MaxEdges; i++)
                {
                    Color e = texels[k * Width + i];
                    m = Mathf.Max(m, e.r * q.x + e.g * q.y - e.b + (lightIsSolid ? -e.a : e.a));
                }
                w = lightIsSolid ? Mathf.Min(w, m) : Mathf.Max(w, -m);
            }
            return w;
        }
    }
}
