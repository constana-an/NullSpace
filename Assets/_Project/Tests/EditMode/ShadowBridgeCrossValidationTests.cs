using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5 §6: the shadow-bridge grid algorithm in C# (<see cref="ShadowBridgeMath"/>, <see cref="ShadowGrid"/>,
    /// <see cref="ShadowMask"/>) against its Python port (Tools/LevelSolver/ch5_geometry.py) on shared cases:
    /// Tools/LevelSolver/tests/fixtures/shadow_bridge_cases.json, written by tests/gen_shadow_bridge_cases.py (the expected
    /// values are the Python results; tests/test_ch5_geometry.py checks the same file on the Python side).
    /// float32 / float64: cells with a corner within 1e-4 m of a shadow edge are listed as "uncertain" and skipped; the
    /// merged rectangles are compared only when no cell is uncertain, a reach result only when it is "robust".
    /// </summary>
    public class ShadowBridgeCrossValidationTests
    {
        [Serializable] public class Area { public float xMin, xMax, zMin, zMax; }
        [Serializable] public class Platform { public string id; public float x, z, width, depth; }
        [Serializable] public class Caster { public Vector3 center, size; }
        [Serializable] public class RectCells { public int x, y, w, h; }
        [Serializable] public class ReachCase { public Vector2 start; public string[] platforms; public bool robust; }

        [Serializable]
        public class Case
        {
            public string name;
            public Vector3 sun;
            public float tilt, yaw, surfaceY, radius;
            public bool lightIsSolid;
            public Area area, bounds;
            public Platform[] platforms;
            public Caster[] casters;
            public Vector3 expectedLight;
            public int nx, nz, solidCount;
            public RectCells[] rects;
            public int[] uncertain;
            public ReachCase[] reach;
        }

        [Serializable] public class CaseFile { public Case[] cases; }

        static string FixturePath =>
            Path.GetFullPath(Path.Combine(Application.dataPath, "../Tools/LevelSolver/tests/fixtures/shadow_bridge_cases.json"));

        static Case[] Cases()
        {
            Assert.IsTrue(File.Exists(FixturePath), $"missing {FixturePath}");
            CaseFile file = JsonUtility.FromJson<CaseFile>(File.ReadAllText(FixturePath));
            Assert.IsNotNull(file?.cases);
            Assert.Greater(file.cases.Length, 0);
            return file.cases;
        }

        static List<(string id, Rect rect)> Platforms(Case c) =>
            c.platforms.Select(p => (p.id, new Rect(p.x, p.z, p.width, p.depth))).ToList();

        static ShadowGrid AreaGrid(Case c) =>
            new ShadowGrid(c.area.xMin, c.area.zMin, c.area.xMax, c.area.zMax, ShadowBridgeMath.CellSize, Platforms(c));

        static List<Vector2[]> Shadows(Case c, Vector3 light) =>
            c.casters.Select(k => ShadowBridgeMath.ShadowPolygon(new Vector2(k.center.x, k.center.z),
                new Vector2(k.size.x, k.size.z) * 0.5f, k.center.y - k.size.y * 0.5f, k.center.y + k.size.y * 0.5f,
                light, c.surfaceY)).ToList();

        static bool[] Expected(Case c)
        {
            var cells = new bool[c.nx * c.nz];
            foreach (RectCells r in c.rects)
                for (int j = r.y; j < r.y + r.h; j++)
                for (int i = r.x; i < r.x + r.w; i++)
                    cells[i + j * c.nx] = true;
            return cells;
        }

        [Test]
        public void FixtureIsPresentAndCoversBothRules()
        {
            Case[] cases = Cases();
            Assert.IsTrue(cases.Any(c => c.lightIsSolid) && cases.Any(c => !c.lightIsSolid), "Shadow and Light rules");
            Assert.IsTrue(cases.Any(c => c.uncertain.Length == 0), "at least one case compares the merged rectangles");
        }

        [Test]
        public void StepLight_MatchesPython()
        {
            foreach (Case c in Cases())
            {
                Vector3 light = ShadowBridgeMath.StepLight(c.sun, c.tilt, c.yaw);
                Assert.AreEqual(c.expectedLight.x, light.x, 1e-4f, c.name);
                Assert.AreEqual(c.expectedLight.y, light.y, 1e-4f, c.name);
                Assert.AreEqual(c.expectedLight.z, light.z, 1e-4f, c.name);
            }
        }

        [Test]
        public void SolidCells_MatchPython_OnEveryCertainCell()
        {
            foreach (Case c in Cases())
            {
                ShadowGrid grid = AreaGrid(c);
                Assert.AreEqual(c.nx, grid.Nx, c.name);
                Assert.AreEqual(c.nz, grid.Nz, c.name);
                List<Vector2[]> shadows = Shadows(c, ShadowBridgeMath.StepLight(c.sun, c.tilt, c.yaw));
                bool[] solid = ShadowBridgeMath.SolidCells(grid, shadows, c.lightIsSolid);
                bool[] masked = ShadowMask.SolidCells(grid, shadows, c.lightIsSolid);
                CollectionAssert.AreEqual(solid, masked, $"{c.name}: ShadowMask agrees with ShadowBridgeMath");
                bool[] expected = Expected(c);
                var uncertain = new HashSet<int>(c.uncertain);
                int mismatches = 0, first = -1;
                for (int k = 0; k < solid.Length; k++)
                    if (!uncertain.Contains(k) && solid[k] != expected[k])
                    {
                        mismatches++;
                        if (first < 0) first = k;
                    }
                Assert.AreEqual(0, mismatches, $"{c.name}: {mismatches} cells differ from Python (first at i={first % Math.Max(1, c.nx)}, " +
                                               $"j={first / Math.Max(1, c.nx)})");
                Assert.LessOrEqual(Math.Abs(solid.Count(s => s) - c.solidCount), uncertain.Count, $"{c.name}: solid count");
            }
        }

        [Test]
        public void MergeRects_MatchPython_WhenNothingIsUncertain()
        {
            int compared = 0;
            foreach (Case c in Cases())
            {
                if (c.uncertain.Length > 0) continue;
                ShadowGrid grid = AreaGrid(c);
                bool[] solid = ShadowBridgeMath.SolidCells(grid, Shadows(c, ShadowBridgeMath.StepLight(c.sun, c.tilt, c.yaw)), c.lightIsSolid);
                List<RectInt> rects = ShadowBridgeMath.MergeRects(solid, grid.Nx, grid.Nz);
                Assert.AreEqual(c.rects.Length, rects.Count, $"{c.name}: rectangle count");
                for (int k = 0; k < rects.Count; k++)
                {
                    RectCells e = c.rects[k];
                    Assert.AreEqual(new RectInt(e.x, e.y, e.w, e.h), rects[k], $"{c.name}: rectangle {k}");
                }
                compared++;
            }
            Assert.Greater(compared, 0);
        }

        [Test]
        public void ReachablePlatforms_MatchPython_OnTheRoomFootprint()
        {
            int compared = 0;
            foreach (Case c in Cases())
            {
                ShadowGrid area = AreaGrid(c);
                bool[] solid = ShadowBridgeMath.SolidCells(area, Shadows(c, ShadowBridgeMath.StepLight(c.sun, c.tilt, c.yaw)), c.lightIsSolid);
                // The area's cells on a grid over the whole footprint (as ShadowBridgeRuntimeTests.Reach and the solver).
                var foot = new ShadowGrid(c.bounds.xMin, c.bounds.zMin, c.bounds.xMax, c.bounds.zMax, ShadowBridgeMath.CellSize, Platforms(c));
                var footSolid = new bool[foot.Nx * foot.Nz];
                for (int j = 0; j < foot.Nz; j++)
                for (int i = 0; i < foot.Nx; i++)
                {
                    Vector2 p = foot.CenterOf(i, j);
                    if (!area.Contains(p)) continue;
                    Vector2Int a = area.CellOf(p);
                    footSolid[i + j * foot.Nx] = solid[a.x + a.y * area.Nx];
                }
                foreach (ReachCase r in c.reach)
                {
                    if (!r.robust) continue;
                    HashSet<string> got = ShadowBridgeMath.ReachablePlatforms(foot, footSolid, r.start, c.radius);
                    CollectionAssert.AreEquivalent(r.platforms, got, $"{c.name}: reach from {r.start}");
                    compared++;
                }
            }
            Assert.Greater(compared, 0);
        }
    }
}
