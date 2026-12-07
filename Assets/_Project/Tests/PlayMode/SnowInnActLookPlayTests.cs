using System.Collections;
using System.IO;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// C6-L1 act look on <c>Level_C6_SnowInn</c>: <see cref="SnowInnActLook"/> follows the act (dusk at the start, night and
    /// dawn after the act switches) and a checkpoint continue lands in the saved act's look. Presentation only: the
    /// shader globals, ambient and the moon change; nothing else is asserted here. C6-L2: the light layers, the night
    /// accents, the blend on a door switch and the instant cut under reduced motion.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SnowInnActLookPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC6SnowInnAutoplay.Id;

        static SnowInnActLook Look => SnowInnActLook.Active;

        IEnumerator SwitchTo(int act, string via)
        {
            int before = Puzzle.ActSwitchCount;
            Assert.IsTrue(Puzzle.RequestActSwitch(act, via), $"switch to act {act}");
            int applied = Look.ApplyCount;
            yield return WaitUntil(() => Puzzle.ActSwitchCount == before + 1 && Puzzle.State == PuzzleState.Playing
                                         && Puzzle.FadeAlpha <= 0f, 8f);
            Assert.AreEqual(before + 1, Puzzle.ActSwitchCount, $"the switch to act {act} went through (not a timeout)");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, $"act {act}: back to playing");
            yield return WaitSeconds(0.2f);
            Assert.Greater(Look.ApplyCount, applied, $"act {act}: the look was re-applied by the switch");
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion)
                Assert.IsFalse(Look.Transitioning, $"act {act}: reduced motion cuts the light at once");
            else
            {
                // C6-L2: a door switch blends the light (window light out, lamps up) instead of cutting
                Assert.IsTrue(Look.Transitioning, $"act {act}: the light is still changing just after the switch");
                Assert.Greater(Look.TransitionProgress, 0f, $"act {act}: the blend has started");
                yield return WaitUntil(() => !Look.Transitioning, SnowInnActLook.TransitionSeconds + 3f);
                Assert.IsFalse(Look.Transitioning, $"act {act}: the blend finished (not a timeout)");
            }
        }

        static void AssertLook(string act, string when)
        {
            Assert.IsNotNull(Look, $"{when}: the act look is installed");
            Assert.AreEqual(act, ActDirector.CurrentActId, $"{when}: act");
            Assert.AreEqual(act, Look.AppliedAct, $"{when}: the look follows the act");
            SnowInnActLook.Look want = SnowInnActLook.For(act);
            Vector4 cool = SnowInnActLook.GlobalCoolGain, warm = SnowInnActLook.GlobalWarmGain, sky = SnowInnActLook.GlobalSkyGain;
            Assert.AreEqual(want.CoolGain.b, cool.z, 1e-3f, $"{when}: moon-light gain");
            Assert.AreEqual(want.WarmGain.r, warm.x, 1e-3f, $"{when}: lamp-light gain");
            Assert.AreEqual(want.SkyGain.b, sky.z, 1e-3f, $"{when}: sky gain");
            Assert.AreEqual(want.SunLayer.r, SnowInnActLook.GlobalSunLayer.x, 1e-3f, $"{when}: sun layer");
            Assert.AreEqual(want.LampLayer.r, SnowInnActLook.GlobalLampLayer.x, 1e-3f, $"{when}: lamp layer");
            Assert.AreEqual(want.Accent, Look.AccentIntensity, 1e-3f, $"{when}: interactable accents");
        }

        [UnityTest]
        public IEnumerator Look_FollowsTheAct_AndACheckpointContinue()
        {
            yield return LoadAndSettle();
            AssertLook(SnowInnActLook.Dusk, "level start");
            Color duskAmbient = RenderSettings.ambientSkyColor;
            Light moon = RenderSettings.sun;
            float duskMoon = moon != null ? moon.intensity : 0f;

            yield return SwitchTo(1, "Socket_UP_01");
            AssertLook(SnowInnActLook.Night, "after the night switch");
            Assert.Less(RenderSettings.ambientSkyColor.grayscale, duskAmbient.grayscale, "night: darker ambient");
            if (moon != null) Assert.Less(moon.intensity, duskMoon, "night: dimmer moon");
            Assert.Less(SnowInnActLook.GlobalCoolGain.x, SnowInnActLook.GlobalWarmGain.x, "night: lamps dominate the moon");
            Assert.AreEqual(0f, SnowInnActLook.GlobalSunLayer.x, 1e-4f, "night: no sun in the layered rooms");
            Assert.Greater(Look.AccentCount, 4, "night: accent lights on the interactables");
            Assert.Greater(Look.AccentIntensity, 0.5f, "night: the accents are on");

            yield return SwitchTo(2, "Socket_BATH_01");
            AssertLook(SnowInnActLook.Dawn, "after the dawn switch");
            Assert.Greater(RenderSettings.ambientSkyColor.grayscale, duskAmbient.grayscale, "dawn: paler ambient");

            Assert.IsTrue(File.Exists(CheckpointStore.FilePath), "the dawn start is checkpointed");
            Assert.AreEqual(SnowInnActLook.Dawn, WorldSnapshot.FromJson(File.ReadAllText(CheckpointStore.FilePath)).act,
                "the checkpoint is the dawn");
            SnowInnActLook old = Look;
            yield return LoadAndSettle();
            Assert.IsTrue(old == null, "the reload built a new scene (the old look is gone)");
            Assert.AreEqual(0, ActDirector.Active.SwitchCount, "a load is not a door switch");
            AssertLook(SnowInnActLook.Dawn, "after a checkpoint continue");
            Assert.IsFalse(Look.Transitioning, "a continue shows the act at once (no blend)");
        }

        [UnityTest]
        public IEnumerator Look_ReducedMotion_CutsAtOnce()
        {
            RotationComfort was = ComfortSettings.Rotation;
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            try
            {
                yield return LoadAndSettle();
                int blends = Look.TransitionCount;
                yield return SwitchTo(1, "Socket_UP_01");
                AssertLook(SnowInnActLook.Night, "reduced motion: night");
                Assert.AreEqual(blends, Look.TransitionCount, "reduced motion: no blend was started");
            }
            finally
            {
                ComfortSettings.Rotation = was;
            }
        }
    }
}
