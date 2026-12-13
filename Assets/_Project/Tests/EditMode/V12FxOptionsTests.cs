using NullSpace.Core;
using NullSpace.Playtests;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>V12 step 06: command-line switches and density of the sanctuary ambient effects.</summary>
    public class V12FxOptionsTests
    {
        [Test]
        public void NoArguments_BothOn()
        {
            Assert.IsTrue(V12FxOptions.Parse(null).Dust);
            Assert.IsTrue(V12FxOptions.Parse(null).Mist);
            var o = V12FxOptions.Parse(new[] { "NULL SPACE", "-level", "Level_ParadoxSanctuary", "-frametimes" });
            Assert.IsTrue(o.Dust && o.Mist);
            Assert.IsTrue(V12FxOptions.Default.Dust && V12FxOptions.Default.Mist);
        }

        [TestCase("-nov12fx", false, false)]
        [TestCase("-nov12dust", false, true)]
        [TestCase("-nov12mist", true, false)]
        [TestCase("-NOV12DUST", false, true)]
        [TestCase("-nov12dusty", true, true)]
        [TestCase("nov12fx", true, true)]
        public void SingleFlag(string flag, bool dust, bool mist)
        {
            var o = V12FxOptions.Parse(new[] { "game", flag });
            Assert.AreEqual(dust, o.Dust, "dust");
            Assert.AreEqual(mist, o.Mist, "mist");
        }

        [Test]
        public void BothSingleFlags_BothOff()
        {
            var o = V12FxOptions.Parse(new[] { "-nov12mist", null, "", "-nov12dust" });
            Assert.IsFalse(o.Dust);
            Assert.IsFalse(o.Mist);
        }

        [Test]
        public void Density_DefaultFull_PerformanceHalf_ReducedMotionDropsDust()
        {
            var smooth = RotationComfort.Smooth;
            Assert.AreEqual(1f, V12FxOptions.DustDensity(DisplaySettings.DetailMode.Default, smooth));
            Assert.AreEqual(1f, V12FxOptions.DustDensity(DisplaySettings.DetailMode.High, smooth));
            Assert.AreEqual(.5f, V12FxOptions.DustDensity(DisplaySettings.DetailMode.Performance, smooth));
            Assert.AreEqual(1f, V12FxOptions.DustDensity(DisplaySettings.DetailMode.Default, RotationComfort.Fast));
            Assert.AreEqual(0f, V12FxOptions.DustDensity(DisplaySettings.DetailMode.High, RotationComfort.ReducedMotion));

            Assert.AreEqual(1f, V12FxOptions.MistDensity(DisplaySettings.DetailMode.Default, smooth));
            Assert.AreEqual(.5f, V12FxOptions.MistDensity(DisplaySettings.DetailMode.Performance, smooth));
            Assert.AreEqual(.5f, V12FxOptions.MistDensity(DisplaySettings.DetailMode.Default, RotationComfort.ReducedMotion));
            Assert.AreEqual(.25f, V12FxOptions.MistDensity(DisplaySettings.DetailMode.Performance, RotationComfort.ReducedMotion));

            Assert.AreEqual(1f, V12FxOptions.MotionScale(smooth));
            Assert.Less(V12FxOptions.MotionScale(RotationComfort.ReducedMotion), 1f);
        }

        [Test]
        public void Budget_UnderThreeHundredParticlesEach()
        {
            Assert.LessOrEqual(V12AmbientFx.DustPerLamp * 4, 300);
            Assert.LessOrEqual(V12AmbientFx.MistMax, 300);
            // Steady state (rate x mean life 8.5 s) stays inside the cap: no visible pops from the limit.
            Assert.LessOrEqual(V12AmbientFx.DustRatePerLamp * 8.5f, V12AmbientFx.DustPerLamp);
            Assert.LessOrEqual(V12AmbientFx.MistRate * 8.5f, V12AmbientFx.MistMax);
        }
    }
}
