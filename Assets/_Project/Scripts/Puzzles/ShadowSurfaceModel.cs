using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NullSpace.Spatial;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Ch5 §3 one shadow surface, pure (no GameObjects; EditMode-testable): its grid over <c>area</c> (world x / z),
    /// the platforms that interrupt it (Blocks of its room whose top is at the surface height — banks and islands are
    /// ordinary level fixtures), the authored casters, and the light of each step of its mirror. Answers "which cells are
    /// solid at step s with these extra casters (boxes)", "is this point walkable" and "is the player on the bridge".
    /// </summary>
    public sealed class ShadowSurfaceModel
    {
        /// <summary>A Block counts as a platform of the surface when its top is this close to the surface height.</summary>
        public const float PlatformTopTolerance = 0.05f;
        /// <summary>Feet this far below the surface still count as "on it" (snap / skin).</summary>
        public const float OnBridgeBelow = 0.35f;
        /// <summary>Feet up to this high above the surface still count as "on it" (a jump lands back on the bridge).</summary>
        public const float OnBridgeAbove = 1.6f;

        public readonly struct Caster
        {
            public readonly string Id;
            public readonly Vector3 Center, Size;
            public Caster(string id, Vector3 center, Vector3 size) { Id = id; Center = center; Size = size; }
        }

        public string Id { get; }
        public string RoomId { get; }
        public string MirrorId { get; }
        public string PitId { get; }
        public bool LightIsSolid { get; }
        /// <summary>World height of the walkable plane.</summary>
        public float Y { get; }
        public ShadowGrid Grid { get; }
        public IReadOnlyList<(string id, Rect rect)> Platforms => m_Platforms;
        public IReadOnlyList<Caster> Casters => m_Casters;
        /// <summary>Stepped mirrors: number of steps; continuous mirrors: 0 (use the yaw overloads).</summary>
        public int StepCount => m_Lights.Length;
        /// <summary>The mirror turns continuously (<see cref="MirrorLayout.yawRange"/>).</summary>
        public bool IsContinuous => m_Mirror.IsContinuous;

        readonly List<(string id, Rect rect)> m_Platforms = new List<(string, Rect)>();
        readonly List<Caster> m_Casters = new List<Caster>();
        readonly Vector3[] m_Lights;
        readonly LevelLayout m_Level;
        readonly MirrorLayout m_Mirror;

        public ShadowSurfaceModel(LevelLayout level, ShadowSurfaceLayout surface)
        {
            if (level == null) throw new ArgumentNullException(nameof(level));
            if (surface == null) throw new ArgumentNullException(nameof(surface));
            RoomLayout room = level.Room(surface.roomId)
                              ?? throw new FormatException($"Level '{level.levelId}': shadow surface '{surface.id}' names unknown room '{surface.roomId}'.");
            MirrorLayout mirror = level.MirrorOf(surface)
                                  ?? throw new FormatException($"Level '{level.levelId}': shadow surface '{surface.id}' has no mirror.");
            Id = surface.id;
            RoomId = room.roomId;
            MirrorId = mirror.id;
            PitId = string.IsNullOrEmpty(surface.pitReturn) ? null : surface.pitReturn;
            LightIsSolid = surface.IsLightRule;
            Y = surface.y;
            m_Platforms.AddRange(PlatformsOf(room, surface.y));
            AreaLayout a = surface.area;
            Grid = new ShadowGrid(a.xMin, a.zMin, a.xMax, a.zMax, ShadowBridgeMath.CellSize, m_Platforms);
            foreach (CasterLayout caster in level.casters)
                if (caster.roomId == room.roomId) m_Casters.Add(new Caster(caster.id, caster.center, caster.size));
            m_Level = level;
            m_Mirror = mirror;
            m_Lights = new Vector3[mirror.IsContinuous ? 0 : mirror.yawSteps.Count];
            for (int step = 0; step < m_Lights.Length; step++) m_Lights[step] = level.LightOf(mirror, step);
        }

        /// <summary>
        /// Blocks of a fixed room whose top is at <paramref name="surfaceY"/> (world), as world x / z rectangles named by
        /// fixture id (or "Block_&lt;index&gt;").
        /// </summary>
        public static List<(string id, Rect rect)> PlatformsOf(RoomLayout room, float surfaceY)
        {
            var platforms = new List<(string, Rect)>();
            if (room?.fixtures == null) return platforms;
            for (int k = 0; k < room.fixtures.Count; k++)
            {
                FixtureLayout f = room.fixtures[k];
                if (f == null || !f.IsBlock) continue;
                Vector3 c = room.position + f.center;
                if (Mathf.Abs(c.y + f.size.y * 0.5f - surfaceY) > PlatformTopTolerance) continue;
                platforms.Add((string.IsNullOrEmpty(f.id) ? $"Block_{k}" : f.id,
                    new Rect(c.x - f.size.x * 0.5f, c.z - f.size.z * 0.5f, f.size.x, f.size.z)));
            }
            return platforms;
        }

        /// <summary>Light (direction of travel) at mirror step <paramref name="step"/>.</summary>
        public Vector3 Light(int step) => m_Lights[step];

        /// <summary>Light with the mirror normal at <paramref name="yaw"/> degrees (continuous mirrors; any yaw works).</summary>
        public Vector3 LightAtYaw(float yaw) => m_Level.LightAt(m_Mirror, yaw);

        /// <summary>Shadow polygon of one axis-aligned box under step <paramref name="step"/>'s light.</summary>
        public Vector2[] ShadowOf(Vector3 center, Vector3 size, int step) => ShadowUnder(center, size, m_Lights[step]);

        Vector2[] ShadowUnder(Vector3 center, Vector3 size, Vector3 light) =>
            ShadowBridgeMath.ShadowPolygon(new Vector2(center.x, center.z), new Vector2(size.x, size.z) * 0.5f,
                center.y - size.y * 0.5f, center.y + size.y * 0.5f, light, Y);

        /// <summary>Shadow polygons of the authored casters plus <paramref name="extra"/> (boxes) at a step.</summary>
        public List<Vector2[]> Shadows(int step, IEnumerable<(Vector3 center, Vector3 size)> extra = null) =>
            ShadowsUnder(m_Lights[step], extra);

        /// <summary>As <see cref="Shadows"/>, with the mirror at <paramref name="yaw"/>.</summary>
        public List<Vector2[]> ShadowsAtYaw(float yaw, IEnumerable<(Vector3 center, Vector3 size)> extra = null) =>
            ShadowsUnder(LightAtYaw(yaw), extra);

        List<Vector2[]> ShadowsUnder(Vector3 light, IEnumerable<(Vector3 center, Vector3 size)> extra)
        {
            var shadows = new List<Vector2[]>(m_Casters.Count + 2);
            foreach (Caster c in m_Casters) shadows.Add(ShadowUnder(c.Center, c.Size, light));
            if (extra != null)
                foreach (var (center, size) in extra) shadows.Add(ShadowUnder(center, size, light));
            return shadows;
        }

        /// <summary>Solid chasm cells at a step (§3.1.2 shadow rule, or §3.1.3 light rule).</summary>
        public bool[] Solid(int step, IEnumerable<(Vector3 center, Vector3 size)> extra = null) =>
            ShadowMask.SolidCells(Grid, Shadows(step, extra), LightIsSolid);

        /// <summary>Solid chasm cells with the mirror at <paramref name="yaw"/> degrees.</summary>
        public bool[] SolidAtYaw(float yaw, IEnumerable<(Vector3 center, Vector3 size)> extra = null) =>
            ShadowMask.SolidCells(Grid, ShadowsAtYaw(yaw, extra), LightIsSolid);

        /// <summary>
        /// §3.3 stuck upper estimate: solid in any step, or (continuous) at any <see cref="MirrorLayout.YawSample"/>°
        /// sample of the range (authored casters only; boxes are the solver's box rule). Cached: the range scan costs.
        /// </summary>
        public bool[] UnionOfSteps()
        {
            if (m_Union != null) return m_Union;
            var steps = new List<bool[]>();
            if (IsContinuous)
                foreach (float yaw in m_Mirror.YawSamples()) steps.Add(SolidAtYaw(yaw));
            else
                for (int s = 0; s < m_Lights.Length; s++) steps.Add(Solid(s));
            return m_Union = ShadowBridgeMath.UnionCells(steps);
        }

        bool[] m_Union;

        public bool InArea(Vector3 world) => Grid.Contains(new Vector2(world.x, world.z));

        /// <summary>The cell under <paramref name="world"/> (x / z) is chasm (not a platform). False outside the area.</summary>
        public bool IsOverChasm(Vector3 world)
        {
            var p = new Vector2(world.x, world.z);
            if (!Grid.Contains(p)) return false;
            Vector2Int c = Grid.CellOf(p);
            return Grid.IsChasm[c.x + c.y * Grid.Nx];
        }

        /// <summary>Walkable at <paramref name="world"/> (x / z) with these solid cells: a platform, or a solid chasm cell.</summary>
        public bool IsSolidAt(bool[] solid, Vector3 world)
        {
            var p = new Vector2(world.x, world.z);
            if (!Grid.Contains(p)) return false;
            Vector2Int c = Grid.CellOf(p);
            int i = c.x + c.y * Grid.Nx;
            return !Grid.IsChasm[i] || (solid != null && solid[i]);
        }

        /// <summary>
        /// §3.1.4: feet at the surface height (from <see cref="OnBridgeBelow"/> under it to <see cref="OnBridgeAbove"/>
        /// above it, so a jump counts) over a chasm cell. Whether the cell is solid now does not matter: standing on the
        /// shadow at all refuses a turn.
        /// </summary>
        public bool IsOnBridge(Vector3 feet) =>
            feet.y >= Y - OnBridgeBelow && feet.y <= Y + OnBridgeAbove && IsOverChasm(feet);
    }
}
