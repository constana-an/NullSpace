using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3.3 stuck upper estimate for one room with shadow surfaces, pure. The walkable plane of the room is its
    /// platforms plus every chasm cell that is solid in <b>any</b> mirror step (<see cref="ShadowSurfaceModel.UnionOfSteps"/>),
    /// on a <see cref="Cell"/> grid where a coarse cell is walkable when any of its fine cells is (so it only ever
    /// over-approximates). A body centre is held within <see cref="SupportRadius"/> of walkable floor (support model), and
    /// held regions closer than <see cref="JumpReach"/> are joined (gap jumps); the result splits into connected regions.
    /// <see cref="StuckDetector"/> uses it to decide which doors of the player's room the player could still reach:
    /// a door is departable when its region is the player's region, or holds another door (enter there, leave here).
    /// Boxes are not modelled: a box in reach makes every door departable in <see cref="StuckSolver"/> already.
    /// </summary>
    public sealed class ShadowStuckMap
    {
        public const float Cell = 0.125f;
        /// <summary>Support model (ch5_geometry.SUPPORT_RADIUS): floor this close to the body axis holds the player.</summary>
        public const float SupportRadius = 0.34f;
        /// <summary>A running jump across open chasm, edge to edge of the held regions (the motor clears about 3.8 m flat;
        /// held regions already reach SupportRadius past the floor's edge, so this stays an over-approximation).</summary>
        public const float JumpReach = 3.8f;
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
        /// <param name="surfaces">Every authored surface in the room, regardless of time.</param>
        /// <param name="layout">When it has a night light, use both lights over the entire yaw range.</param>
        public ShadowStuckMap(Rect interior, IReadOnlyList<ShadowSurfaceModel> surfaces, LevelLayout layout = null)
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
                bool[] union = layout != null && layout.HasNight ? UnionOfLights(layout, surface) : surface.UnionOfSteps();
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

            // Support model (user 2026-11-24, continuous-mirror amendment §7.3): a body centre is held up wherever walkable
            // floor lies within SupportRadius of it (cells of any width carry the player).
            int r = Mathf.CeilToInt(SupportRadius / Cell);   // a coarse cell is walkable when any fine cell is: over-approximates
            var held = new bool[walk.Length];
            for (int j = 0; j < m_Nz; j++)
            for (int i = 0; i < m_Nx; i++)
            {
                bool ok = false;
                for (int b = -r; b <= r && !ok; b++)
                for (int a = -r; a <= r && !ok; a++)
                {
                    if ((a * a + b * b) * Cell * Cell > SupportRadius * SupportRadius + 1e-6f) continue;
                    int ii = i + a, jj = j + b;
                    ok = ii >= 0 && jj >= 0 && ii < m_Nx && jj < m_Nz && walk[ii + jj * m_Nx];
                }
                held[i + j * m_Nx] = ok;
            }
            var fits = held;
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
            RegionCount = JoinByJumps(regions);
        }

        static bool[] UnionOfLights(LevelLayout layout, ShadowSurfaceModel surface)
        {
            MirrorLayout mirror = layout.mirrors.Find(m => m.id == surface.MirrorId);
            var union = new bool[surface.Grid.Nx * surface.Grid.Nz];
            List<float> yaws = mirror.YawSamples();
            foreach (TimeOfDay time in new[] { TimeOfDay.Day, TimeOfDay.Night })
            {
                // a fed mirror (moon well, Zone_D_Night_MoonRelay §3.3) is taken as lit: only ever reports less stuck
                Vector3 incoming = layout.IncomingLight(mirror, time);
                for (int i = 0; i < yaws.Count; i++)
                {
                    float yaw = yaws[i];
                    float left = i == 0 ? 0f : yaw - yaws[i - 1];
                    float right = i + 1 == yaws.Count ? mirror.YawMax - yaw : yaws[i + 1] - yaw;
                    // The nearest sample covers half of each adjacent interval (and any endpoint rounding remainder).
                    float angle = Mathf.Max(left * 0.5f, i + 1 == yaws.Count ? right : right * 0.5f) * Mathf.Deg2Rad;
                    // The normal moves by at most angle radians. In d - 2(d·n)n this moves the reflection by at most 4*angle.
                    float drift = 4f * angle;
                    bool hasLight = layout.TryLightAt(mirror, yaw, time, true, out Vector3 light);
                    if (!hasLight)
                    {
                        if (angle == 0f) continue;
                        Vector3 normal = ShadowBridgeMath.MirrorNormal(mirror.tilt, yaw);
                        if (Vector3.Dot(incoming, normal) >= angle + 1e-6f) continue;
                        light = ShadowBridgeMath.Reflect(incoming, normal);
                        if (light.y > ShadowBridgeMath.NoLightY + drift + 1e-6f) continue;
                    }

                    float down = -light.y;
                    float minDown = time == TimeOfDay.Night
                        ? Mathf.Max(-ShadowBridgeMath.NoLightY, down - drift)
                        : down - drift;
                    if (minDown <= 1e-4f)
                    {
                        // Day projection can be unbounded near horizontal, including on a night-only surface.
                        Array.Copy(surface.Grid.IsChasm, union, union.Length);
                        return union;
                    }

                    var shadows = new List<Vector2[]>(surface.Casters.Count);
                    foreach (ShadowSurfaceModel.Caster caster in surface.Casters)
                    {
                        Vector3 half = caster.Size * 0.5f;
                        float top = caster.Center.y + half.y;
                        if (top <= surface.Y) continue;
                        // At any caster height the projected rectangle moves by at most this margin on either axis.
                        // Inflate shadows that can support the player and shrink shadows that can block support.
                        float margin = (top - surface.Y) * drift / minDown
                            * (1f + Mathf.Max(Mathf.Abs(light.x), Mathf.Abs(light.z)) / down);
                        if (drift > 0f) margin += 1e-5f;
                        if (surface.LightIsSolid) margin = -margin;
                        var footprint = new Vector2(half.x + margin, half.z + margin);
                        if (footprint.x <= 0f || footprint.y <= 0f) continue;
                        shadows.Add(ShadowBridgeMath.ShadowPolygon(new Vector2(caster.Center.x, caster.Center.z),
                            footprint, caster.Center.y - half.y, top, light, surface.Y));
                    }
                    bool[] solid = ShadowMask.SolidCells(surface.Grid, shadows, surface.LightIsSolid);
                    for (int k = 0; k < union.Length; k++) union[k] |= solid[k];
                }
            }
            return union;
        }

        /// <summary>
        /// Gap jumps: regions whose edge cells come within <see cref="JumpReach"/> of each other (Euclidean, cell centres)
        /// become one region. Edge cells are bucketed by JumpReach, so only neighbouring buckets are compared.
        /// </summary>
        int JoinByJumps(int regions)
        {
            if (regions < 2) return regions;
            int nx = m_Nx, nz = m_Nz;
            var parent = new int[regions];
            for (int k = 0; k < regions; k++) parent[k] = k;
            int Find(int a) { while (parent[a] != a) a = parent[a] = parent[parent[a]]; return a; }
            int bucket = Mathf.Max(1, Mathf.CeilToInt(JumpReach / Cell));
            var buckets = new Dictionary<(int, int), List<int>>();
            for (int k = 0; k < m_Region.Length; k++)
            {
                if (m_Region[k] < 0) continue;
                int i = k % nx, j = k / nx;
                bool edge = i == 0 || j == 0 || i == nx - 1 || j == nz - 1
                            || m_Region[k - 1] < 0 || m_Region[k + 1] < 0 || m_Region[k - nx] < 0 || m_Region[k + nx] < 0;
                if (!edge) continue;
                var key = (i / bucket, j / bucket);
                if (!buckets.TryGetValue(key, out List<int> list)) buckets[key] = list = new List<int>();
                list.Add(k);
            }
            float limit = JumpReach / Cell;
            limit *= limit;
            foreach (var pair in buckets)
            foreach (int k in pair.Value)
            {
                int i = k % nx, j = k / nx;
                for (int db = -1; db <= 1; db++)
                for (int da = -1; da <= 1; da++)
                {
                    if (!buckets.TryGetValue((pair.Key.Item1 + da, pair.Key.Item2 + db), out List<int> other)) continue;
                    foreach (int n in other)
                    {
                        int ra = Find(m_Region[k]), rb = Find(m_Region[n]);
                        if (ra == rb) continue;
                        int di = n % nx - i, dj = n / nx - j;
                        if (di * di + dj * dj <= limit) parent[ra] = rb;
                    }
                }
            }
            var index = new Dictionary<int, int>();
            for (int k = 0; k < m_Region.Length; k++)
            {
                if (m_Region[k] < 0) continue;
                int root = Find(m_Region[k]);
                if (!index.TryGetValue(root, out int id)) index[root] = id = index.Count;
                m_Region[k] = id;
            }
            return index.Count;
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
