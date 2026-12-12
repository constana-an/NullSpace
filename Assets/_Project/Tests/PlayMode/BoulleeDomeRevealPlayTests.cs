using System.Collections;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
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
        static PlayerInputController InputCtl => Motor.GetComponent<PlayerInputController>();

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
            Assert.IsTrue(reveal.ThroatClipped, "C5M #58: the coffer throat is not drawn while the dome is open");

            Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State, "a few metres into the hall starts it");
            Assert.IsTrue(GameProgress.Current.HasSeen(reveal.SeenId), "seen from the start (an interrupted moment never replays)");
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 10f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            Assert.IsTrue(reveal.RingsAtRest, "closed pose, exactly");
            Assert.AreEqual(BoulleeDomeTimeline.FinalStarClock, Shader.GetGlobalFloat("_BoulleeStarClock"), "every star lit");
            Assert.AreEqual(0f, Shader.GetGlobalVector("_BoulleeDomeMoon").w, 1e-6f, "no open-sky moon once closed");
            Assert.IsFalse(reveal.ThroatClipped, "C5M #58: the closed dome draws its throat again");
            Assert.AreEqual(0f, reveal.DarkWeight, "C5M #57: no dark grade after the moment");
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_BoulleeHoleBoost"), "C5M #57: no star boost after the moment");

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
            Assert.IsTrue(InputCtl.IsHeld, "A12: still looking up");
            var cue = System.Array.Find(reveal.GetComponents<AudioSource>(), a => a.clip != null && a.clip.name == "BoulleeDomeGrind");
            Assert.IsNotNull(cue, "the prepared PCM is bound to the real dome source during the reveal");
            Assert.AreEqual(44100, cue.clip.frequency);
            Assert.Greater(cue.clip.length, reveal.Timeline.Duration);
            Puzzle.RequestReset();
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            Assert.IsTrue(reveal.RingsAtRest);
            Assert.IsFalse(InputCtl.IsHeld, "A12: Reset gives the view back");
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
                Assert.IsFalse(InputCtl.IsHeld, "A12: reduced motion never takes the camera");
                Assert.IsFalse(reveal.HoldsView);
                Assert.Less(Puzzle.FadeAlpha, 0.5f, "no one-frame cut to black: the screen darkens gradually");
                Assert.IsFalse(reveal.RingsAtRest, "still open while the screen darkens");
                // A12: the open sky is held (the player may look up by themselves), with the camera theirs
                float pitch = Camera.Pitch;
                yield return WaitUntil(() => reveal.Elapsed > reveal.Timeline.HoldSeconds * 0.8f, 3f);
                Assert.IsFalse(reveal.RingsAtRest, "still open during the wait");
                Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, "the camera was not turned");
                Assert.IsFalse(InputCtl.IsHeld);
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

        // A12 (Ch5_A12_Plan P0): the moment takes the view, looks up at the real sky, holds it with the dome still,
        // and gives the view back as the closing starts, at the pitch it holds (no jump); a press during the hold is
        // never carried over
        [UnityTest]
        public IEnumerator LookUp_TakesTheView_HoldsTheSky_ThenHandsBackWithoutAJump()
        {
            BoulleeDomeReveal.TimeScaleForTests = 3f;
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Reveal;
            Motor.Teleport(new Vector3(0.5f, 0f, 3.5f), Quaternion.Euler(0f, 180f, 0f));
            Camera.SetPitch(0f);
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            yield return null;
            Assert.IsTrue(reveal.HoldsView, "the moment holds the view");
            Assert.IsTrue(InputCtl.IsHeld);
            StringAssert.StartsWith("cinematic_dome", InputCtl.BlockReason, "the takeover is a logged block reason");

            // input during the hold does nothing and is not replayed later
            Press(m_Keyboard.wKey);
            Press(m_Keyboard.spaceKey);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "no movement while held");
            Release(m_Keyboard.spaceKey);
            Release(m_Keyboard.wKey);

            BoulleeDomeTimeline tl = reveal.Timeline;
            yield return WaitUntil(() => reveal.Elapsed > tl.LookSeconds + 0.3f, 3f);
            Assert.Less(Camera.Pitch, -BoulleeDomeReveal.LookElevation + 8f, "looked up to about 72 degrees");
            Assert.Greater(Camera.Pitch, -85f, "within the pitch limit");

            // the gaze: the dome does not move, the open sky (moon) is up
            yield return WaitUntil(() => reveal.Elapsed > tl.LookSeconds + tl.GazeSeconds * 0.6f, 4f);
            Assert.IsTrue(reveal.HoldsView);
            for (int i = 0; i < reveal.RingCount; i++) Assert.Less(reveal.RingLift(i), 0.5f, $"ring {i} still folded during the gaze");
            Assert.AreEqual(BoulleeDomeReveal.MoonPeak, Shader.GetGlobalVector("_BoulleeDomeMoon").w, 1e-4f, "the open sky");

            // hand-back: the frame the closing starts; the pitch stays where it is
            float last = Camera.Pitch;
            float end = RobotTime + 4f;
            while (reveal.HoldsView && RobotTime < end) { last = Camera.Pitch; yield return null; }
            Assert.IsFalse(reveal.HoldsView, "the view is given back");
            Assert.IsFalse(InputCtl.IsHeld);
            Assert.AreEqual(last, Camera.Pitch, 1f, "no pitch jump at the hand-back");
            yield return null;
            yield return null;
            Assert.AreEqual(last, Camera.Pitch, 1f, "and none on the next frames");
            Assert.AreEqual("", InputCtl.BlockReason, "input is read again");
            Assert.IsFalse(Motor.JumpBuffered, "the jump pressed during the hold was not carried over");
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State, "the closing runs");
            yield return AssertCanMove();
        }
    }
    /// <summary>
    /// C5M #57 (lead review): the day look's dark grade is a global Volume; it may only grade a camera in the hall. In
    /// the real <c>Level_C5_Monument</c> (H1 is the day look from the yard): the dark phase grades the hall, leaving the
    /// hall mid-moment drops it at once, coming back picks it up again, and a (zone) reset ends it.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class BoulleeDomeDarkPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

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

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 23 s (2026-12-03)
        public IEnumerator DayDark_OnlyInTheHall_LeavingDropsIt_ResetEndsIt()
        {
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            Assert.IsNotNull(reveal);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Waiting, reveal.State);
            Assert.IsFalse(reveal.NightLook, "H1 from the yard is the day look");
            Vector3 outside = Motor.FeetPosition;
            Quaternion outsideRot = Motor.transform.rotation;
            // the hall's ring floor (y 0) south of the sunken centre (y -9), inside the trigger
            Vector3 inside = new Vector3(0f, 0f, -7f);
            Assert.IsTrue(reveal.InTrigger(inside), $"(0, 0, -7) is in the reveal's trigger (centre {reveal.HallCentre}, r {reveal.TriggerRadius})");

            Motor.Teleport(inside, Quaternion.identity);
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State, $"entering the hall starts it (feet {Motor.FeetPosition})");
            BoulleeDomeTimeline tl = reveal.Timeline;
            yield return WaitUntil(() => reveal.Elapsed > tl.StarPhaseStart + 0.5f, 10f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State, "still in the dark / star phase");
            Assert.Greater(reveal.DarkWeight, 0.9f, "the hall is dark");
            Assert.Greater(Shader.GetGlobalFloat("_BoulleeHoleBoost"), 1f, "the stars are boosted");

            // leave the hall during the dark phase: no grade anywhere else
            Motor.Teleport(outside, outsideRot);
            yield return null;
            yield return null;
            Assert.IsFalse(reveal.CameraInHall(UnityEngine.Camera.main));
            Assert.AreEqual(0f, reveal.DarkWeight, "outside the hall the level is not darkened");
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_BoulleeHoleBoost"));

            // back in while it still runs: the hall is dark again; a reset ends it for good
            Motor.Teleport(inside, Quaternion.identity);
            yield return null;
            yield return null;
            if (reveal.State == BoulleeDomeReveal.Phase.Playing && reveal.Elapsed < tl.StarPhaseEnd)
                Assert.Greater(reveal.DarkWeight, 0.9f, "back in the hall mid-moment: dark again");
            Puzzle.RequestReset();
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 3f);
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);
            Assert.AreEqual(0f, reveal.DarkWeight, "a reset ends the dark phase");
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_BoulleeHoleBoost"));
        }

        /// <summary>
        /// c5-look3 (Ch5_Study_v1 §0: D3 / E2 / S1 read brighter while the dome waited): the open dome's sky ambient is a
        /// global every compiled room adds, so a room seen by a camera outside H1 must look the same whether H1's dome is
        /// waiting (open) or done, while the hall's own cameras still get the open sky.
        /// </summary>
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 21 s under load (2026-12-03)
        public IEnumerator WaitingDome_DoesNotLightOtherRooms()
        {
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            Assert.IsNotNull(reveal);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Waiting, reveal.State, "the yard spawn: H1's dome still open");
            Assert.Greater(((Vector3)(Vector4)reveal.SkyValue).magnitude, 0.05f, "the open dome has a sky ambient");
            var go = new GameObject("ProbeCam");
            var cam = go.AddComponent<UnityEngine.Camera>();
            cam.fieldOfView = 75f;
            cam.enabled = false;
            var rt = new RenderTexture(320, 180, 24);
            cam.targetTexture = rt;
            // D3 (crypt end room), looking north, and the hall's south walkway
            var views = new[] { (new Vector3(0f, -20f + 1.65f, 20f), "D3"), (new Vector3(54f, 1.65f, 0f), "E2") };
            var waiting = new float[views.Length];
            for (int i = 0; i < views.Length; i++)
            {
                go.transform.SetPositionAndRotation(views[i].Item1, Quaternion.LookRotation(i == 0 ? Vector3.forward : Vector3.right));
                yield return null;
                waiting[i] = Luminance(cam, rt);
                Assert.AreEqual(Vector4.zero, Shader.GetGlobalVector("_BoulleeDomeSky"), $"{views[i].Item2}: rendered without the hall's sky");
            }
            go.transform.SetPositionAndRotation(new Vector3(0f, 1.65f, -12f), Quaternion.Euler(-35f, 0f, 0f));
            cam.Render();
            Assert.Greater(((Vector3)(Vector4)Shader.GetGlobalVector("_BoulleeDomeSky")).magnitude, 0.05f, "a camera in the hall gets the open sky");
            reveal.PreviewAt(10000f);
            yield return null;
            for (int i = 0; i < views.Length; i++)
            {
                go.transform.SetPositionAndRotation(views[i].Item1, Quaternion.LookRotation(i == 0 ? Vector3.forward : Vector3.right));
                yield return null;
                float done = Luminance(cam, rt);
                Assert.AreEqual(done, waiting[i], 0.01f, $"{views[i].Item2}: the same whether H1's dome waits or is done");
            }
            rt.Release();
            Object.Destroy(rt);
            Object.Destroy(go);
        }

        static float Luminance(UnityEngine.Camera cam, RenderTexture rt)
        {
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            tex.Apply();
            RenderTexture.active = null;
            float sum = 0f;
            foreach (Color32 c in tex.GetPixels32()) sum += (0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b) / 255f;
            float mean = sum / (rt.width * rt.height);
            Object.Destroy(tex);
            return mean;
        }

        PlayerInputController InputCtl => Motor.GetComponent<PlayerInputController>();

        IEnumerator EnterHall(BoulleeDomeReveal reveal)
        {
            Motor.Teleport(new Vector3(0f, 0f, -7f), Quaternion.identity);
            Camera.SetPitch(0f);
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State);
            Assert.IsFalse(reveal.NightLook, "H1 from the yard is the day look");
        }

        static void AssertCleanEnd(BoulleeDomeReveal reveal, string what)
        {
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State, what);
            Assert.IsTrue(reveal.RingsAtRest, what + ": dome closed");
            Assert.AreEqual(0f, reveal.DarkWeight, what + ": no dark grade");
            Assert.AreEqual(0f, Shader.GetGlobalFloat("_BoulleeHoleBoost"), what + ": no star boost");
            Assert.IsFalse(reveal.ThroatClipped, what + ": throat clip off");
            Assert.AreEqual(BoulleeDomeTimeline.FinalStarClock, Shader.GetGlobalFloat("_BoulleeStarClock"), what + ": every star lit");
            Assert.IsFalse(reveal.HoldsView, what + ": view given back");
        }

        // C5M I1 / I1b: the day look keeps the camera through the whole closing and the stars and hands it back (eased,
        // no jump, lowered to the hall, the dark lifting) when the star ceiling is mostly lit; the whole moment is 18-22 s
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 25 s (2026-12-03)
        public IEnumerator I1_DayLook_LocksThroughTheClose_UntilCeilingLit()
        {
            BoulleeDomeReveal.TimeScaleForTests = 3f;
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            yield return EnterHall(reveal);
            BoulleeDomeTimeline tl = reveal.Timeline;
            Assert.That(tl.Duration, Is.InRange(18f, 22f), "day total");
            Assert.LessOrEqual(tl.Duration, 22f, "day total <= 22 s");
            Assert.That(tl.HoldSeconds, Is.InRange(3f, 4f), "open sky");
            yield return null;
            Assert.IsTrue(reveal.HoldsView);
            StringAssert.StartsWith("cinematic_dome", InputCtl.BlockReason, "held through Suspend (input hygiene)");

            yield return WaitUntil(() => reveal.Elapsed > tl.HoldSeconds + tl.CloseSeconds * 0.5f, 5f);
            Assert.IsTrue(reveal.HoldsView, "still locked mid-close");
            Assert.IsTrue(InputCtl.IsHeld);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            yield return WaitUntil(() => reveal.Elapsed > tl.CloseEnd + 0.1f, 5f);
            Assert.IsTrue(reveal.HoldsView, "still locked in the dark beat");
            yield return WaitUntil(() => Shader.GetGlobalFloat("_BoulleeStarClock") > BoulleeDomeTimeline.FirstStarsClock + 0.5f, 5f);
            Assert.IsTrue(reveal.HoldsView, "still locked after the first stars (I1b)");

            float last = Camera.Pitch, step = 0f;
            float end = RobotTime + 5f;
            while (reveal.HoldsView && RobotTime < end)
            {
                step = Mathf.Abs(Camera.Pitch - last);
                last = Camera.Pitch;
                yield return null;
            }
            Assert.IsFalse(reveal.HoldsView, "handed back");
            Assert.GreaterOrEqual(reveal.Elapsed, tl.LockEnd - 1e-3f, "not before the ceiling is lit");
            Assert.Less(reveal.Elapsed, tl.LockEnd + 0.5f);
            Assert.GreaterOrEqual(Shader.GetGlobalFloat("_BoulleeStarClock"), BoulleeDomeTimeline.CeilingLitClock - 0.1f, "the star ceiling is mostly lit");
            Assert.Less(reveal.DarkWeight, 0.9f, "the dark is lifting at the hand-back");
            Assert.Greater(Camera.Pitch, 0f, "lowered to the hall (looking down at the hand-back)");
            Assert.Less(step, 0.5f, "the pan had eased to rest");
            Assert.AreEqual(last, Camera.Pitch, 1f, "no pitch jump at the hand-back");
            yield return null;
            yield return null;
            Assert.AreEqual("", InputCtl.BlockReason, "input is read again (resumed)");
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State, "the stars and the return run on");
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 6f);
            AssertCleanEnd(reveal, "after the moment");
        }

        // C5M I1: Jump while the view is held skips to the clean end state, input resumed, the press not carried over
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 24 s (2026-12-03)
        public IEnumerator I1_DayLook_Skip_EndsInTheCleanState()
        {
            BoulleeDomeReveal.TimeScaleForTests = 1f;
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            yield return EnterHall(reveal);
            BoulleeDomeTimeline tl = reveal.Timeline;
            // a press inside the first moments never skips (it may be the jump that carried the player in)
            Press(m_Keyboard.spaceKey);
            yield return null;
            Release(m_Keyboard.spaceKey);
            yield return WaitUntil(() => reveal.Elapsed > tl.HoldSeconds + 1f, 8f);   // closing, dark grade on its way
            Assert.IsTrue(reveal.HoldsView, "an early press did not skip");
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State);
            Press(m_Keyboard.spaceKey);
            yield return null;
            yield return null;
            Release(m_Keyboard.spaceKey);
            AssertCleanEnd(reveal, "skipped");
            Assert.IsFalse(InputCtl.IsHeld);
            yield return null;
            yield return null;
            Assert.AreEqual("", InputCtl.BlockReason, "input resumed");
            Assert.IsFalse(Motor.JumpBuffered, "the skip press is not a jump");
            yield return AssertCanMove();
        }

        // C5M I1: reduced motion: no camera, a short fade version, the same clean end
        // Ch5 review (user 2026-11-29): after the day moment, the first night opens the dome again and plays the short
        // night moment (8-10 s, skippable, no dark grade); a second night and a return to day do not replay anything.
        [UnityTest, Timeout(300000)]
        [Exhaustive] // 23 s (2026-12-03)
        public IEnumerator NightShort_FirstNightOnly_DayAndNightSeparate()
        {
            yield return LoadAndSettle();
            BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
            Assert.IsNotNull(reveal);
            Assert.IsTrue(reveal.HasBothLooks, "H1 has a day and a night look");
            Vector3 outside = Motor.FeetPosition;
            Quaternion outsideRot = Motor.transform.rotation;

            yield return EnterHall(reveal);
            Assert.IsTrue(GameProgress.Current.HasSeen(reveal.SeenId));
            Assert.IsFalse(GameProgress.Current.HasSeen(reveal.NightSeenId), "the day moment does not count for the night");
            Assert.IsTrue(reveal.Skip());
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State);

            Motor.Teleport(outside, outsideRot);
            yield return null;
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return null;
            yield return null;
            Assert.IsTrue(reveal.NightLook);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Waiting, reveal.State, "the first night opens the dome again");

            Motor.Teleport(new Vector3(0f, 0f, -7f), Quaternion.identity);
            Camera.SetPitch(0f);
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Playing, 3f);
            Assert.AreEqual(BoulleeDomeReveal.Phase.Playing, reveal.State);
            Assert.IsTrue(reveal.ShortNight);
            Assert.That(reveal.Timeline.Duration, Is.InRange(8f, 10f));
            Assert.IsTrue(GameProgress.Current.HasSeen(reveal.NightSeenId));
            Assert.IsTrue(reveal.HoldsView, "the short night takes the view (skippable)");
            yield return WaitUntil(() => reveal.Elapsed > reveal.Timeline.StarPhaseStart + 0.2f, 4f);
            Assert.AreEqual(0f, reveal.DarkWeight, "no day dark grade at night");
            yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 4f);
            AssertCleanEnd(reveal, "short night");

            // a second night, and back to day: nothing replays
            Motor.Teleport(outside, outsideRot);
            yield return null;
            NightDirector.Active.SetTimeForTest(TimeOfDay.Day);
            yield return null;
            yield return null;
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State, "day seen: stays closed");
            NightDirector.Active.SetTimeForTest(TimeOfDay.Night);
            yield return null;
            yield return null;
            Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State, "night seen: stays closed");
        }

        [UnityTest, Timeout(300000)]
        [Exhaustive] // 24 s (2026-12-03)
        public IEnumerator I1_DayLook_ReducedMotion_ShortFade_CleanEnd()
        {
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            try
            {
                BoulleeDomeReveal.TimeScaleForTests = 2f;
                yield return LoadAndSettle();
                BoulleeDomeReveal reveal = Object.FindAnyObjectByType<BoulleeDomeReveal>();
                yield return EnterHall(reveal);
                Assert.IsTrue(reveal.Timeline.Reduced);
                Assert.Less(reveal.Timeline.Duration, 10f, "short version");
                yield return null;
                Assert.IsFalse(reveal.HoldsView, "no forced camera");
                Assert.IsFalse(InputCtl.IsHeld);
                float pitch = Camera.Pitch;
                yield return WaitUntil(() => reveal.RingsAtRest, 4f);
                Assert.Greater(Puzzle.FadeAlpha, 0.9f, "the dome closes only behind black");
                Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, "the camera was not turned");
                yield return WaitUntil(() => reveal.State == BoulleeDomeReveal.Phase.Done, 8f);
                AssertCleanEnd(reveal, "reduced");
                Assert.AreEqual("", InputCtl.BlockReason);
            }
            finally
            {
                ComfortSettings.Rotation = RotationComfort.Smooth;
            }
        }
    }
}
