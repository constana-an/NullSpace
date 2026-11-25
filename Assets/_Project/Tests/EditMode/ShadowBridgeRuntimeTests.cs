using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5 P2a pure pieces: mask cells, the surface model, turn rules, the stuck map, mirror steps in snapshots.</summary>
    public class ShadowBridgeRuntimeTests
    {
        const float PlayerRadius = 0.35f;

        static LevelLayout Sandbox() => LevelLayout.FromJson(
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Data/Levels/Sandbox_Shadow_01.json")));

        static ShadowSurfaceModel SandboxSurface(LevelLayout level = null)
        {
            level ??= Sandbox();
            return new ShadowSurfaceModel(level, level.shadowSurfaces[0]);
        }

        /// <summary>Reachability over the whole hall floor plane: platforms + the step's solid cells.</summary>
        static HashSet<string> Reach(ShadowSurfaceModel model, bool[] areaSolid, Vector2 from)
        {
            // A grid over the room's footprint (the near bank lies outside the surface area).
            var grid = new ShadowGrid(-10f, -16f, 10f, 16f, ShadowBridgeMath.CellSize, model.Platforms);
            var solid = new bool[grid.Nx * grid.Nz];
            for (int j = 0; j < grid.Nz; j++)
            for (int i = 0; i < grid.Nx; i++)
            {
                Vector2 c = grid.CenterOf(i, j);
                if (!model.Grid.Contains(c)) continue;
                Vector2Int k = model.Grid.CellOf(c);
                solid[i + j * grid.Nx] = areaSolid[k.x + k.y * model.Grid.Nx];
            }
            return ShadowBridgeMath.ReachablePlatforms(grid, solid, from, PlayerRadius);
        }

        static readonly Vector2 Near = new Vector2(0f, -12f), Island = new Vector2(3f, 1f);

        // ------------------------------------------------------------------ mask

        [Test]
        public void FastSolidCells_MatchTheReferenceImplementation_BothRules()
        {
            var rng = new System.Random(7);
            var grid = new ShadowGrid(-4f, -3f, 4f, 5f, ShadowBridgeMath.CellSize,
                new[] { ("P", new Rect(-1f, -1f, 1.5f, 2f)) });
            for (int trial = 0; trial < 20; trial++)
            {
                var shadows = new List<Vector2[]>();
                int count = rng.Next(0, 4);
                for (int p = 0; p < count; p++)
                {
                    var pts = new List<Vector2>();
                    for (int k = 0; k < 6; k++) pts.Add(new Vector2((float)rng.NextDouble() * 10f - 5f, (float)rng.NextDouble() * 10f - 4f));
                    shadows.Add(ShadowBridgeMath.ConvexHull(pts));
                }
                foreach (bool light in new[] { false, true })
                    CollectionAssert.AreEqual(ShadowBridgeMath.SolidCells(grid, shadows, light), ShadowMask.SolidCells(grid, shadows, light),
                        $"trial {trial} light={light}");
            }
        }

        [Test]
        public void Pack_PutsSolidPreviewAndChasmInRgb()
        {
            var grid = new ShadowGrid(0f, 0f, 0.25f, 0.0625f, ShadowBridgeMath.CellSize, new[] { ("P", new Rect(0.125f, 0f, 0.0625f, 0.0625f)) });
            Assert.AreEqual(4, grid.Nx);
            var current = new[] { true, false, false, false };
            var preview = new[] { false, true, false, false };
            Color32[] texels = ShadowMask.Pack(grid, current, preview);
            Assert.AreEqual(new Color32(255, 0, 255, 255), texels[0]);
            Assert.AreEqual(new Color32(0, 255, 255, 255), texels[1]);
            Assert.AreEqual(new Color32(0, 0, 0, 255), texels[2], "platform cell: not chasm, never drawn");
            Assert.AreEqual(new Color32(0, 0, 255, 255), ShadowMask.Pack(grid, current, null)[3]);
        }

        // ------------------------------------------------------------------ sandbox model

        [Test]
        public void Sandbox_PlatformsAreTheBlocksAtSurfaceHeight()
        {
            LevelLayout level = Sandbox();
            ShadowSurfaceModel model = SandboxSurface(level);
            CollectionAssert.AreEquivalent(new[] { "Bank_Near", "Island", "Bank_Far" }, model.Platforms.Select(p => p.id));
            Assert.AreEqual("M_1", model.MirrorId);
            Assert.AreEqual("Pit_H", model.PitId);
            Assert.AreEqual((-37.5f, 37.5f, -37.5f), (level.mirrors[0].YawMin, level.mirrors[0].YawMax, level.mirrors[0].StartYaw));
            Assert.IsFalse(model.Grid.IsChasm[model.Grid.CellOf(Island).x + model.Grid.CellOf(Island).y * model.Grid.Nx], "island is not chasm");
        }

        [Test]
        public void Sandbox_OnlyTheIntendedRouteCrossesTheChasm()
        {
            ShadowSurfaceModel model = SandboxSurface();
            float[] yaws = { -37.5f, -12.5f, 12.5f, 37.5f };
            var solids = yaws.Select(y => model.SolidAtYaw(y)).ToArray();
            for (int s = 0; s < solids.Length; s++)
            {
                HashSet<string> fromNear = Reach(model, solids[s], Near), fromIsland = Reach(model, solids[s], Island);
                Assert.IsFalse(fromNear.Contains("Bank_Far"), $"yaw {yaws[s]}: no direct way from the near bank to the far bank");
                Assert.AreEqual(s == 3, fromNear.Contains("Island"), $"yaw {yaws[s]}: near bank ↔ island only at 37.5");
                Assert.AreEqual(s == 0, fromIsland.Contains("Bank_Far"), $"yaw {yaws[s]}: island ↔ far bank only at -37.5");
            }
            // Middle yaws (-12.5 and 12.5) are dead ends: some shadow reaches into the chasm but connects nothing.
            Assert.Greater(solids[1].Count(c => c) + solids[2].Count(c => c), 0);
        }

        [Test]
        public void Sandbox_OnBridgeMeansFeetOverChasmAtSurfaceHeight()
        {
            ShadowSurfaceModel model = SandboxSurface();
            Assert.IsTrue(model.IsOnBridge(new Vector3(0.8f, 12f, -3.5f)));
            Assert.IsTrue(model.IsOnBridge(new Vector3(0.8f, 13f, -3.5f)), "a jump over the bridge still counts");
            Assert.IsFalse(model.IsOnBridge(new Vector3(0f, 12f, -12f)), "near bank");
            Assert.IsFalse(model.IsOnBridge(new Vector3(3f, 12f, 1f)), "island");
            Assert.IsFalse(model.IsOnBridge(new Vector3(0.8f, 5f, -3.5f)), "down in the pit");
        }

        [Test]
        public void Box_IsACaster()
        {
            ShadowSurfaceModel model = SandboxSurface();
            float[] yaws = { -37.5f, -12.5f, 12.5f, 37.5f };
            int without = model.SolidAtYaw(-37.5f).Count(c => c);
            // A box on the near bank right at the edge throws some shadow over the chasm.
            int best = 0;
            foreach (float y in yaws)
                best = Mathf.Max(best, model.SolidAtYaw(y, new[] { (new Vector3(0f, 13.5f, -6.6f), new Vector3(1f, 3f, 1f)) }).Count(c => c)
                                       - model.SolidAtYaw(y).Count(c => c));
            Assert.Greater(best, 0, "a box adds solid cells at some yaw");
            Assert.AreEqual(without, model.SolidAtYaw(-37.5f, new (Vector3, Vector3)[0]).Count(c => c));
        }

        [Test]
        public void LightRule_IsTheExactInverseWithinTheChasm()
        {
            LevelLayout level = Sandbox();
            level.shadowSurfaces[0].rule = ShadowSurfaceLayout.LightRule;
            var light = new ShadowSurfaceModel(level, level.shadowSurfaces[0]);
            ShadowSurfaceModel shadow = SandboxSurface();
            Assert.IsTrue(light.LightIsSolid);
            bool[] a = shadow.SolidAtYaw(37.5f), b = light.SolidAtYaw(37.5f);
            int both = 0, neither = 0;
            for (int k = 0; k < a.Length; k++)
            {
                if (!shadow.Grid.IsChasm[k]) { Assert.IsFalse(a[k] || b[k]); continue; }
                if (a[k] && b[k]) both++;
                if (!a[k] && !b[k]) neither++;
            }
            Assert.AreEqual(0, both, "never solid under both rules");
            Assert.Less(neither, a.Count(c => c) / 4 + 200, "only the one-cell seam along shadow edges is neither");
            // Mid-bridge at yaw 37.5: shadow → floor, light rule → hole; a lit spot → the other way round.
            var mid = new Vector3(0.83f, 12f, -3.5f);
            Assert.IsTrue(shadow.IsSolidAt(a, mid));
            Assert.IsFalse(light.IsSolidAt(b, mid));
            var lit = new Vector3(8f, 12f, 12f);
            Assert.IsFalse(shadow.IsSolidAt(a, lit));
            Assert.IsTrue(light.IsSolidAt(b, lit));
        }

        // ------------------------------------------------------------------ stuck map

        static Rect Hall => new Rect(-10f, -16f, 20f, 32f);
        static readonly Vector3 FarDoor = new Vector3(-6f, 12f, 15.4f);

        [Test]
        public void StuckMap_UnionOfStepsLinksAllThreePlatforms()
        {
            var map = new ShadowStuckMap(Hall, new[] { SandboxSurface() });
            Assert.AreEqual(true, map.Departable(FarDoor, new Vector3(0f, 12f, -12f), new Vector3[0]), "near bank reaches the far door");
            Assert.AreEqual(true, map.Departable(FarDoor, new Vector3(3f, 12f, 1f), new Vector3[0]), "so does the island");
            Assert.IsNull(map.Departable(new Vector3(-6f, 0f, 15.4f), new Vector3(0f, 12f, -12f), new Vector3[0]), "a door down in the pit is not on the plane");
        }

        [Test]
        public void StuckMap_WithoutTheIslandPillar_TheFarDoorIsOutOfReach()
        {
            LevelLayout level = Sandbox();
            level.casters.RemoveAll(c => c.id == "P2");
            var map = new ShadowStuckMap(Hall, new[] { new ShadowSurfaceModel(level, level.shadowSurfaces[0]) });
            Assert.AreEqual(false, map.Departable(FarDoor, new Vector3(0f, 12f, -12f), new Vector3[0]), "stranded on the near bank side");
            Assert.AreEqual(true, map.Departable(FarDoor, new Vector3(0f, 12f, -12f), new[] { new Vector3(-8f, 12f, 15.4f) }),
                "another door on the far bank: enter there, leave here");
            Assert.AreEqual(true, map.Departable(FarDoor, null, new Vector3[0]), "player elsewhere: the room graph decides");
            Assert.AreEqual(true, map.Departable(FarDoor, new Vector3(0f, 30f, 0f), new Vector3[0]), "player position unknown: over-approximate");
        }

        // ------------------------------------------------------------------ snapshots

        [Test]
        public void MirrorYaws_RoundTripThroughACheckpointFile_AndKeepTheOtherLists()
        {
            LevelLayout level = Sandbox();
            float last = level.mirrors[0].YawMax;
            var snapshot = new WorldSnapshot { levelId = level.levelId };
            snapshot.RecordMechanics(null, null, new[] { "F_x" });
            snapshot.RecordMirrorYaws(new Dictionary<string, float> { ["M_1"] = last });
            CollectionAssert.AreEqual(new[] { "F_x" }, snapshot.figures, "figures untouched");
            WorldSnapshot loaded = WorldSnapshot.FromJson(snapshot.ToJson());
            Assert.AreEqual(last, loaded.MirrorYaws(level)["M_1"]);
            loaded.figures.Clear();
            Assert.DoesNotThrow(() => loaded.ValidateMechanics(level));
            loaded.mirrors[0].yaw = last + 1f;
            Assert.Throws<System.FormatException>(() => loaded.ValidateMechanics(level), "outside yawRange");
            Assert.AreEqual(0, new WorldSnapshot().MirrorYaws(level).Count, "none listed = every mirror at its initial yaw");
        }

        [Test]
        public void Sandbox_MirrorHintParses()
        {
            LevelLayout level = Sandbox();
            Assert.IsTrue(level.hints.Any(h => h.on == "MirrorSpotted" && h.show == "Mirror"));
            var hint = new LevelHint { on = "MirrorSpotted", show = "Mirror" };
            Assert.AreEqual(HintTrigger.MirrorSpotted, hint.Trigger);
            Assert.AreEqual(HintVerb.Mirror, hint.Verb);
        }
    }
}
