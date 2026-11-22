using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Spatial
{
    /// <summary>
    /// Ch5 §3.3: the cell grid over a shadow surface (x, z), its cell size and which cells are platforms (named
    /// rectangles that are always walkable; the rest is the chasm whose cells the shadow makes solid). A level's
    /// <c>shadowSurfaces[].area</c> is all chasm; platforms exist for design tests and the stuck estimate.
    /// </summary>
    public sealed class ShadowGrid
    {
        public readonly float X0, Z0, Cell;
        public readonly int Nx, Nz;
        public readonly bool[] IsChasm;
        readonly List<(string id, Rect rect)> m_Platforms = new List<(string, Rect)>();

        public ShadowGrid(float x0, float z0, float x1, float z1, float cell = ShadowBridgeMath.CellSize,
            IEnumerable<(string id, Rect rect)> platforms = null)
        {
            X0 = x0; Z0 = z0; Cell = cell;
            Nx = Mathf.RoundToInt((x1 - x0) / cell);
            Nz = Mathf.RoundToInt((z1 - z0) / cell);
            if (platforms != null) m_Platforms.AddRange(platforms);
            IsChasm = new bool[Nx * Nz];
            for (int j = 0; j < Nz; j++)
            for (int i = 0; i < Nx; i++)
                IsChasm[i + j * Nx] = PlatformAt(CenterOf(i, j)) == null;
        }

        public Vector2 CenterOf(int i, int j) => new Vector2(X0 + (i + 0.5f) * Cell, Z0 + (j + 0.5f) * Cell);

        public Vector2Int CellOf(Vector2 p) => new Vector2Int(
            Mathf.Clamp(Mathf.FloorToInt((p.x - X0) / Cell), 0, Nx - 1),
            Mathf.Clamp(Mathf.FloorToInt((p.y - Z0) / Cell), 0, Nz - 1));

        public bool Contains(Vector2 p) => p.x >= X0 && p.y >= Z0 && p.x <= X0 + Nx * Cell && p.y <= Z0 + Nz * Cell;

        public string PlatformAt(Vector2 p)
        {
            foreach (var (id, rect) in m_Platforms)
                if (rect.Contains(p)) return id;
            return null;
        }
    }
}
