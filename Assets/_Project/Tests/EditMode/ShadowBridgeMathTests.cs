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
            public static readonly float[] YawSteps = { -37.5f, -12.5f, 12.5f, 37.5f };
            public static readonly Vector2[] Pillars = { new Vector2(-3f, -8.5f), new Vector2(3.5f, 1f) };

            public static ShadowGrid Grid() => new ShadowGrid(-10f, -16f, 10f, 16f, ShadowBridgeMath.CellSize, new[]
            {
                ("Near", Rect.MinMaxRect(-10f, -16f, 10f, -6f)),
                ("Island", Rect.MinMaxRect(0.5f, -1f, 5.5f, 3f)),
                ("Far", Rect.MinMaxRect(-10f, 8f, -2f, 16f)),
            });

            public static Vector3 Light(int step) => ShadowBridgeMath.StepLight(Vector3.down, Tilt, YawSteps[step]);

            public static List<Vector2[]> Shadows(int step) => Pillars.Select(p =>
                ShadowBridgeMath.ShadowPolygon(p, new Vector2(Half, Half), Bottom, Top, Light(step), SurfaceY)).ToList();

            public static bool[] Solid(ShadowGrid grid, int step, bool light = false) =>
                ShadowBridgeMath.SolidCells(grid, Shadows(step), light);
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
            for (int step = 0; step < Hall.YawSteps.Length; step++)
            {
                List<Vector2[]> shadows = Hall.Shadows(step);
                bool[] solid = Hall.Solid(grid, step);
                for (int j = 0; j < grid.Nz; j++)
                for (int i = 0; i < grid.Nx; i++)
                    if (solid[i + j * grid.Nx])
                        Assert.IsTrue(shadows.Any(s => ShadowBridgeMath.Inside(s, grid.CenterOf(i, j))), $"step {step} cell {i},{j}");
            }
        }

        /// <summary>
        /// The sandbox's design survives the finer grid: from the near bank only mirror step 3 opens a bridge (to the
        /// island); from the island only step 0 opens the far bank; no step links the near and far banks directly.
        /// </summary>
        [Test]
        public void SandboxEachStepOpensExactlyTheIntendedCrossing()
        {
            ShadowGrid grid = Hall.Grid();
            for (int step = 0; step < 4; step++)
            {
                bool[] solid = Hall.Solid(grid, step);
                CollectionAssert.AreEquivalent(step == 3 ? new[] { "Near", "Island" } : new[] { "Near" }, Reach(grid, solid, Near),
                    $"from Near, step {step}");
                string[] fromIsland = step == 3 ? new[] { "Near", "Island" } : step == 0 ? new[] { "Island", "Far" } : new[] { "Island" };
                CollectionAssert.AreEquivalent(fromIsland, Reach(grid, solid, Island), $"from Island, step {step}");
            }
        }

        [Test]
        public void UnionOfAllSteps_IsTheStuckUpperEstimate()
        {
            // No single step joins Near and Far, but the union of the steps' solid areas does (Near→Island in step 3,
            // Island→Far in step 0): the stuck check must not call the far bank unreachable.
            ShadowGrid grid = Hall.Grid();
            var steps = Enumerable.Range(0, 4).Select(s => Hall.Solid(grid, s)).ToList();
            bool[] union = ShadowBridgeMath.UnionCells(steps);
            CollectionAssert.AreEquivalent(new[] { "Near", "Island", "Far" }, Reach(grid, union, Near));
            for (int k = 0; k < union.Length; k++)
                Assert.AreEqual(steps.Any(s => s[k]), union[k]);
            Assert.Throws<ArgumentException>(() => ShadowBridgeMath.UnionCells(new List<bool[]>()));
            Assert.Throws<ArgumentException>(() => ShadowBridgeMath.UnionCells(new List<bool[]> { new bool[3], new bool[4] }));
        }

        [Test]
        public void LightRuleMakesTheSameHallTrivial()
        {
            // Documented finding: with pillars as the only occluders, "light is floor" floods the chasm.
            ShadowGrid grid = Hall.Grid();
            for (int step = 0; step < 4; step++)
            {
                CollectionAssert.AreEquivalent(new[] { "Near", "Island", "Far" }, Reach(grid, Hall.Solid(grid, step, light: true), Near));
                Assert.IsTrue(ShadowBridgeMath.AnyLitCell(grid, Hall.Shadows(step)));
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
            for (int step = 0; step < mirror.yawSteps.Count; step++)
            {
                Assert.That(Vector3.Distance(level.LightOf(mirror, step), Hall.Light(step)), Is.LessThan(1e-5f));
                CollectionAssert.AreEqual(ShadowBridgeMath.SolidCells(reference, Hall.Shadows(step), false),
                    ShadowBridgeMath.SolidCells(chasm, level.CasterShadows(surface, step), false), $"step {step}");
            }
        }
    }
}
