using System.IO;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5_Night_Amendment P2 pure bits: the runtime surface model at a time (<see cref="ShadowSurfaceModel.SolidNow"/>),
    /// the static level-time API the art line reads, and the c5NightEnding save flag.
    /// </summary>
    public class Ch5NightRuntimeTests
    {
        static ShadowSurfaceModel Model(LevelLayout level, string id) =>
            new ShadowSurfaceModel(level, level.shadowSurfaces.Find(s => s.id == id));

        static int Count(bool[] cells)
        {
            int n = 0;
            foreach (bool c in cells) if (c) n++;
            return n;
        }

        [Test]
        public void SolidNow_ByDay_IsSolidAtYaw_BitForBit()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            ShadowSurfaceModel day = Model(level, "SS_1");
            Assert.AreEqual(TimeOfDay.Day, day.CurrentTime, "Day unless the director sets it");
            foreach (float yaw in level.mirrors[0].YawSamples())
                CollectionAssert.AreEqual(day.SolidAtYaw(yaw), day.SolidNow(yaw), $"yaw {yaw}");
            Assert.IsTrue(day.HasLightAtYaw(level.mirrors[0].StartYaw), "by day the mirror always has light");
        }

        [Test]
        public void SolidNow_AbsentSurface_HasNoCell()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            ShadowSurfaceModel dayOnly = Model(level, "SS_1"), nightOnly = Model(level, "SS_N");
            Assert.IsFalse(nightOnly.PresentNow, "a night surface is absent by day");
            dayOnly.CurrentTime = TimeOfDay.Night;
            Assert.IsFalse(dayOnly.PresentNow, "a day surface is absent at night");
            foreach (float yaw in level.mirrors[0].YawSamples())
            {
                Assert.AreEqual(0, Count(nightOnly.SolidNow(yaw)), $"night surface by day, yaw {yaw}");
                Assert.AreEqual(0, Count(dayOnly.SolidNow(yaw)), $"day surface at night, yaw {yaw}");
            }
        }

        [Test]
        public void SolidNow_AtNight_NoLightIsAllFog_LightUsesTheMoon()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            MirrorLayout mirror = level.mirrors[0];
            ShadowSurfaceModel night = Model(level, "SS_N");
            night.CurrentTime = TimeOfDay.Night;
            int lit = 0, dark = 0;
            for (float yaw = -180f; yaw < 180f; yaw += 5f)
            {
                bool has = level.TryLightAt(mirror, yaw, TimeOfDay.Night, out Vector3 moonLight);
                Assert.AreEqual(has, night.HasLightAtYaw(yaw), $"yaw {yaw}");
                bool[] cells = night.SolidNow(yaw);
                if (!has)
                {
                    dark++;
                    Assert.AreEqual(0, Count(cells), $"§2.3: no light at {yaw} = all fog");
                    continue;
                }
                lit++;
                // With light the cells are those of the moon's reflection (the light rule with the authored casters).
                var expected = Spatial.ShadowMask.SolidCells(night.Grid, ShadowsUnder(night, moonLight), night.LightIsSolid);
                CollectionAssert.AreEqual(expected, cells, $"yaw {yaw}");
            }
            Assert.Greater(lit, 0, "some yaw catches the moon");
            Assert.Greater(dark, 0, "and some does not");
            Assert.AreEqual(TimeOfDay.Day, Model(level, "SS_N").CurrentTime);
        }

        static System.Collections.Generic.List<Vector2[]> ShadowsUnder(ShadowSurfaceModel model, Vector3 light)
        {
            var shadows = new System.Collections.Generic.List<Vector2[]>();
            foreach (ShadowSurfaceModel.Caster c in model.Casters)
                shadows.Add(Spatial.ShadowBridgeMath.ShadowPolygon(new Vector2(c.Center.x, c.Center.z), new Vector2(c.Size.x, c.Size.z) * 0.5f,
                    c.Center.y - c.Size.y * 0.5f, c.Center.y + c.Size.y * 0.5f, light, model.Y));
            return shadows;
        }

        [Test]
        public void UnionOfSteps_IgnoresTheRuntimeTime()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            bool[] before = Model(level, "SS_1").UnionOfSteps();
            ShadowSurfaceModel atNight = Model(level, "SS_1");
            atNight.CurrentTime = TimeOfDay.Night;
            CollectionAssert.AreEqual(before, atNight.UnionOfSteps(), "the stuck map's union stays the day union");
        }

        [Test]
        public void LevelTimeApi_InstallRaisesLevelChanged_UninstallFallsBackToDay()
        {
            var clock = new LevelTime();
            TimeOfDay? heard = null;
            void Hear(TimeOfDay t) => heard = t;
            LevelTime.LevelChanged += Hear;
            try
            {
                LevelTime.Install(clock);
                Assert.AreSame(clock, LevelTime.Level);
                Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent);
                clock.Set(TimeOfDay.Night);
                Assert.AreEqual(TimeOfDay.Night, heard);
                Assert.AreEqual(TimeOfDay.Night, LevelTime.LevelCurrent);
                heard = null;
                clock.Set(TimeOfDay.Night);
                Assert.IsNull(heard, "no event without a change");
                LevelTime.Uninstall(new LevelTime());
                Assert.AreSame(clock, LevelTime.Level, "only the installed clock uninstalls");
                LevelTime.Uninstall(clock);
                Assert.IsNull(LevelTime.Level);
                Assert.AreEqual(TimeOfDay.Day, LevelTime.LevelCurrent, "no level time = Day");
                clock.Set(TimeOfDay.Day);
                Assert.IsNull(heard, "an uninstalled clock is not heard");
            }
            finally
            {
                LevelTime.LevelChanged -= Hear;
                LevelTime.Uninstall(clock);
            }
        }

        [Test]
        public void C5NightEnding_SavedAndReloaded_AbsentInOldSaves()
        {
            string path = Path.Combine(Path.GetTempPath(), $"nullspace-night-{System.Guid.NewGuid():N}.json");
            string previous = GameProgress.FilePathOverride;
            try
            {
                GameProgress.FilePathOverride = path;
                File.WriteAllText(path, "{\"version\":1,\"currentLevel\":\"\",\"levels\":[]}");
                GameProgress.Reload();
                Assert.IsFalse(GameProgress.Current.C5NightEnding, "older saves: no night ending");
                GameProgress.Current.MarkC5NightEnding();
                GameProgress.Reload();
                Assert.IsTrue(GameProgress.Current.C5NightEnding, "saved at once");
            }
            finally
            {
                GameProgress.FilePathOverride = previous;
                GameProgress.Reload();
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void Chapter5Accent_IsDistinctMonumentBronze()
        {
            Color c5 = NullSpace.UI.ChapterView.Accent(5);
            Assert.AreNotEqual(NullSpace.UI.ChapterView.Accent(1), c5, "Chapter 5 should not fall back to default Peach");
            Assert.Greater(c5.r, c5.b, "Monument accent is warm gilt-bronze");
        }

        [Test]
        public void ShadowSurface_ShowYawWithIdenticalCells_SkipsRedundantMaskUpload()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            var go = new GameObject("TestShadowSurface");
            try
            {
                var surface = go.AddComponent<ShadowSurface>();
                surface.Configure("SS_1", null, null, null);
                surface.Bind(level, null);
                surface.SetYaw(-37.5f);
                Assert.AreEqual(1, surface.MaskUploadCount, "initial SetYaw uploads mask once");

                surface.ShowYaw(-37.5f, force: true);
                Assert.AreEqual(1, surface.MaskRedrawCount);
                Assert.AreEqual(1, surface.MaskUploadCount, "forced ShowYaw with unchanged cells skips redundant GPU mask upload");

                surface.ShowYaw(0f);
                Assert.AreEqual(2, surface.MaskRedrawCount);
                Assert.AreEqual(2, surface.MaskUploadCount, "turning far enough to change cells triggers GPU upload");
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }
    }
}
