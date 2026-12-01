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
