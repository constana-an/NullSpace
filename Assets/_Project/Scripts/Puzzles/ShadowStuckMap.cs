using System;
using System.Collections.Generic;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3.3 stuck upper estimate for one room with shadow surfaces, pure. The walkable plane of the room is its
    /// platforms plus every chasm cell that is solid in <b>any</b> mirror step (<see cref="ShadowSurfaceModel.UnionOfSteps"/>),
    /// on a <see cref="Cell"/> grid where a coarse cell is walkable when any of its fine cells is (so it only ever
    /// over-approximates). A body of <see cref="Radius"/> must fit; the fitting cells split into connected regions.
    /// <see cref="StuckDetector"/> uses it to decide which doors of the player's room the player could still reach:
    /// a door is departable when its region is the player's region, or holds another door (enter there, leave here).
    /// Boxes are not modelled: a box in reach makes every door departable in <see cref="StuckSolver"/> already.
    /// </summary>
    public sealed class ShadowStuckMap
    {
        public const float Cell = 0.125f;
        /// <summary>Slightly under the player's 0.35 m so the estimate stays an over-approximation.</summary>
        public const float Radius = 0.3f;
        /// <summary>A point snaps to every region within this distance (feet at an edge, a door sill next to a kerb).</summary>
        public const float SnapDistance = 0.5f;
        /// <summary>A door is anchored on the plane when its sill is this close to a surface height.</summary>
        public const float SillTolerance = 0.5f;

        readonly float m_X0, m_Z0;
        readonly int m_Nx, m_Nz;
        readonly int[] m_Region;
        readonly List<float> m_Heights = new List<float>();

        /// <summary>Number of connected regions.</summary>
        public int RegionCount { get; }

        /// <param name="interior">The room's interior in world x / z.</param>
        public ShadowStuckMap(Rect interior, IReadOnlyList<ShadowSurfaceModel> surfaces)
        {
            if (surfaces == null || surfaces.Count == 0) throw new ArgumentException("No shadow surface.", nameof(surfaces));
            m_X0 = interior.xMin;
            m_Z0 = interior.yMin;
            m_Nx = Mathf.Max(1, Mathf.CeilToInt(interior.width / Cell - 1e-4f));
            m_Nz = Mathf.Max(1, Mathf.CeilToInt(interior.height / Cell - 1e-4f));
            var walk = new bool[m_Nx * m_Nz];
            foreach (ShadowSurfaceModel surface in surfaces)
            {
                m_Heights.Add(surface.Y);
                bool[] union = surface.UnionOfSteps();
                for (int j = 0; j < m_Nz; j++)
                for (int i = 0; i < m_Nx; i++)
                {
                    int k = i + j * m_Nx;
                    if (walk[k]) continue;
                    float x = m_X0 + (i + 0.5f) * Cell, z = m_Z0 + (j + 0.5f) * Cell;
                    foreach (var (_, rect) in surface.Platforms)
                        if (rect.Contains(new Vector2(x, z))) { walk[k] = true; break; }
                    if (walk[k]) continue;
                    for (int b = 0; b < 2 && !walk[k]; b++)
                    for (int a = 0; a < 2 && !walk[k]; a++)
                    {
                        var p = new Vector2(x + (a - 0.5f) * Cell * 0.5f, z + (b - 0.5f) * Cell * 0.5f);
                        if (!surface.Grid.Contains(p)) continue;
                        Vector2Int c = surface.Grid.CellOf(p);
                        int f = c.x + c.y * surface.Grid.Nx;
                        walk[k] = !surface.Grid.IsChasm[f] || union[f];
                    }
                }
            }

            int r = Mathf.FloorToInt(Radius / Cell);
            var fits = new bool[walk.Length];
            for (int j = 0; j < m_Nz; j++)
            for (int i = 0; i < m_Nx; i++)
            {
                bool ok = walk[i + j * m_Nx];
                for (int b = -r; b <= r && ok; b++)
                for (int a = -r; a <= r && ok; a++)
                {
                    if ((a * a + b * b) * Cell * Cell > Radius * Radius + 1e-6f) continue;
                    int ii = i + a, jj = j + b;
                    ok = ii >= 0 && jj >= 0 && ii < m_Nx && jj < m_Nz && walk[ii + jj * m_Nx];
                }
                fits[i + j * m_Nx] = ok;
            }

            m_Region = new int[walk.Length];
            for (int k = 0; k < m_Region.Length; k++) m_Region[k] = -1;
            int regions = 0;
            var stack = new Stack<int>();
            for (int start = 0; start < fits.Length; start++)
            {
                if (!fits[start] || m_Region[start] >= 0) continue;
                m_Region[start] = regions;
                stack.Push(start);
                while (stack.Count > 0)
                {
                    int k = stack.Pop();
                    int i = k % m_Nx, j = k / m_Nx;
                    void Visit(int ii, int jj)
                    {
                        if (ii < 0 || jj < 0 || ii >= m_Nx || jj >= m_Nz) return;
                        int n = ii + jj * m_Nx;
                        if (!fits[n] || m_Region[n] >= 0) return;
                        m_Region[n] = regions;
                        stack.Push(n);
                    }
                    Visit(i + 1, j); Visit(i - 1, j); Visit(i, j + 1); Visit(i, j - 1);
                }
                regions++;
            }
            RegionCount = regions;
        }

        /// <summary>True when <paramref name="y"/> is at one of the surfaces' heights (within <see cref="SillTolerance"/>).</summary>
        public bool AtSurfaceHeight(float y)
        {
            foreach (float h in m_Heights)
                if (Mathf.Abs(y - h) <= SillTolerance) return true;
            return false;
        }

        /// <summary>Every region within <see cref="SnapDistance"/> of <paramref name="world"/> (x / z); empty when none.</summary>
        public HashSet<int> RegionsNear(Vector3 world)
        {
            var found = new HashSet<int>();
            int reach = Mathf.CeilToInt(SnapDistance / Cell);
            int ci = Mathf.FloorToInt((world.x - m_X0) / Cell), cj = Mathf.FloorToInt((world.z - m_Z0) / Cell);
            for (int b = -reach; b <= reach; b++)
            for (int a = -reach; a <= reach; a++)
            {
                if ((a * a + b * b) * Cell * Cell > SnapDistance * SnapDistance + 1e-6f) continue;
                int i = ci + a, j = cj + b;
                if (i < 0 || j < 0 || i >= m_Nx || j >= m_Nz) continue;
                int region = m_Region[i + j * m_Nx];
                if (region >= 0) found.Add(region);
            }
            return found;
        }

        /// <summary>
        /// Whether the door anchored at <paramref name="door"/> can be left by, for a player whose feet are at
        /// <paramref name="playerFeet"/> (null = the player is in another room). <paramref name="otherDoors"/> are the
        /// anchors of the room's other plane doors. Null result = the door is not on the plane (caller decides).
        /// </summary>
        public bool? Departable(Vector3 door, Vector3? playerFeet, IEnumerable<Vector3> otherDoors)
        {
            if (!AtSurfaceHeight(door.y)) return null;
            HashSet<int> mine = RegionsNear(door);
            if (mine.Count == 0) return null; // not on the plane after all: the ordinary rules apply
            if (playerFeet == null) return true;
            if (!AtSurfaceHeight(playerFeet.Value.y)) return true; // falling, in the pit, elsewhere: over-approximate
            HashSet<int> player = RegionsNear(playerFeet.Value);
            if (player.Count == 0 || player.Overlaps(mine)) return true; // unknown position: stay an over-approximation
            if (otherDoors != null)
                foreach (Vector3 other in otherDoors)
                    if (RegionsNear(other).Overlaps(mine)) return true;
            return false;
        }
    }
}
