using System.Collections;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 P2 §8.0 moving platforms on <c>Sandbox_Platform_01</c> (contract §8.0.9): the four new motion invariants
    /// (standing on it does not slip; rising does not launch; descending stays grounded every step; arriving does not
    /// jitter), a box riding along, both anti-crush cases, a jump off a rising platform, ROTATE refused while a platform of
    /// the room moves, Reset / Undo / checkpoint, and the autoplay. World: room P at the origin (ledge z 4–6 top 1.6,
    /// plate (−3, 0, −1), a 0.9 m step at z −0.6…0.4, Plat_P_1 at (3, ·, 2.15) top 0.2 → 1.6 driven by the plate, Plat_P_2 at (−3, ·, 3) top 0.2 → 1.8
    /// under a beam whose bottom is 3.2), rotatable cube R west of P with Plat_R_1.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SandboxPlatformPlayTests : LevelRobotFixture
    {
        protected override string SceneName => SandboxPlatformAutoplay.Id;

        static MovingPlatform P(string id) => PlatformSystem.Find().Platform(id);
        static MovingPlatform Lift => P("Plat_P_1");
        static MovingPlatform Overhang => P("Plat_P_2");
        static MovableBody Box(string id) => Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).First(b => b.Id == id);
        static float Top(MovingPlatform p) => p.Box.bounds.max.y;
        static RoomShell RoomP => Graph.Rooms.First(r => r.RoomId == "Room_P");

        static readonly Vector3 OnLift = SandboxPlatformAutoplay.OnLift, OnOverhang = new Vector3(-3f, 0f, 3f);

        IEnumerator Begin()
        {
            yield return LoadAndSettle();
            Assert.IsNotNull(PlatformSystem.Find(), "Platforms system in the scene");
            Assert.IsNotNull(Lift);
            Assert.AreEqual(0.2f, Top(Lift), 0.005f);
            Assert.IsFalse(PlatformSystem.AnyMoving);
        }

        /// <summary>Puts Box_P_1 on the plate (the plate drives the lift up).</summary>
        static void BoxOnPlate() => Box("Box_P_1").PlaceSaved(new Vector3(-3f, 0.25f, -1f), Quaternion.identity, RoomP);

        static void BoxAway() => Box("Box_P_1").PlaceSaved(new Vector3(-3f, 0.25f, -4f), Quaternion.identity, RoomP);

        /// <summary>
        /// Samples every frame while <paramref name="p"/> moves (plus <paramref name="after"/> s): the player stays
        /// grounded, does not slip horizontally, does not rise faster than the platform, stays on its deck.
        /// </summary>
        static IEnumerator RideAndCheck(MovingPlatform p, float timeout, float after = 0.6f)
        {
            Vector3 start = Motor.FeetPosition;
            float end = RobotTime + timeout;
            int frames = 0;
            yield return WaitUntil(() => p.IsMoving, 2f);
            Assert.IsTrue(p.IsMoving, $"{p.Id} started");
            float settle = float.MaxValue;
            while (RobotTime < end && RobotTime < settle)
            {
                yield return null;
                frames++;
                if (!p.IsMoving && settle == float.MaxValue) settle = RobotTime + after;
                Assert.IsTrue(Motor.IsGrounded, $"grounded every step (frame {frames}, platform {p.Motion.Offset:F3})");
                Vector3 drift = Vector3.ProjectOnPlane(Motor.FeetPosition - start, Vector3.up);
                Assert.Less(drift.magnitude, 0.02f, $"no slip (frame {frames})");
                Assert.AreEqual(Top(p), Motor.FeetPosition.y, 0.03f, $"feet on the deck (frame {frames})");
                Assert.Less(Vector3.Dot(Motor.Velocity, Vector3.up), 0.05f, "ground contact never makes vertical speed");
            }
            Assert.IsFalse(p.IsMoving, $"{p.Id} arrived");
            Assert.Greater(frames, 20);
        }

        [UnityTest]
        public IEnumerator RideUp_NoSlip_NoLaunch_ArriveWithoutJitter()
        {
            yield return Begin();
            yield return WalkTo(OnLift, 0.2f, 10f);
            Assert.AreSame(Lift, Motor.GroundSurface, "standing on the lift");

            BoxOnPlate();
            yield return RideAndCheck(Lift, 6f);
            Assert.AreEqual(1.6f, Top(Lift), 1e-3f, "exactly on the top stop");
            Assert.AreEqual(1.6f, Motor.FeetPosition.y, 0.02f);

            // At rest on the stop: no jitter.
            float lo = float.MaxValue, hi = float.MinValue;
            float until = RobotTime + 0.8f;
            while (RobotTime < until)
            {
                yield return null;
                lo = Mathf.Min(lo, Motor.FeetPosition.y);
                hi = Mathf.Max(hi, Motor.FeetPosition.y);
                Assert.IsTrue(Motor.IsGrounded);
            }
            Assert.Less(hi - lo, 0.003f, "no jitter on the stop");
        }

        [UnityTest]
        public IEnumerator BoxRidesUpAndDown_WithoutSliding()
        {
            yield return Begin();
            MovableBody rider = Box("Box_P_1");
            rider.PlaceSaved(new Vector3(-3.4f, 0.45f, 3f), Quaternion.identity, RoomP);
            yield return WaitSeconds(0.5f);
            Assert.AreSame(Overhang, rider.GroundSurface, "the box rests on Plat_P_2");
            Vector3 start = rider.transform.position;
            Overhang.SetTarget(1);
            yield return WaitUntil(() => Overhang.IsMoving, 1f);
            yield return WaitUntil(() => !Overhang.IsMoving, 5f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(1.6f, rider.transform.position.y - start.y, 0.02f, "the box rode up");
            Assert.Less(Vector3.ProjectOnPlane(rider.transform.position - start, Vector3.up).magnitude, 0.02f, "and did not slide");
            Overhang.SetTarget(0);
            yield return WaitUntil(() => Overhang.IsMoving, 1f);
            yield return WaitUntil(() => !Overhang.IsMoving, 5f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(start.y, rider.transform.position.y, 0.02f, "and back down with it");
            Assert.IsTrue(rider.IsGrounded);
        }

        [UnityTest]
        public IEnumerator RideDown_GroundedEveryStep_ThenWalkOff_CarryEnds()
        {
            yield return Begin();
            BoxOnPlate();
            yield return WaitUntil(() => !Lift.IsMoving && Top(Lift) > 1.59f, 6f);
            Motor.Teleport(new Vector3(OnLift.x, 1.6f, OnLift.z), Quaternion.identity);
            yield return WaitSeconds(0.4f);
            Assert.AreSame(Lift, Motor.GroundSurface);

            BoxAway();
            yield return RideAndCheck(Lift, 6f);
            Assert.AreEqual(0.2f, Top(Lift), 1e-3f);

            yield return WalkTo(new Vector3(0f, 0f, -3f), 0.3f, 8f);
            Assert.IsNull(Motor.GroundSurface, "off the platform: no carrying");
            Vector3 feet = Motor.FeetPosition;
            BoxOnPlate();
            yield return WaitUntil(() => !Lift.IsMoving && Top(Lift) > 1.59f, 6f);
            Assert.Less((Motor.FeetPosition - feet).magnitude, 0.02f, "a platform moving elsewhere does not move the player");
        }

        [UnityTest]
        public IEnumerator JumpFromRisingPlatform_InheritsItsUpwardSpeed()
        {
            yield return Begin();
            yield return WalkTo(OnLift, 0.2f, 10f);
            BoxOnPlate();
            yield return WaitUntil(() => Lift.Motion.Velocity >= Lift.Motion.Speed - 1e-3f, 3f);
            Assert.AreEqual(1f, Lift.Motion.Velocity, 1e-3f, "cruising up");
            float takeoff = Motor.FeetPosition.y;
            yield return Tap(m_Keyboard.spaceKey);
            float apex = takeoff;
            float until = RobotTime + 1.5f;
            while (RobotTime < until)
            {
                yield return null;
                apex = Mathf.Max(apex, Motor.FeetPosition.y);
            }
            // Standing jump apex is 1.1 m; +1 m/s inherited → ≈ 1.63 m. Without inheritance it would be ≤ 1.1 m.
            Assert.Greater(apex - takeoff, 1.35f, "jump inherits the platform's upward speed");
            Assert.Less(apex - takeoff, 1.9f);
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            Assert.IsTrue(Motor.IsGrounded, "landed again");
        }

        [UnityTest]
        public IEnumerator AntiCrush_RiderUnderBeam_PlatformWaits_ThenResumesWhenClear()
        {
            yield return Begin();
            yield return WalkTo(OnOverhang, 0.2f, 10f);
            Assert.AreSame(Overhang, Motor.GroundSurface);
            LogAssert.Expect(LogType.Log, new System.Text.RegularExpressions.Regex(@"\[Playtest\] platform .*id=Plat_P_2 event=blocked by=rider:player"));
            Overhang.SetTarget(1);
            yield return WaitUntil(() => Overhang.IsBlocked, 4f);
            Assert.IsTrue(Overhang.IsBlocked, "waits under the beam");
            Assert.AreEqual("rider:player", Overhang.BlockedBy);
            Assert.Less(Overhang.Motion.Offset, 1.6f);
            Assert.IsTrue(Motor.IsGrounded);
            float head = Motor.FeetPosition.y + Motor.Tuning.height;
            Assert.LessOrEqual(head, 3.2f + 0.01f, "head not pushed into the beam");
            var looks = PlatformSystem.Find().Presenter as GreyboxPlatformPresenter;
            Assert.IsNotNull(looks);
            Assert.AreEqual(1, looks.BlockedCount, "blocked look");
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(Overhang.IsBlocked, "still waiting");

            yield return WalkTo(new Vector3(0f, 0f, 1f), 0.3f, 8f);
            yield return WaitUntil(() => !Overhang.IsMoving, 4f);
            Assert.IsFalse(Overhang.IsBlocked);
            Assert.AreEqual(1.8f, Top(Overhang), 1e-3f, "resumed to the top once clear");
            Assert.AreEqual(0, looks.BlockedCount);
        }

        [UnityTest]
        public IEnumerator AntiCrush_BoxUnderDescendingPlatform_WaitsUntilMoved()
        {
            yield return Begin();
            Overhang.Snap(1);
            Box("Box_P_1").PlaceSaved(new Vector3(-3f, 0.25f, 3f), Quaternion.identity, RoomP);
            yield return WaitSeconds(0.5f);
            Overhang.SetTarget(0);
            yield return WaitUntil(() => Overhang.IsBlocked, 4f);
            Assert.AreEqual("box:Box_P_1", Overhang.BlockedBy);
            Assert.GreaterOrEqual(Overhang.Box.bounds.min.y, 0.4f - 0.01f, "stopped on top of the 0.4 m box");
            BoxAway();
            yield return WaitUntil(() => !Overhang.IsMoving, 4f);
            Assert.AreEqual(0.2f, Top(Overhang), 1e-3f);
        }

        [UnityTest]
        public IEnumerator Rotate_RefusedWhilePlatformMoves_ThenTurnsWithShell()
        {
            yield return Begin();
            yield return WalkTo(new Vector3(-5f, 0f, 0f), 0.3f, 10f);
            yield return WalkThrough(new Vector3(-12f, 0f, 0f), Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_R", RoomName);
            MovingPlatform inR = P("Plat_R_1");
            inR.SetTarget(1);
            yield return null;
            Assert.IsTrue(inR.IsMoving);
            Assert.IsFalse(Rotation.RotateNow(1), "ROTATE refused");
            Assert.AreEqual(RotationRejection.PlatformMoving, Rotation.LastRejection);
            yield return WaitUntil(() => !inR.IsMoving, 4f);
            Vector3 before = inR.WorldAxis;
            Camera.SetPitch(0f);
            Assert.IsTrue(Rotation.RotateNow(1), $"accepted once stopped ({Rotation.LastRejection})");
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 5f);
            Assert.Less(Vector3.Dot(before, inR.WorldAxis), 0.1f, "the platform turned with the shell");
            Assert.AreEqual(1, inR.Motion.StopIndex, "and kept its stop");
        }

        [UnityTest]
        public IEnumerator Reset_Undo_Checkpoint_RestorePlatforms()
        {
            yield return Begin();
            // Undo: the restore point holds the target stop.
            Puzzle.PushRestorePoint("test");
            Overhang.SetTarget(1);
            yield return WaitUntil(() => !Overhang.IsMoving, 4f);
            int undos = Puzzle.UndoCount;
            Puzzle.RequestUndo();
            yield return WaitUntil(() => Puzzle.UndoCount > undos && Puzzle.State == PuzzleState.Playing, 3f);
            Assert.AreEqual(0, Overhang.Motion.StopIndex, "Undo: back on stop 0");

            // Checkpoint: capture / apply.
            Overhang.SetTarget(1);
            yield return WaitUntil(() => Overhang.IsMoving, 1f);
            Assert.IsTrue(PlatformSystem.AnyMoving, "moving = busy: no checkpoint save");
            yield return WaitUntil(() => !Overhang.IsMoving, 4f);
            var saved = PlatformSystem.Find().CaptureSaved();
            Assert.IsTrue(saved.Any(d => d.id == "Plat_P_2" && d.stop == 1));
            Overhang.Snap(0);
            PlatformSystem.Find().ApplySaved(saved);
            Assert.AreEqual(1.8f, Top(Overhang), 1e-3f, "checkpoint load puts it back on stop 1");

            // Reset: everything back to the initial stops, the plate box back home.
            BoxOnPlate();
            yield return WaitUntil(() => Lift.IsMoving, 2f);
            int resets = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(0.2f, Top(Lift), 1e-3f);
            Assert.AreEqual(0.2f, Top(Overhang), 1e-3f);
            Assert.IsFalse(PlatformSystem.AnyMoving);
        }

        // ---------------------------------------------------------------- platform review 2026-12-01 (findings 1–3)

        static RoomShell RoomR => Graph.Rooms.First(r => r.RoomId == "Room_R");
        static MovingPlatform InR => P("Plat_R_1");

        /// <summary>Into room R; the player and Box_P_1 stand on Plat_R_1 (world x −13.75…−12.25, z ±0.75) at its current stop.</summary>
        IEnumerator TwoRidersOnPlatR()
        {
            yield return WalkTo(new Vector3(-5f, 0f, 0f), 0.3f, 10f);
            yield return WalkThrough(new Vector3(-12f, 0f, 0f), Traversal.TraversalCount + 1);
            Assert.AreEqual("Room_R", RoomName);
            float top = Top(InR);
            Motor.Teleport(new Vector3(-12.62f, top + 0.01f, 0.35f), Quaternion.identity);
            Box("Box_P_1").PlaceSaved(new Vector3(-13.4f, top + 0.21f, -0.4f), Quaternion.identity, RoomR);
            yield return WaitSeconds(0.5f);
            Assert.AreSame(InR, Motor.GroundSurface, "player on Plat_R_1");
            Assert.AreSame(InR, Box("Box_P_1").GroundSurface, "box on Plat_R_1");
        }

        /// <summary>
        /// Finding 1: a restore point taken halfway, Undo after the platform arrived. The platform comes back to the
        /// offset of the point (not its target stop) and goes on, so both riders are where they were relative to it.
        /// </summary>
        IEnumerator UndoHalfway(int from, int to)
        {
            yield return Begin();
            InR.Snap(from);
            yield return TwoRidersOnPlatR();
            MovableBody box = Box("Box_P_1");
            InR.SetTarget(to);
            float mid = 0.5f * (InR.Motion.StopOffset(0) + InR.Motion.StopOffset(1));
            yield return WaitUntil(() => to > from ? InR.Motion.Offset > mid : InR.Motion.Offset < mid, 3f);
            float half = InR.Motion.Offset;
            Puzzle.PushRestorePoint("test");
            Vector3 deck = InR.transform.position;
            Vector3 playerRel = Motor.transform.position - deck, boxRel = box.transform.position - deck;
            yield return WaitUntil(() => !InR.IsMoving, 4f);
            Assert.AreEqual(to, InR.Motion.StopIndex);

            float atUndo = float.NaN;
            Vector3 playerAt = default, boxAt = default;
            System.Action seen = () =>
            {
                atUndo = InR.Motion.Offset;
                playerAt = Motor.transform.position - InR.transform.position;
                boxAt = box.transform.position - InR.transform.position;
            };
            Puzzle.Undone += seen;
            try
            {
                int undos = Puzzle.UndoCount;
                Puzzle.RequestUndo();
                yield return WaitUntil(() => Puzzle.UndoCount > undos, 3f);
            }
            finally { Puzzle.Undone -= seen; }
            Assert.AreEqual(half, atUndo, 1e-3f, "Undo: the platform is where it was at the point, not on its target stop");
            Assert.Less((playerAt - playerRel).magnitude, 0.02f, $"player where it was on the deck ({playerAt} vs {playerRel})");
            Assert.Less((boxAt - boxRel).magnitude, 0.02f, $"box where it was on the deck ({boxAt} vs {boxRel})");

            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && !InR.IsMoving, 5f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(to, InR.Motion.StopIndex, "goes on to the stop it was heading for");
            deck = InR.transform.position;
            Assert.Less((Motor.transform.position - deck - playerRel).magnitude, 0.03f, "player rode it to the stop");
            Assert.Less((box.transform.position - deck - boxRel).magnitude, 0.03f, "box rode it to the stop");
            Assert.IsTrue(Motor.IsGrounded && box.IsGrounded);
            Assert.AreSame(InR, Motor.GroundSurface);
            Assert.AreSame(InR, box.GroundSurface);
        }

        [UnityTest]
        public IEnumerator Undo_HalfwayUp_RestoresPlatformAndBothRidersTogether() => UndoHalfway(0, 1);

        [UnityTest]
        public IEnumerator Undo_HalfwayDown_RestoresPlatformAndBothRidersTogether() => UndoHalfway(1, 0);

        /// <summary>A test platform (not in the level): 0.10 m thick along +X, 1 m square, 0.05 m over the floor at z −2.7.</summary>
        static MovingPlatform MakeThinPlatform(float speed)
        {
            var go = new GameObject("Plat_Test");
            go.SetActive(false);
            go.AddComponent<BoxCollider>().size = new Vector3(0.1f, 1f, 1f);
            go.AddComponent<Rigidbody>();
            var p = go.AddComponent<MovingPlatform>();
            p.Configure("Plat_Test", "Room_P", new Vector3(-5f, 0.55f, -2.7f), Vector3.right, new[] { 0f, 6f }, 0, speed, null);
            go.SetActive(true);
            p.enabled = false; // stepped by hand only
            return p;
        }

        /// <summary>A 0.20 m box (not in the level) standing on the floor at x, z −2.7.</summary>
        static MovableBody MakeThinBox(float x)
        {
            var go = new GameObject("Box_Test");
            go.SetActive(false);
            go.AddComponent<BoxCollider>().size = Vector3.one * 0.2f;
            go.AddComponent<Rigidbody>();
            var body = go.AddComponent<MovableBody>();
            body.Configure("Box_Test", 0.2f, Graph);
            go.transform.position = new Vector3(x, 0.1005f, -2.7f);
            go.SetActive(true);
            Physics.SyncTransforms();
            return body;
        }

        /// <summary>
        /// Finding 2: at 4 m/s a 0.1 s frame moves the 0.10 m platform 0.40 m; a 0.20 m box 0.01 m ahead is inside its
        /// path, though neither the start nor the end overlaps it. <paramref name="forward"/> = toward +X (else −X).
        /// </summary>
        IEnumerator LongFrame(bool forward, float dt)
        {
            yield return Begin();
            BoxAway();
            Motor.Teleport(new Vector3(0f, 0f, -5.2f), Quaternion.identity);
            MovingPlatform p = MakeThinPlatform(4f);
            MovableBody box = null;
            try
            {
                if (!forward) p.Snap(1);
                p.SetTarget(forward ? 1 : 0);
                for (int i = 0; i < 24; i++) p.Step(1f / 60f);
                Assert.AreEqual(forward ? 4f : -4f, p.Motion.Velocity, 1e-3f, "at cruise speed");
                float front = p.transform.position.x + (forward ? 0.05f : -0.05f);
                box = MakeThinBox(front + (forward ? 0.11f : -0.11f));
                yield return null;
                Vector3 travel = p.Travel;
                float offset = p.Motion.Offset;
                for (float t = 0f; t < 0.1f - 1e-5f; t += dt) p.Step(dt);
                Assert.AreEqual("box:Box_Test", p.BlockedBy, $"waits for the box in its path (dt {dt})");
                Assert.IsTrue(p.IsBlocked);
                float stopAt = Mathf.Abs(p.Motion.Offset - offset);
                Assert.Less(stopAt, 0.011f + 1e-4f, "never past the box's near face");
                Assert.Less(Mathf.Abs(Vector3.Dot(p.Travel - travel, Vector3.right) - (p.Motion.Offset - offset)), 1e-4f, "Travel = what it moved");
                if (dt >= 0.1f) Assert.AreEqual(offset, p.Motion.Offset, 1e-6f, "one long frame: no motion at all");

                box.transform.position += new Vector3(0f, 0f, 3f); // out of the way
                Physics.SyncTransforms();
                p.Step(1f / 60f);
                p.Step(1f / 60f);
                Assert.IsNull(p.BlockedBy, "goes on once clear");
                Assert.AreNotEqual(offset, p.Motion.Offset);
            }
            finally
            {
                Object.Destroy(p.gameObject);
                if (box != null) Object.Destroy(box.gameObject);
            }
        }

        [UnityTest] public IEnumerator AntiCrush_LongFrame_Forward_SweepsThePath() => LongFrame(true, 0.1f);
        [UnityTest] public IEnumerator AntiCrush_LongFrame_Backward_SweepsThePath() => LongFrame(false, 0.1f);
        [UnityTest] public IEnumerator AntiCrush_60fps_Forward_Control() => LongFrame(true, 1f / 60f);
        [UnityTest] public IEnumerator AntiCrush_60fps_Backward_Control() => LongFrame(false, 1f / 60f);

        /// <summary>Finding 3a: pausing (zero-length steps) keeps the wait as it is; resuming does not count or announce it again.</summary>
        [UnityTest]
        public IEnumerator Blocked_ThenPaused_KeepsTheWait_NoSecondBlock()
        {
            yield return Begin();
            Overhang.Snap(1);
            Box("Box_P_1").PlaceSaved(new Vector3(-3f, 0.25f, 3f), Quaternion.identity, RoomP);
            yield return WaitSeconds(0.5f);
            Overhang.SetTarget(0);
            yield return WaitUntil(() => Overhang.IsBlocked, 4f);
            // It inches on for a few frames (each fresh eased step may still fit the gap: blocked / resume / blocked);
            // pause only once the wait has settled.
            int settled = -1;
            float quiet = RobotTime + 0.5f, until = RobotTime + 4f;
            while (RobotTime < until && RobotTime < quiet)
            {
                if (Overhang.BlockCount != settled) { settled = Overhang.BlockCount; quiet = RobotTime + 0.5f; }
                yield return null;
            }
            Assert.IsTrue(Overhang.IsBlocked);
            Assert.AreEqual("box:Box_P_1", Overhang.BlockedBy);
            int count = Overhang.BlockCount, changes = 0;
            float offset = Overhang.Motion.Offset;
            System.Action<MovingPlatform, bool> changed = (_, __) => changes++;
            Overhang.BlockedChanged += changed;
            try
            {
                Time.timeScale = 0f;
                for (int i = 0; i < 6; i++)
                {
                    yield return null;
                    Assert.IsTrue(Overhang.IsBlocked, "paused: still waiting");
                    Assert.AreEqual("box:Box_P_1", Overhang.BlockedBy);
                }
                Time.timeScale = 1f;
                for (int i = 0; i < 10; i++) yield return null;
            }
            finally
            {
                Time.timeScale = 1f;
                Overhang.BlockedChanged -= changed;
            }
            Assert.AreEqual(count, Overhang.BlockCount, "the same wait is not counted again");
            Assert.AreEqual(0, changes, "nor announced again");
            Assert.AreEqual(offset, Overhang.Motion.Offset, 1e-6f);
            Assert.AreEqual("box:Box_P_1", Overhang.BlockedBy);
        }

        /// <summary>Finding 3b: blocked on its very first step, then sent back to the stop it stands on: no wait is left behind.</summary>
        [UnityTest]
        public IEnumerator BlockedAtTheStart_RetargetToThatStop_ClearsTheWait()
        {
            yield return Begin();
            BoxAway();
            Motor.Teleport(new Vector3(0f, 0f, -5.2f), Quaternion.identity);
            // 4 m/s: the first eased step is 4.4 mm, more than the 1 mm gap plus the 2 mm check tolerance.
            MovingPlatform p = MakeThinPlatform(4f);
            MovableBody box = null;
            try
            {
                box = MakeThinBox(p.transform.position.x + 0.05f + 0.101f);
                yield return null;
                p.SetTarget(1);
                p.Step(1f / 60f);
                Assert.AreEqual("box:Box_Test", p.BlockedBy, "blocked at once");
                Assert.AreEqual(0f, p.Motion.Offset);
                bool? last = null;
                p.BlockedChanged += (_, blocked) => last = blocked;
                p.SetTarget(0);
                Assert.IsFalse(p.IsBlocked, "back on its stop: not waiting");
                Assert.IsNull(p.BlockedBy);
                Assert.AreEqual(false, last, "the look is told to stop waiting");
                int count = p.BlockCount;
                for (int i = 0; i < 5; i++) p.Step(1f / 60f);
                Assert.AreEqual(0f, p.Motion.Offset, "no late motion");
                Assert.IsFalse(p.IsMoving);
                Assert.AreEqual(count, p.BlockCount);
            }
            finally
            {
                Object.Destroy(p.gameObject);
                if (box != null) Object.Destroy(box.gameObject);
            }
        }

        [UnityTest]
        public IEnumerator Autoplay_MainSolution_Passes()
        {
            yield return LoadAndSettle();
            AutoplayRunner run = LevelAutoplays.Create(SandboxPlatformAutoplay.Id);
            Assert.IsNotNull(run);
            yield return WaitUntil(() => run.Passed.HasValue, 90f);
            Assert.IsTrue(run.Passed == true, run.FailReason);
        }
    }
}
