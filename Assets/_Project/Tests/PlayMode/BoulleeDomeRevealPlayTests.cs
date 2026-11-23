using System.Collections;
using NullSpace.Core;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5 A8 (ArtBible/Ch5_A8_Plan.md P0): in the generated <c>Sandbox_Boullee_02</c>, the dome waits folded; walking a
    /// few metres into the hall starts the closing, which ends in the closed pose with every star lit; the save marks it
    /// seen and the next load starts closed (no second play). Timeline run 6x faster.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class BoulleeDomeRevealPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Boullee_02";

        static BoulleeDomeReveal Reveal => Object.FindAnyObjectByType<BoulleeDomeReveal>();

        public override void Setup()
        {
            base.Setup();
            BoulleeDomeReveal.ForceReplay = false;
            BoulleeDomeReveal.TimeScaleForTests = 6f;
            ComfortSettings.Rotation = RotationComfort.Smooth;
        }

        public override void TearDown()
        {
            BoulleeDomeReveal.TimeScaleForTests = 1f;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator EnteringTheHall_ClosesTheDome_Once()
        {
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Reveal;
            Assert.IsNotNull(reveal, "the style wires the dome reveal");
            Assert.Greater(reveal.RingCount, 3);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Waiting, reveal.State, "fresh save: the dome waits folded");
            Assert.Less(reveal.RingLift(0), 0.5f, "folded ring");
            Assert.IsFalse(GameProgress.Current.HasSeen(reveal.SeenId));

            Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State, "a few metres into the hall starts it");
            Assert.IsTrue(GameProgress.Current.HasSeen(reveal.SeenId), "seen from the start (an interrupted moment never replays)");
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 10f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            Assert.IsTrue(reveal.RingsAtRest, "closed pose, exactly");
            Assert.AreEqual(BoulleeDomeTimeline.FinalStarClock, Shader.GetGlobalFloat("_BoulleeStarClock"), "every star lit");
            Assert.AreEqual(0f, Shader.GetGlobalVector("_BoulleeDomeMoon").w, 1e-6f, "no open-sky moon once closed");

            yield return LoadAndSettle();      // the same save: the hall starts closed
            reveal = Reveal;
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State, "no second play");
            Assert.IsTrue(reveal.RingsAtRest);
            Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
        }

        [UnityTest]
        public IEnumerator ResetPuzzle_WhileClosing_JumpsToTheEndState()
        {
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Reveal;
            BoulleeDomeReveal.TimeScaleForTests = 1f;
            Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            yield return WaitSeconds(1f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State);
            Puzzle.RequestReset();
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            Assert.IsTrue(reveal.RingsAtRest);
        }

        [UnityTest]
        public IEnumerator ReducedMotion_CutsToTheClosedDome()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            try
            {
                yield return LoadAndSettle();
                BoulleeDomeReveal reveal = Reveal;
                Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
                yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
                Assert.IsTrue(reveal.Timeline.Reduced);
                Assert.Less(Puzzle.FadeAlpha, 0.5f, "no one-frame cut to black: the screen darkens gradually");
                Assert.IsFalse(reveal.RingsAtRest, "still open while the screen darkens");
                yield return WaitUntil(() => reveal.RingsAtRest, 3f);
                Assert.IsTrue(reveal.RingsAtRest, "no ring motion: closed while black");
                Assert.Greater(Puzzle.FadeAlpha, 0.9f, "the dome closes only behind black");
                yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 6f);
                Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            }
            finally
            {
                ComfortSettings.Rotation = RotationComfort.Smooth;
            }
        }
    }
}
