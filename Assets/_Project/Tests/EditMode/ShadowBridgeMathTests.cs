using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5 §3.3 shadow bridge: exact shadow footprints, the 0.0625 m cell grid, collider merge, the union estimate and
    /// the prototype sandbox hall (its data is inlined here: the sandbox itself is P2a).
    /// </summary>
    public class ShadowBridgeMathTests
    {
        /// <summary>The prototype's Sandbox_ShadowBridge_01 hall (room-local = world, room at the origin).</summary>
        static class Hall
        {
            public const float SurfaceY = 4f, Tilt = 25.67f, Half = 0.8f, Bottom = 4f, Top = 13f;
            public static readonly float[] SampleYaws = { -37.5f, -12.5f, 12.5f, 37.5f };
            public static readonly Vector2[] Pillars = { new Vector2(-3f, -8.5f), new Vector2(3.5f, 1f) };

            public static ShadowGrid Grid() => new ShadowGrid(-10f, -16f, 10f, 16f, ShadowBridgeMath.CellSize, new[]
            {
                ("Near", Rect.MinMaxRect(-10f, -16f, 10f, -6f)),
                ("Island", Rect.MinMaxRect(0.5f, -1f, 5.5f, 3f)),
                ("Far", Rect.MinMaxRect(-10f, 8f, -2f, 16f)),
            });

            public static Vector3 Light(float yaw) => ShadowBridgeMath.StepLight(Vector3.down, Tilt, yaw);

            public static List<Vector2[]> Shadows(float yaw) => Pillars.Select(p =>
                ShadowBridgeMath.ShadowPolygon(p, new Vector2(Half, Half), Bottom, Top, Light(yaw), SurfaceY)).ToList();

            public static bool[] Solid(ShadowGrid grid, float yaw, bool light = false) =>
                ShadowBridgeMath.SolidCells(grid, Shadows(yaw), light);
        }

        static HashSet<string> Reach(ShadowGrid grid, bool[] solid, Vector2 from) =>
            ShadowBridgeMath.ReachablePlatforms(grid, solid, from, 0.35f);

        static readonly Vector2 Near = new Vector2(0, -12), Island = new Vector2(1.5f, 1.5f);

        [Test]
        public void VerticalLightShadowIsTheFootprint()
        {
            Vector2[] poly = ShadowBridgeMath.ShadowPolygon(new Vector2(1, 2), new Vector2(0.5f, 0.5f), 0f, 5f, Vector3.down, 4f);
            Assert.AreEqual(4, poly.Length);
            Assert.IsTrue(ShadowBridgeMath.Inside(poly, new Vector2(1.4f, 2.4f)));
            Assert.IsFalse(ShadowBridgeMath.Inside(poly, new Vector2(1.6f, 2f)));
        }

        [Test]
        public void SlantedLightStretchesTheShadowByHeightOverTangent()
        {
            // 45° down toward +Z: a pillar 3 m above the plane throws a 3 m shadow beyond its footprint.
            Vector3 light = new Vector3(0, -1, 1).normalized;
            Vector2[] poly = ShadowBridgeMath.ShadowPolygon(Vector2.zero, new Vector2(0.5f, 0.5f), 0f, 7f, light, 4f);
            Assert.AreEqual(3.5f, poly.Max(p => p.y), 1e-4f);
            Assert.AreEqual(-0.5f, poly.Min(p => p.y), 1e-4f);
            Assert.IsTrue(ShadowBridgeMath.Inside(poly, new Vector2(0f, 3.4f)));
            Assert.IsFalse(ShadowBridgeMath.Inside(poly, new Vector2(0f, 3.6f)));
        }

        [Test]
        public void BoxBelowThePlaneCastsNothing()
        {
            Assert.AreEqual(0, ShadowBridgeMath.ShadowPolygon(Vector2.zero, Vector2.one, 0f, 3f, Vector3.down, 4f).Length);
            Assert.Throws<ArgumentException>(() => ShadowBridgeMath.ShadowPolygon(Vector2.zero, Vector2.one, 0f, 9f, Vector3.forward, 4f));
        }

        [Test]
        public void MirrorReflectsVerticalSunIntoItsYaw()
        {
            Vector3 n = ShadowBridgeMath.MirrorNormal(25f, 30f);
            Vector3 r = ShadowBridgeMath.Reflect(Vector3.down, n);
            float azimuth = Mathf.Atan2(r.x, r.z) * Mathf.Rad2Deg;
            Assert.AreEqual(30f, azimuth, 1e-3f);
            Assert.AreEqual(-Mathf.Cos(50f * Mathf.Deg2Rad), r.y, 1e-4f); // elevation 90° − 2·tilt
            Assert.That(Vector3.Distance(ShadowBridgeMath.StepLight(Vector3.down, 25f, 30f), r), Is.LessThan(1e-5f));
        }

        [Test]
        public void MergedRectsCoverEachSolidCellExactlyOnce()
        {
            var rng = new System.Random(7);
            const int nx = 23, nz = 17;
            var cells = Enumerable.Range(0, nx * nz).Select(_ => rng.NextDouble() < 0.6).ToArray();
            var count = new int[cells.Length];
            foreach (RectInt r in ShadowBridgeMath.MergeRects(cells, nx, nz))
                for (int j = r.y; j < r.yMax; j++)
                for (int i = r.x; i < r.xMax; i++) count[i + j * nx]++;
            for (int k = 0; k < cells.Length; k++) Assert.AreEqual(cells[k] ? 1 : 0, count[k], $"cell {k}");
        }

        [Test]
        public void GridUsesTheContractCellSize()
        {
            Assert.AreEqual(0.0625f, ShadowBridgeMath.CellSize);
            ShadowGrid grid = Hall.Grid();
            Assert.AreEqual(320, grid.Nx);
            Assert.AreEqual(512, grid.Nz);
            Assert.AreEqual(new Vector2(-10f + 0.03125f, -16f + 0.03125f), grid.CenterOf(0, 0));
        }

        [Test]
        public void ShadowRuleNeverPutsColliderIntoLight()
        {
            ShadowGrid grid = Hall.Grid();
            foreach (float yaw in Hall.SampleYaws)
            {
                List<Vector2[]> shadows = Hall.Shadows(yaw);
                bool[] solid = Hall.Solid(grid, yaw);
                for (int j = 0; j < grid.Nz; j++)
                for (int i = 0; i < grid.Nx; i++)
                    if (solid[i + j * grid.Nx])
                        Assert.IsTrue(shadows.Any(s => ShadowBridgeMath.Inside(s, grid.CenterOf(i, j))), $"yaw {yaw} cell {i},{j}");
            }
        }

        /// <summary>
        /// The sandbox's design survives the finer grid: from the near bank yaw 37.5 opens a bridge (to the
        /// island); from the island yaw -37.5 opens the far bank; no sample yaw links the near and far banks directly.
        /// </summary>
        [Test]
        public void SandboxEachSampleYawOpensExactlyTheIntendedCrossing()
        {
            ShadowGrid grid = Hall.Grid();
            for (int k = 0; k < Hall.SampleYaws.Length; k++)
            {
                float yaw = Hall.SampleYaws[k];
                bool[] solid = Hall.Solid(grid, yaw);
                CollectionAssert.AreEquivalent(k == 3 ? new[] { "Near", "Island" } : new[] { "Near" }, Reach(grid, solid, Near),
                    $"from Near, yaw {yaw}");
                string[] fromIsland = k == 3 ? new[] { "Near", "Island" } : k == 0 ? new[] { "Island", "Far" } : new[] { "Island" };
                CollectionAssert.AreEquivalent(fromIsland, Reach(grid, solid, Island), $"from Island, yaw {yaw}");
            }
        }

        [Test]
        public void UnionOfSampleYaws_IsTheStuckUpperEstimate()
        {
            // No single yaw joins Near and Far, but the union of the range's solid areas does (Near→Island at 37.5,
            // Island→Far at -37.5): the stuck check must not call the far bank unreachable.
            ShadowGrid grid = Hall.Grid();
            var samples = Hall.SampleYaws.Select(y => Hall.Solid(grid, y)).ToList();
            bool[] union = ShadowBridgeMath.UnionCells(samples);
            CollectionAssert.AreEquivalent(new[] { "Near", "Island", "Far" }, Reach(grid, union, Near));
            for (int k = 0; k < union.Length; k++)
                Assert.AreEqual(samples.Any(s => s[k]), union[k]);
            Assert.Throws<ArgumentException>(() => ShadowBridgeMath.UnionCells(new List<bool[]>()));
            Assert.Throws<ArgumentException>(() => ShadowBridgeMath.UnionCells(new List<bool[]> { new bool[3], new bool[4] }));
        }

        [Test]
        public void LightRuleMakesTheSameHallTrivial()
        {
            // Documented finding: with pillars as the only occluders, "light is floor" floods the chasm.
            ShadowGrid grid = Hall.Grid();
            foreach (float yaw in Hall.SampleYaws)
            {
                CollectionAssert.AreEquivalent(new[] { "Near", "Island", "Far" }, Reach(grid, Hall.Solid(grid, yaw, light: true), Near));
                Assert.IsTrue(ShadowBridgeMath.AnyLitCell(grid, Hall.Shadows(yaw)));
            }
        }

        /// <summary>The level data path (mirror → light, casters → shadows, area → grid) gives the same cells as the maths.</summary>
        [Test]
        public void LevelLayoutHelpers_MatchTheMaths()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5TestLevels.ShadowHall);
            ShadowSurfaceLayout surface = level.shadowSurfaces[0];
            MirrorLayout mirror = level.MirrorOf(surface);
            Assert.AreEqual("M_1", mirror.id);
            ShadowGrid chasm = LevelLayout.GridOf(surface);
            var reference = new ShadowGrid(-10f, -16f, 10f, 16f);
            foreach (float yaw in Hall.SampleYaws)
            {
                Assert.That(Vector3.Distance(level.LightAt(mirror, yaw), Hall.Light(yaw)), Is.LessThan(1e-5f));
                CollectionAssert.AreEqual(ShadowBridgeMath.SolidCells(reference, Hall.Shadows(yaw), false),
                    ShadowBridgeMath.SolidCells(chasm, level.CasterShadowsAt(surface, yaw), false), $"yaw {yaw}");
            }
        }
    }
}
