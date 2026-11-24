using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch5_Mirror_Continuous_Amendment §2 / §4: <c>yawRange</c> + <c>initialYaw</c> parse and validate with the same
    /// rules and messages as check_ch5.py (tests/test_ch5_check.py test_continuous_mirrors); the model answers by yaw and
    /// agrees with the step path at a step's yaw; the stuck union covers the whole range.
    /// </summary>
    public class ContinuousMirrorTests
    {
        static string Continuous(float lo = -40f, float hi = 40f, float? initialYaw = -40f, string extra = "") =>
            Ch5TestLevels.Base.Replace(@"""yawSteps"": [-37.5, -12.5, 12.5, 37.5], ""initial"": 0,",
                FormattableString.Invariant($@"""yawRange"": [{lo}, {hi}], ") +
                (initialYaw.HasValue ? FormattableString.Invariant($@"""initialYaw"": {initialYaw.Value}, ") : "") + extra);

        static FormatException Invalid(string json) => Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));

        [Test]
        public void YawRange_ParsesAndValidates()
        {
            LevelLayout level = LevelLayout.FromJson(Continuous());
            MirrorLayout m = level.mirrors[0];
            Assert.IsTrue(m.IsContinuous);
            Assert.AreEqual((-40f, 40f, -40f), (m.YawMin, m.YawMax, m.StartYaw));
            Assert.IsFalse(LevelLayout.FromJson(Ch5TestLevels.Base).mirrors[0].IsContinuous, "yawSteps = the stepped mirror");

            Assert.AreEqual(0f, LevelLayout.FromJson(Continuous(initialYaw: null)).mirrors[0].StartYaw, "missing initialYaw = 0");
            StringAssert.Contains("initialYaw 0 is outside yawRange [10, 40]", Invalid(Continuous(10f, 40f, null)).Message);
            StringAssert.Contains("both yawRange and yawSteps", Invalid(Continuous(extra: @"""yawSteps"": [0, 10], ")).Message);
            StringAssert.Contains("needs min < max", Invalid(Continuous(10f, 10f, 10f)).Message);
            StringAssert.Contains("more than 180 degrees (set wideRange for up to 360).", Invalid(Continuous(-100f, 90f, 0f)).Message);
            // User 2026-11-24 (zone H): wideRange allows up to 360 degrees, still with stops at both ends.
            MirrorLayout wide = LevelLayout.FromJson(Continuous(-180f, 90f, -180f, @"""wideRange"": true, ")).mirrors[0];
            Assert.IsTrue(wide.wideRange);
            Assert.AreEqual((-180f, 90f), (wide.YawMin, wide.YawMax));
            Assert.AreEqual(-180f, wide.ClampYaw(-200f));
            StringAssert.Contains("more than 360 degrees.", Invalid(Continuous(-200f, 200f, 0f, @"""wideRange"": true, ")).Message);
            StringAssert.Contains("wideRange needs yawRange",
                Invalid(Ch5TestLevels.Base.Replace(@"""initial"": 0,", @"""initial"": 0, ""wideRange"": true,")).Message);
            StringAssert.Contains("initialYaw 41 is outside yawRange [-40, 40]", Invalid(Continuous(-40f, 40f, 41f)).Message);
            StringAssert.Contains("initialYaw needs yawRange",
                Invalid(Ch5TestLevels.Base.Replace(@"""initial"": 0,", @"""initial"": 0, ""initialYaw"": 5,")).Message);
            StringAssert.Contains("yawRange must be [min, max]",
                Invalid(Ch5TestLevels.Base.Replace(@"""yawSteps"": [-37.5, -12.5, 12.5, 37.5], ""initial"": 0,", @"""yawRange"": [10],")).Message);
            string lowSun = Continuous(-40f, 40f, 0f).Replace(@"""connections""", @"""sun"": { ""direction"": { ""x"": 1, ""y"": -0.3, ""z"": 0 } }, ""connections""");
            StringAssert.Contains("mirror 'M_1' yaw -40 sends the sun", Invalid(lowSun).Message);
        }

        [Test]
        public void YawSamples_CoverTheRangeEveryQuarterDegree()
        {
            var m = new MirrorLayout { yawRange = new List<float> { -10f, 10f } };
            List<float> ys = m.YawSamples();
            Assert.AreEqual(81, ys.Count);
            Assert.AreEqual(-10f, ys[0]);
            Assert.AreEqual(-9.75f, ys[1], 1e-5f);
            Assert.AreEqual(10f, ys[80], 1e-4f);
            CollectionAssert.AreEqual(new[] { 0.1f, 0.35f, 0.6f, 0.85f, 1f },
                new MirrorLayout { yawRange = new List<float> { 0.1f, 1f } }.YawSamples().Select(y => (float)Math.Round(y, 4)));
            Assert.AreEqual(5f, m.ClampYaw(5f));
            Assert.AreEqual(10f, m.ClampYaw(30f));
        }

        [Test]
        public void Model_ByYaw_MatchesTheStepPathAtAStepYaw()
        {
            LevelLayout stepped = LevelLayout.FromJson(Ch5TestLevels.Base);
            LevelLayout continuous = LevelLayout.FromJson(Continuous());
            var a = new ShadowSurfaceModel(stepped, stepped.shadowSurfaces[0]);
            var b = new ShadowSurfaceModel(continuous, continuous.shadowSurfaces[0]);
            Assert.IsTrue(b.IsContinuous);
            Assert.AreEqual(0, b.StepCount);
            for (int step = 0; step < a.StepCount; step++)
            {
                float yaw = stepped.mirrors[0].yawSteps[step];
                Assert.That(Vector3.Distance(a.Light(step), b.LightAtYaw(yaw)), Is.LessThan(1e-6f));
                CollectionAssert.AreEqual(a.Solid(step), b.SolidAtYaw(yaw), $"step {step} = yaw {yaw}");
            }
        }

        [Test]
        public void StuckUnion_CoversEverySampleOfTheRange()
        {
            LevelLayout level = LevelLayout.FromJson(Continuous());
            var model = new ShadowSurfaceModel(level, level.shadowSurfaces[0]);
            bool[] union = model.UnionOfSteps();
            foreach (float yaw in new[] { -40f, -12.25f, 0f, 21.75f, 40f })
            {
                bool[] solid = model.SolidAtYaw(yaw);
                for (int i = 0; i < solid.Length; i++)
                    if (solid[i]) Assert.IsTrue(union[i], $"cell {i} solid at yaw {yaw} is in the union");
            }
            Assert.AreSame(union, model.UnionOfSteps(), "cached");
        }
    }
}
