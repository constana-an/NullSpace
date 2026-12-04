using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// c5-look3 r3 (lead 2026-11-30): grabbing a crank with a row in Resources/MirrorCrankGuides.json turns the view
    /// once, smoothly, to the mirror and a landing (N and D: the wheel low in the frame too); any look input ends it for
    /// good; letting go (E, Esc, focus loss, reset) cancels it; reduced motion = no guide; cranks without a row are
    /// unchanged; the crank stays held and turns after the view has turned away (keyboard and gamepad).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class MirrorCrankGuidePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        RotationComfort m_Comfort;

        public override void Setup()
        {
            base.Setup();
            m_Comfort = ComfortSettings.Rotation;
            ComfortSettings.Rotation = RotationComfort.Smooth;
        }


        static MirrorController Mirror(string id) => Object.FindObjectsByType<MirrorController>(FindObjectsSortMode.None).Single(m => m.Id == id);
        static MirrorCrank Crank(string mirror, string id) => Mirror(mirror).Cranks.Single(c => c.Id == id);
        static MirrorCrankGuide Guide(string mirror) => Mirror(mirror).GetComponent<MirrorCrankGuide>();

        // the autoplay's stands (LevelC5MonumentAutoplay)
        static readonly Vector3 NStand = new Vector3(3f, 0f, 81.8f), DStand = new Vector3(-2.4f, -16f, -9.6f),
                                HStand = new Vector3(2.5f, 0f, -4.3f), DFarStand = new Vector3(-1.6f, -16f, 9.0f);

        /// <summary>
        /// The real flow in a hall with a dome moment (BoulleeDomeReveal, H1): the first time the player's feet are in
        /// the hall the reveal starts and holds the view, and while it holds, Interact / Jump / Confirm is its skip key
        /// (BoulleeDomeReveal.Update, PlayerInputController.CinematicSkipPressed); MirrorController.TryGrab has no dome
        /// condition, but the E press never reaches the crank until the moment is over. So, as a player would, a
        /// reveal that is playing here is skipped with E (after BoulleeDomeTimeline.SkipDelaySeconds) before the grab.
        /// </summary>
        IEnumerator EndDomeMomentHere(Vector3 feet)
        {
            foreach (BoulleeDomeReveal reveal in Object.FindObjectsByType<BoulleeDomeReveal>(FindObjectsSortMode.None))
            {
                if (!reveal.InTrigger(feet)) continue;
                yield return WaitUntil(() => reveal.State != BoulleeDomeReveal.Phase.Waiting, 2f);
                if (reveal.State != BoulleeDomeReveal.Phase.Playing) continue;
                yield return WaitSeconds(BoulleeDomeTimeline.SkipDelaySeconds + 0.2f);
                yield return Tap(m_Keyboard.eKey);
                yield return null;
                Assert.AreEqual(BoulleeDomeReveal.Phase.Done, reveal.State, "the dome moment was skipped the player's way");
                yield return WaitSeconds(0.2f);
            }
        }

        IEnumerator GrabAt(Vector3 feet, string mirror, string crank, bool viaGamepad = false, Gamepad pad = null, string step = "")
        {
            Motor.Teleport(feet, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            yield return EndDomeMomentHere(feet);
            yield return AimAt(Crank(mirror, crank).transform.position);
            Assert.AreSame(Crank(mirror, crank), Motor.GetComponent<InteractionController>().CurrentTarget, $"crosshair on {crank}");
            if (viaGamepad)
            {
                Press(pad.buttonWest);
                yield return null;
                Release(pad.buttonWest);
                yield return null;
            }
            else yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(Mirror(mirror).IsCranking, $"{crank} grabbed{(step.Length > 0 ? $" ({step})" : "")}: last result " +
                $"{Mirror(mirror).LastResult}, block '{Motor.GetComponent<PlayerInputController>().BlockReason}', " +
                $"target {Motor.GetComponent<InteractionController>().CurrentTarget}, state {Puzzle.State}");
        }

        static Vector3 Vp(Vector3 world) => Camera.ViewCamera.WorldToViewportPoint(world);
        static bool InFrame(Vector3 vp) => vp.z > 0f && vp.x > 0f && vp.x < 1f && vp.y > 0f && vp.y < 1f;

        /// <summary>
        /// The aspect the camera renders at. Batch-mode PlayMode runs default to a 4:3 Game view; the game is played at
        /// 16:10 (Mac native) or 16:9, and the guide (MirrorCrankGuide.Solve) frames at the camera's own aspect. Fixed on
        /// the camera for the test (Camera.aspect, put back with ResetAspect in TearDown); nothing else changes.
        /// </summary>
        void FixAspect(float aspect)
        {
            Camera.ViewCamera.aspect = aspect;
            Assert.AreEqual(aspect, Camera.ViewCamera.aspect, 1e-4f);
        }

        public override void TearDown()
        {
            PlayerCamera cam = Motor != null ? Camera : null;
            if (cam != null && cam.ViewCamera != null) cam.ViewCamera.ResetAspect();
            ComfortSettings.Rotation = m_Comfort;
            base.TearDown();
        }

        [UnityTest]
        [Exhaustive] // 25 s (2026-12-03)
        public IEnumerator Grab_TurnsTheViewOnce_ToMirrorLandingAndWheel_ThenLookIsFree_At16x10() => GrabTurnsTheViewOnce(16f / 10f);

        [UnityTest]
        [Exhaustive] // 26 s (2026-12-03)
        public IEnumerator Grab_TurnsTheViewOnce_ToMirrorLandingAndWheel_ThenLookIsFree_At16x9() => GrabTurnsTheViewOnce(16f / 9f);

        /// <summary>
        /// 4:3 (the batch default) is a defined fallback for Crank_N_S, not a looser check: from NStand the wheel is 1.19 m
        /// from the eye and 85.4 degrees away from the mirror, more than the 75 degree vertical field of view, so no turn
        /// frames the mirror and the wheel (lowest edge 0.91 against MirrorCrankGuide.Inside 0.85, measured 2026-11-30 on
        /// int-c5r3; 16:10 and 16:9 have 104 / 186 frames for mirror, wheel and landing). At 4:3 the guide runs to its end
        /// framing the mirror and the landing only (wheelIn = 0).
        /// </summary>
        [UnityTest]
        [Exhaustive] // 27 s under load (2026-12-03)
        public IEnumerator Grab_CrankNS_At4x3_FallsBackToMirrorAndLanding()
        {
            yield return LoadAndSettle();
            FixAspect(4f / 3f);
            yield return GrabAt(NStand, "M_N", "Crank_N_S");
            Assert.IsTrue(Camera.Guiding, "the view starts turning");
            yield return WaitUntil(() => !Camera.Guiding, 3f);
            Assert.IsTrue(Camera.GuideCompleted, "the guide ran to its end");
            MirrorCrankGuide.Row row = MirrorCrankGuide.Find("Level_C5_Monument", "M_N", "Crank_N_S");
            Assert.IsTrue(InFrame(Vp(Mirror("M_N").PlatePivot.position)), "the mirror is in frame");
            Assert.IsTrue(InFrame(Vp(new Vector3(row.landing[0], row.landing[1], row.landing[2]))), "the landing is in frame");
            Assert.IsFalse(Guide("M_N").LastWheelInFrame, "4:3: the fallback frame (mirror + landing), wheelIn = 0");
            Assert.AreEqual(0f, Guide("M_N").LastGuide.z, "wheelIn = 0 in the guide's record");
        }

        IEnumerator GrabTurnsTheViewOnce(float aspect)
        {
            yield return LoadAndSettle();
            FixAspect(aspect);
            float fov = Camera.ViewCamera.fieldOfView;
            Vector3 feet0 = default;
            foreach ((Vector3 stand, string mirror, string crank, bool wheel) in new[]
                     { (NStand, "M_N", "Crank_N_S", true), (DStand, "M_D", "Crank_D_Near", true), (HStand, "M_H", "Crank_H_Island", false) })
            {
                yield return GrabAt(stand, mirror, crank);
                feet0 = Motor.FeetPosition;
                Assert.IsTrue(Camera.Guiding, $"{crank}: the view starts turning");
                yield return WaitUntil(() => !Camera.Guiding, 3f);
                Assert.IsTrue(Camera.GuideCompleted, $"{crank}: the guide ran to its end");
                Assert.AreEqual(fov, Camera.ViewCamera.fieldOfView, 1e-3f, "no FOV change");
                Assert.Less((Motor.FeetPosition - feet0).magnitude, 0.02f, "the player did not move");
                Assert.LessOrEqual(Mathf.Abs(Camera.Pitch), Camera.Tuning.pitchLimit + 1e-3f, "pitch within its limits");
                MirrorCrankGuide.Row row = MirrorCrankGuide.Find("Level_C5_Monument", mirror, crank);
                Assert.IsTrue(InFrame(Vp(Mirror(mirror).PlatePivot.position)), $"{crank}: the mirror is in frame");
                Assert.IsTrue(InFrame(Vp(new Vector3(row.landing[0], row.landing[1], row.landing[2]))), $"{crank}: the landing is in frame");
                Vector3 w = Vp(Crank(mirror, crank).transform.position + Motor.Up * row.wheelHeight);
                if (wheel) Assert.IsTrue(InFrame(w) && w.y < 0.35f,
                    $"{crank}: the wheel low in the frame ({w}); guide (yaw, pitch, wheelIn)={Guide(mirror).LastGuide} " +
                    $"mirror vp={Vp(Mirror(mirror).PlatePivot.position)} landing vp={Vp(new Vector3(row.landing[0], row.landing[1], row.landing[2]))} " +
                    $"eye={Camera.ViewCamera.transform.position} fov={Camera.ViewCamera.fieldOfView} aspect={Camera.ViewCamera.aspect} " +
                    $"pitch={Camera.Pitch} feet={Motor.FeetPosition}");
                Assert.AreEqual(wheel, Guide(mirror).LastWheelInFrame);

                // free look afterwards, never pulled back; the crank still held and turning
                float pitch = Camera.Pitch;
                Set(m_Mouse.delta, new Vector2(0f, -40f), queueEventOnly: true);
                yield return null;
                yield return WaitSeconds(0.5f);
                Assert.AreNotEqual(pitch, Camera.Pitch, "the mouse moved the view");
                Assert.IsFalse(Camera.Guiding);
                float after = Camera.Pitch;
                yield return WaitSeconds(0.8f);
                Assert.AreEqual(after, Camera.Pitch, 1e-3f, "nothing turns the view back");
                Assert.IsTrue(Mirror(mirror).IsCranking, "looking away does not let go");
                float yaw = Mirror(mirror).Yaw;
                Press(m_Keyboard.dKey);
                yield return WaitSeconds(0.5f);
                Release(m_Keyboard.dKey);
                yield return null;
                Assert.AreNotEqual(yaw, Mirror(mirror).Yaw, "D still turns the crank");
                float released = Camera.Pitch;
                yield return Tap(m_Keyboard.eKey);
                Assert.IsFalse(Mirror(mirror).IsCranking, "E lets go");
                yield return WaitSeconds(0.5f);
                Assert.AreEqual(released, Camera.Pitch, 1e-3f, "letting go does not turn the view");
            }
        }

        [UnityTest]
        [Exhaustive] // 21 s (2026-12-03)
        public IEnumerator LookInput_CancelsTheGuide_ForGood()
        {
            yield return LoadAndSettle();
            yield return GrabAt(HStand, "M_H", "Crank_H_Island");
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(Camera.Guiding);
            Set(m_Mouse.delta, new Vector2(3f, 0f), queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.IsFalse(Camera.Guiding, "a look input stops the guide");
            Assert.IsFalse(Camera.GuideCompleted);
            float pitch = Camera.Pitch;
            Quaternion body = Motor.transform.rotation;
            yield return WaitSeconds(2f);
            Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, "not resumed (pitch)");
            Assert.Less(Quaternion.Angle(body, Motor.transform.rotation), 0.05f, "not resumed (yaw)");
            Assert.IsTrue(Mirror("M_H").IsCranking);
            Assert.AreEqual(1, Guide("M_H").GuidesStarted);
        }

        /// <summary>
        /// c5-p0 P0-2: once per mirror per save. The second grab of the same mirror (after letting go, after Reset Puzzle,
        /// after the save is read back from disk) leaves the view alone and keeps the text hint; another mirror's first
        /// grab still guides; a guide cut short by look input counts as shown; New Game clears it.
        /// </summary>
        [UnityTest]
        [Exhaustive] // 22 s (2026-12-03)
        public IEnumerator Guide_OncePerMirror_KeptAcrossResetAndReload_ClearedByNewGame()
        {
            yield return LoadAndSettle();
            string seen = MirrorCrankGuide.SeenId("Level_C5_Monument", "M_H");
            Assert.IsFalse(GameProgress.Current.HasSeen(seen));
            yield return GrabAt(HStand, "M_H", "Crank_H_Island", step: "first");
            Assert.IsTrue(Camera.Guiding, "first grab: the guide runs");
            Assert.IsTrue(GameProgress.Current.HasSeen(seen), "recorded as soon as it starts");
            // cut short by the player: still shown
            Set(m_Mouse.delta, new Vector2(3f, 0f), queueEventOnly: true);
            yield return null;
            yield return null;
            Assert.IsFalse(Camera.Guiding);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(Mirror("M_H").IsCranking);

            IEnumerator GrabAgain(string step)
            {
                yield return GrabAt(HStand, "M_H", "Crank_H_Island", step: step);
                float pitch = Camera.Pitch;
                Quaternion body = Motor.transform.rotation;
                yield return WaitSeconds(1f);
                Assert.IsFalse(Camera.Guiding, $"{step}: no guide");
                Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, $"{step}: the view stays (pitch)");
                Assert.Less(Quaternion.Angle(body, Motor.transform.rotation), 0.05f, $"{step}: the view stays (yaw)");
                Assert.AreEqual(1, Guide("M_H").GuidesStarted, $"{step}: still one guide");
                yield return Tap(m_Keyboard.eKey);
            }
            yield return GrabAgain("second grab");

            Puzzle.RequestReset();
            yield return WaitUntil(() => !Puzzle.ResetPending && Puzzle.State == PuzzleState.Playing, 3f);
            yield return GrabAgain("after Reset Puzzle");

            GameProgress.Reload(); // what a restart of the game reads back
            Assert.IsTrue(GameProgress.Current.HasSeen(seen), "kept in the save file");
            yield return GrabAgain("after reload");

            // another mirror's first grab still guides
            yield return GrabAt(NStand, "M_N", "Crank_N_S", step: "M_N first");
            Assert.IsTrue(Camera.Guiding, "M_N: its own first guide");
            yield return Tap(m_Keyboard.eKey);

            GameProgress.Current.ClearSeen(); // what LevelFlow.NewGame does
            Assert.IsFalse(GameProgress.Current.HasSeen(seen), "a new game shows it again");
        }

        [UnityTest]
        [Exhaustive] // 26 s under load (2026-12-03)
        public IEnumerator ReducedMotion_NoGuide()
        {
            yield return LoadAndSettle();
            ComfortSettings.Rotation = RotationComfort.ReducedMotion;
            Motor.Teleport(NStand, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            yield return AimAt(Crank("M_N", "Crank_N_S").transform.position);
            float pitch = Camera.Pitch;
            Quaternion body = Motor.transform.rotation;
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(Mirror("M_N").IsCranking);
            yield return WaitSeconds(1.5f);
            Assert.IsFalse(Camera.Guiding);
            Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, "no turn, no cut");
            Assert.Less(Quaternion.Angle(body, Motor.transform.rotation), 0.05f);
            Assert.AreEqual(0, Guide("M_N").GuidesStarted);
        }

        [UnityTest]
        [Exhaustive] // 26 s under load (2026-12-03)
        public IEnumerator CrankWithoutARow_IsUnchanged()
        {
            yield return LoadAndSettle();
            Assert.IsNull(MirrorCrankGuide.Find("Level_C5_Monument", "M_D", "Crank_D_Far"));
            Motor.Teleport(DFarStand, Quaternion.identity);
            yield return WaitSeconds(0.4f);
            yield return AimAt(Crank("M_D", "Crank_D_Far").transform.position);
            float pitch = Camera.Pitch;
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(Mirror("M_D").IsCranking, "Crank_D_Far grabbed");
            yield return WaitSeconds(1f);
            Assert.IsFalse(Camera.Guiding);
            Assert.AreEqual(pitch, Camera.Pitch, 1e-3f);
            Assert.AreEqual(0, Guide("M_D").GuidesStarted);
        }

        [UnityTest]
        [Exhaustive] // 21 s (2026-12-03)
        public IEnumerator Interruptions_CancelTheGuide()
        {
            yield return LoadAndSettle();
            LogAssert.ignoreFailingMessages = true; // Esc in InputTestFixture: the UI Toolkit provider's NRE (CLAUDE.md)
            var input = Motor.GetComponent<PlayerInputController>();
            foreach (string how in new[] { "interact", "esc", "focus", "reset" })
            {
                MirrorCrankGuide.Forget("Level_C5_Monument", "M_H"); // P0-2: once per mirror; each case needs a fresh one
                yield return GrabAt(HStand, "M_H", "Crank_H_Island", step: $"before '{how}'");
                yield return WaitSeconds(0.2f);
                Assert.IsTrue(Camera.Guiding, how);
                if (how == "interact") yield return Tap(m_Keyboard.eKey);
                else if (how == "esc") yield return Tap(m_Keyboard.escapeKey);
                else if (how == "focus") { input.NotifyFocusChanged(false); yield return null; yield return null; }
                else { Puzzle.RequestReset(); yield return null; yield return null; }
                Assert.IsFalse(Camera.Guiding, $"{how}: the guide stops");
                Assert.IsFalse(Mirror("M_H").IsCranking, $"{how}: let go");
                // Reset Puzzle itself puts the player back at the spawn, view level (PuzzleDirector): measure "nothing
                // turns the view back" from where the reset leaves it
                if (how == "reset") yield return WaitUntil(() => !Puzzle.ResetPending && Puzzle.State == PuzzleState.Playing, 3f);
                float pitch = Camera.Pitch;
                yield return WaitSeconds(0.5f);
                Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, $"{how}: the view stays where it stopped");
                if (how == "focus") { input.NotifyFocusChanged(true); yield return WaitSeconds(0.2f); }
                // Esc while cranking only lets go (Amendment §1.5; the crank is an open mode, so PlayerInputController does
                // not pause on it): no pause menu to close, and another Esc here would open one
                if (how == "esc") Assert.IsFalse(GamePause.IsPaused, "esc: Esc while cranking lets go, it does not pause");
                if (how == "reset") yield return WaitUntil(() => !Puzzle.ResetPending, 3f);
            }
        }

        /// <summary>Any suspension of input other than the held crank (here a cinematic hold, as the night finale and the
        /// chapter outro use) and stasis end the guide, whether or not the crank is let go.</summary>
        [UnityTest]
        [Exhaustive] // 21 s (2026-12-03)
        public IEnumerator SuspendAndStasis_CancelTheGuide()
        {
            yield return LoadAndSettle();
            var input = Motor.GetComponent<PlayerInputController>();
            yield return GrabAt(HStand, "M_H", "Crank_H_Island");
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Camera.Guiding);
            input.Hold("test_cinematic");
            yield return null;
            yield return null;
            Assert.IsFalse(Camera.Guiding, "a cinematic hold stops the guide");
            float pitch = Camera.Pitch;
            yield return WaitSeconds(0.5f);
            Assert.AreEqual(pitch, Camera.Pitch, 1e-3f, "and it does not resume");
            input.Release("test_cinematic");
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(Camera.Guiding, "still not after the hold ends");

            // stasis (a veiled traversal, a room rotation): a guide started by hand, then the body enters stasis
            Camera.BeginGuide(60f, 10f);
            yield return null;
            Assert.IsTrue(Camera.Guiding);
            Motor.EnterStasis();
            yield return null;
            yield return null;
            Assert.IsFalse(Camera.Guiding, "stasis stops the guide");
            Motor.ExitStasis();
            yield return null;
        }

        [UnityTest]
        [Exhaustive] // 29 s under load (2026-12-03)
        public IEnumerator Gamepad_StickCancels_CrankKeepsTurning()
        {
            yield return LoadAndSettle();
            var pad = InputSystem.AddDevice<Gamepad>();
            yield return GrabAt(NStand, "M_N", "Crank_N_S", viaGamepad: true, pad: pad);
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Camera.Guiding);
            Set(pad.rightStick, new Vector2(0f, 0.8f));
            yield return WaitSeconds(0.3f);
            Set(pad.rightStick, Vector2.zero);
            yield return null;
            Assert.IsFalse(Camera.Guiding, "the stick stops the guide");
            Assert.IsTrue(Mirror("M_N").IsCranking, "looking away does not let go");
            float yaw = Mirror("M_N").Yaw;
            Press(pad.dpad.right);
            yield return WaitSeconds(0.5f);
            Release(pad.dpad.right);
            yield return null;
            Assert.AreNotEqual(yaw, Mirror("M_N").Yaw, "the D-pad still turns the crank");
            Press(pad.buttonWest);
            yield return null;
            Release(pad.buttonWest);
            yield return null;
            Assert.IsFalse(Mirror("M_N").IsCranking, "X lets go");
        }
    }

    /// <summary>The guided look is generic (PlayerCamera): a seamless door traversal mid-guide ends it (Sandbox_Connect_01:
    /// holding W from the spawn crosses A_01 into C_01, see SeamlessTraversalPlayTests).</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class CameraGuideTraversalPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Connect_01";

        [UnityTest]
        public IEnumerator DoorTraversal_CancelsTheGuide()
        {
            yield return LoadAndSettle();
            DoorTraversalController traversal = Object.FindAnyObjectByType<DoorTraversalController>();
            NullSpace.Spatial.DoorFrame source = Graph.FrameOf("Socket_A_01");
            Press(m_Keyboard.wKey);
            try
            {
                yield return WaitUntil(() => Vector3.Dot(Motor.transform.position - source.Center, source.Normal) > -0.5f, 4f);
                Assert.AreEqual(0, traversal.TraversalCount, "not crossed yet");
                Camera.BeginGuide(0f, 40f);   // pitch only (stays on course), 0.83 s: still running at the plane
                yield return WaitUntil(() => traversal.TraversalCount > 0, 2f);
                Assert.AreEqual(1, traversal.TraversalCount, "crossed A_01");
                yield return null;
                Assert.IsFalse(Camera.Guiding, "the traversal ended the guide");
                Assert.IsFalse(Camera.GuideCompleted, "cancelled, not completed");
            }
            finally { Release(m_Keyboard.wKey); }
            yield return null;
        }
    }
}
