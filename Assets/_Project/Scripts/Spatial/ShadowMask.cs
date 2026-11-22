using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §3.3 runtime side of the shadow bridge, pure: the solid cells of a surface (same result as
    /// <see cref="ShadowBridgeMath.SolidCells"/>, but each shadow polygon only visits the grid corners inside its bounding
    /// box, so a recompute while a box is pushed stays well under a millisecond) and the mask texture the surface shader
    /// reads. The mask and the colliders come from the same cell array, so the picture and the floor agree at any
    /// distance and never depend on a shadow map.
    /// </summary>
    public static class ShadowMask
    {
        /// <summary>Texel byte values: R = solid now, G = solid in the previewed step, B = chasm (drawn at all).</summary>
        public const byte On = 255;

        /// <summary>
        /// Solid cells of <paramref name="grid"/>: chasm cells whose four corners are all in shadow (shadow rule) or none
        /// is (light rule). Identical to <see cref="ShadowBridgeMath.SolidCells"/> (EditMode test).
        /// </summary>
        public static bool[] SolidCells(ShadowGrid grid, IReadOnlyList<Vector2[]> shadows, bool lightIsSolid)
        {
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            int cx = grid.Nx + 1, cz = grid.Nz + 1;
            var corner = new bool[cx * cz];
            if (shadows != null)
                foreach (Vector2[] poly in shadows)
                {
                    if (poly == null || poly.Length < 3) continue;
                    Vector2 min = poly[0], max = poly[0];
                    foreach (Vector2 p in poly) { min = Vector2.Min(min, p); max = Vector2.Max(max, p); }
                    int i0 = Mathf.Max(0, Mathf.FloorToInt((min.x - grid.X0) / grid.Cell) - 1);
                    int i1 = Mathf.Min(cx - 1, Mathf.CeilToInt((max.x - grid.X0) / grid.Cell) + 1);
                    int j0 = Mathf.Max(0, Mathf.FloorToInt((min.y - grid.Z0) / grid.Cell) - 1);
                    int j1 = Mathf.Min(cz - 1, Mathf.CeilToInt((max.y - grid.Z0) / grid.Cell) + 1);
                    for (int j = j0; j <= j1; j++)
                    for (int i = i0; i <= i1; i++)
                    {
                        int k = i + j * cx;
                        if (corner[k]) continue;
                        // Same expression as ShadowBridgeMath.SolidCells, so float rounding agrees exactly.
                        corner[k] = ShadowBridgeMath.Inside(poly, new Vector2(grid.X0 + i * grid.Cell, grid.Z0 + j * grid.Cell));
                    }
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
        /// One texel per cell, row-major from (X0, Z0) like the grid: R = <paramref name="current"/>, G =
        /// <paramref name="preview"/> (all off when null), B = chasm, A = 255.
        /// </summary>
        public static Color32[] Pack(ShadowGrid grid, bool[] current, bool[] preview, Color32[] reuse = null)
        {
            int n = grid.Nx * grid.Nz;
            if (current == null || current.Length != n) throw new ArgumentException("Current cells do not match the grid.", nameof(current));
            if (preview != null && preview.Length != n) throw new ArgumentException("Preview cells do not match the grid.", nameof(preview));
            Color32[] texels = reuse != null && reuse.Length == n ? reuse : new Color32[n];
            for (int k = 0; k < n; k++)
                texels[k] = new Color32(current[k] ? On : (byte)0, preview != null && preview[k] ? On : (byte)0,
                    grid.IsChasm[k] ? On : (byte)0, On);
            return texels;
        }
    }
}
