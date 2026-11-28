using System.Collections;
using System.Globalization;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch5_Mirror_Continuous_Amendment §4 on <c>Sandbox_Shadow_02</c> (the Sandbox_Shadow_01 hall, mirror M_1 with
    /// yawRange [−45, 45], initialYaw −40). Solver windows: [−45, −24.75] island ↔ far bank, [−24.5, 13.75] nothing,
    /// [14, 45] near bank ↔ island (the window edges themselves are cross-validated in ShadowBridgeCrossValidationTests).
    /// Real input: E grabs the crank, A / D turn it at 15°/s, E lets go.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ContinuousMirrorPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Shadow_02";

        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        static MirrorSystem System => MirrorSystem.Find();
        static MirrorController Mirror => System.Mirror("M_1");
        static ShadowSurface Surface => System.Surface("S_Chasm");
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
        static Vector3 W(float x, float z) => new Vector3(x, 12f, z);
        static MirrorCrank Crank(string id) => Object.FindObjectsByType<MirrorCrank>(FindObjectsSortMode.None).First(c => c.Id == id);

        static readonly Vector3 NearCrankStand = W(3f, -11.3f);
        static readonly Vector3 MidBridge1 = W(0.83f, -3.5f);   // near bank -> island (window [14, 45])
        static readonly Vector3 MidBridge2 = W(-0.4f, 5.6f);    // island -> far bank (window [-45, -24.75])
        const float NearIslandYaw = 29.5f;                        // middle of [14, 45]
        const float FarBankYaw = -35f;                            // middle of [-45, -24.75]

        IEnumerator Grab(string crank)
        {
            yield return AimAt(Crank(crank).transform.position);
            Assert.AreSame(Crank(crank), Motor.GetComponent<InteractionController>().CurrentTarget, $"crosshair on {crank}");
            Assert.AreEqual("GRIP THE MIRROR", Crank(crank).Verb);
            yield return null;
            Assert.AreNotEqual(UiText.Get("hint.mirrorCrank", "E"), Hud.TutorialText, "at the crank only its own prompt shows");
            yield return Tap(m_Keyboard.eKey);
        }

        /// <summary>Holds D (or A) until the mirror passes <paramref name="yaw"/>, then lets go of the key (not the crank).</summary>
        IEnumerator HoldTo(float yaw, float timeout = 8f)
        {
            bool up = yaw > Mirror.Yaw;
            var key = up ? m_Keyboard.dKey : m_Keyboard.aKey;
            Press(key);
            yield return WaitUntil(() => up ? Mirror.Yaw >= yaw : Mirror.Yaw <= yaw, timeout);
            Release(key);
            yield return null;
            Assert.IsTrue(up ? Mirror.Yaw >= yaw : Mirror.Yaw <= yaw, $"the crank reached {yaw} (at {Mirror.Yaw})");
        }

        IEnumerator TurnTo(string crank, float yaw)
        {
            int turns = Mirror.TurnCount;
            yield return Grab(crank);
            Assert.IsTrue(Mirror.IsCranking, $"{crank} grabbed");
            yield return HoldTo(yaw);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(Mirror.IsCranking, "E lets go");
            Assert.AreEqual(turns + 1, Mirror.TurnCount);
            Camera.SetPitch(0f);
        }

        [UnityTest]
        public IEnumerator HoldTurnsLive_FloorFollowsOnRelease_LogLine()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(-40f, Mirror.Yaw, 1e-4f);
            Assert.AreEqual(-40f, Surface.Yaw, 1e-4f);
            Assert.IsTrue(Surface.IsSolidAt(MidBridge2), "initial -40: P2's shadow spans island -> far bank");
            Assert.IsFalse(Surface.IsSolidAt(MidBridge1));
            StuckWorld world = Object.FindAnyObjectByType<StuckDetector>().BuildWorld();
            Assert.IsTrue(world.Sockets["Socket_H_01"].Departable, "the union over the range reaches the far-bank door");

            yield return WalkTo(NearCrankStand);
            yield return Grab("Crank_Near");
            Assert.IsTrue(Mirror.IsCranking);
            Assert.AreEqual(PlayerInputController.CrankReason, Input.BlockReason, "holding the crank suspends walking");
            yield return null;
            Assert.AreEqual(UiText.Get("mirror.crank", Input.StrafeLabel, Input.BindingLabel("Interact")), Hud.ModeHintText);
            StringAssert.StartsWith("[A/D]", Hud.ModeHintText, "only the left / right keys");
            Assert.AreEqual("", Hud.TutorialText, "no first-use hint while the crank is held");
            Vector3 feet = Motor.FeetPosition;
            int recomputes = Surface.RecomputeCount, redraws = Surface.MaskRedrawCount, colliders = Surface.ColliderCount;

            Press(m_Keyboard.dKey);
            yield return WaitSeconds(1f);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "D turns the mirror, it does not strafe");
            Assert.Greater(System.CrankAudio.AudibleSeconds, 0.5f, "the crank sound plays while the mirror moves");
            float live = Mirror.Yaw;
            Assert.AreEqual(-40f + MirrorController.DefaultTurnSpeed * 1f, live, 2.5f, "about 15 degrees a second");
            Assert.Greater(Surface.MaskRedrawCount, redraws + 3, "the shadow mask follows the turn live");
            Assert.AreEqual(live, Surface.ShownYaw, 0.3f);
            Assert.AreEqual(-40f, Mirror.CommittedYaw, 1e-4f, "nothing committed while the crank is held");
            Assert.AreEqual(-40f, Surface.Yaw, 1e-4f, "the floor colliders still stand for the initial yaw");
            Assert.AreEqual(recomputes, Surface.RecomputeCount, "no collider rebuild while turning");
            Assert.AreEqual(colliders, Surface.ColliderCount);
            Assert.IsTrue(Surface.IsSolidAt(MidBridge2), "the old bridge still carries until the crank is let go");

            yield return WaitUntil(() => Mirror.Yaw >= NearIslandYaw, 6f);
            Release(m_Keyboard.dKey);
            yield return null;
            float final = Mirror.Yaw;
            Assert.AreEqual((Motor.FeetPosition - feet).magnitude, 0f, 0.05f, "the player stayed put");
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(Mirror.IsCranking);
            Assert.AreEqual("", Input.BlockReason, "walking again");
            Assert.AreEqual(final, Mirror.CommittedYaw, 1e-4f);
            Assert.AreEqual(final, Surface.Yaw, 1e-4f, "released: the floor is rebuilt at the final yaw");
            Assert.Greater(Surface.RecomputeCount, recomputes);
            Assert.IsTrue(Surface.IsSolidAt(MidBridge1), "[14, 45]: P1's shadow spans the chasm to the island");
            Assert.IsFalse(Surface.IsSolidAt(MidBridge2));
            Assert.IsTrue(HitsFloor(MidBridge1), "a real collider under the new bridge");
            Assert.IsFalse(HitsFloor(MidBridge2), "and none under the old one");
            Assert.AreEqual(1, Mirror.TurnCount, "grab -> turn -> release = one turn");
            Assert.AreEqual(1, System.CrankAudio.ReleaseClunks, "and settles with a clunk");
            Assert.AreEqual(1, Puzzle.Moves, "one counted move");
            StringAssert.Contains($"mirror level=Sandbox_Shadow_02 id=M_1 yaw=-40.0→{final.ToString("0.0", CultureInfo.InvariantCulture)} ok",
                Log.LastLine);

            // Grab and let go without turning: no turn, no log line, no move.
            string last = Log.LastLine;
            yield return Grab("Crank_Near");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(1, Mirror.TurnCount);
            Assert.AreEqual(last, Log.LastLine);
            yield return AssertCanMove();
        }

        [UnityTest]
        public IEnumerator Crank_StopsAtTheRangeLimits()
        {
            yield return LoadAndSettle();
            yield return WalkTo(NearCrankStand);
            yield return Grab("Crank_Near");
            Press(m_Keyboard.aKey);
            yield return WaitSeconds(0.8f);
            Assert.AreEqual(-45f, Mirror.Yaw, 1e-4f, "stops at yawRange min");
            Assert.IsTrue(Mirror.AtLimit, "pushing against the stop");
            Assert.AreEqual(1, System.CrankAudio.StopKnocks, "one knock at the stop");
            Release(m_Keyboard.aKey);
            yield return null;
            yield return null;
            Assert.IsFalse(Mirror.AtLimit);

            Mirror.TurnSpeed = 150f; // the far stop is 90 degrees away; the limit, not the speed, is under test
            Press(m_Keyboard.dKey);
            yield return WaitSeconds(1f);
            Assert.AreEqual(45f, Mirror.Yaw, 1e-4f, "stops at yawRange max");
            Assert.IsTrue(Mirror.AtLimit);
            Release(m_Keyboard.dKey);
            Mirror.TurnSpeed = MirrorController.DefaultTurnSpeed;
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual(45f, Mirror.CommittedYaw, 1e-4f);
            Assert.AreEqual(45f, Surface.Yaw, 1e-4f);
        }

        [UnityTest]
        public IEnumerator Grab_IsRefusedOnTheBridge()
        {
            yield return LoadAndSettle();
            yield return WalkTo(NearCrankStand);
            yield return TurnTo("Crank_Near", NearIslandYaw);
            float yaw = Mirror.Yaw;
            yield return WalkTo(W(-1.1f, -6.7f));
            yield return WalkTo(MidBridge1);
            Assert.AreEqual(0, System.FallCount, "walked the new shadow");

            Vector3 near = MidBridge1; // the bridge spot nearest the island crank (still over the chasm, still shadow)
            for (float t = 0f; t <= 1f; t += 0.05f)
            {
                Vector3 p = Vector3.Lerp(MidBridge1, W(2.6f, -0.5f), t);
                if (p.z < -1.45f && Surface.IsSolidAt(p) && Surface.Model.IsOverChasm(p)) near = p;
            }
            yield return WalkTo(near, 0.2f);
            Assert.IsTrue(Mirror.PlayerOnBridge());
            yield return Grab("Crank_Island");
            Assert.IsFalse(Mirror.IsCranking, "no grab while standing on the shadow");
            Assert.AreEqual(1, Mirror.RefusedCount);
            Assert.AreEqual("", Input.BlockReason, "a refused grab does not suspend walking");
            Assert.AreEqual(yaw, Mirror.Yaw, 1e-4f);
            StringAssert.Contains($"mirror level=Sandbox_Shadow_02 id=M_1 yaw={yaw.ToString("0.0", CultureInfo.InvariantCulture)} rejected reason=on_bridge",
                Log.LastLine);
            yield return WaitUntil(() => Crank("Crank_Island").ShowingRed, 0.5f);
            StringAssert.Contains("stand on the shadow", Hud.ToastText);

            // Off the bridge onto the island: the far-bank window, then out.
            yield return WalkTo(W(2.6f, -0.4f));
            yield return WalkTo(W(2.1f, -0.3f), 0.25f);
            yield return TurnTo("Crank_Island", FarBankYaw);
            Assert.IsTrue(Surface.IsSolidAt(MidBridge2));
            yield return WalkTo(W(2.0f, 2.6f));
            yield return WalkTo(MidBridge2);
            yield return WalkTo(W(-2.9f, 8.8f));
            yield return WalkTo(W(-6f, 13f));
            yield return WalkThrough(W(-6f, 17f), 1);
            yield return WalkOntoGoal();
            Assert.AreEqual(0, System.FallCount);
            Assert.AreEqual(2, Mirror.TurnCount);
        }

        [UnityTest]
        public IEnumerator UndoAndReset_RestoreTheYaw()
        {
            yield return LoadAndSettle();
            int colliders = Surface.ColliderCount;
            yield return WalkTo(NearCrankStand);
            yield return TurnTo("Crank_Near", -10f);
            float first = Mirror.CommittedYaw;
            yield return TurnTo("Crank_Near", NearIslandYaw);

            int undo = Puzzle.UndoCount;
            yield return Tap(m_Keyboard.zKey);
            yield return WaitUntil(() => Puzzle.UndoCount > undo && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(first, Mirror.CommittedYaw, 1e-3f, "one undo = back to where the last turn started");
            Assert.AreEqual(first, Surface.Yaw, 1e-3f);
            Assert.IsFalse(Surface.IsSolidAt(MidBridge1));

            yield return Grab("Crank_Near");
            Press(m_Keyboard.dKey);
            yield return WaitSeconds(0.5f);
            Release(m_Keyboard.dKey);
            Assert.IsTrue(Mirror.IsCranking);
            yield return ResetByKey();
            Assert.IsFalse(Mirror.IsCranking, "Reset lets go of the crank");
            Assert.AreEqual("", Input.BlockReason);
            Assert.AreEqual(-40f, Mirror.Yaw, 1e-4f, "Reset: initial yaw");
            Assert.AreEqual(-40f, Mirror.CommittedYaw, 1e-4f);
            Assert.AreEqual(-40f, Surface.Yaw, 1e-4f);
            Assert.AreEqual(-40f, Surface.ShownYaw, 1e-4f, "the mask is back too");
            Assert.AreEqual(colliders, Surface.ColliderCount, "the initial floor is back");
            Assert.IsTrue(Surface.IsSolidAt(MidBridge2));
        }

        [UnityTest]
        public IEnumerator Esc_AndFocusLoss_LetGoAndCommit()
        {
            yield return LoadAndSettle();
            yield return WalkTo(NearCrankStand);
            yield return Grab("Crank_Near");
            Press(m_Keyboard.dKey);
            yield return WaitSeconds(0.5f);
            Release(m_Keyboard.dKey);
            float yaw = Mirror.Yaw;
            Assert.Greater(yaw, -40f + 3f);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(GamePause.IsPaused, "the first Esc lets go of the crank instead of pausing");
            Assert.IsFalse(Mirror.IsCranking);
            Assert.AreEqual(yaw, Mirror.CommittedYaw, 1e-4f, "letting go commits what was turned");
            Assert.AreEqual(1, Mirror.TurnCount);
            Assert.AreEqual("", Input.BlockReason);

            // Input hygiene: losing focus while cranking lets go too (any other suspend reason releases the grab).
            yield return Grab("Crank_Near");
            Press(m_Keyboard.dKey);
            yield return WaitSeconds(0.4f);
            ScheduleFocusChangedEvent(false);
            Input.NotifyFocusChanged(false);
            yield return null;
            yield return null;
            Assert.IsFalse(Mirror.IsCranking, "focus lost: the crank is let go");
            Assert.AreNotEqual(PlayerInputController.CrankReason, Input.BlockReason);
            Assert.AreEqual(2, Mirror.TurnCount);
            float held = Mirror.Yaw;
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(held, Mirror.Yaw, 1e-4f, "a key held across the focus loss turns nothing");
            Release(m_Keyboard.dKey);
            ScheduleFocusChangedEvent(true);
            Input.NotifyFocusChanged(true);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual("", Input.BlockReason);
            yield return AssertCanMove();
        }

        static bool HitsFloor(Vector3 point)
        {
            foreach (RaycastHit hit in Physics.RaycastAll(point + Vector3.up * 2f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore))
                if (hit.collider.transform.IsChildOf(Surface.transform)) return true;
            return false;
        }
    }
}
