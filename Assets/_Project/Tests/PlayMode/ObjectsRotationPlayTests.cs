using System.Collections;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>SYS-12 and Levels_v0.2 §4.8–4.9 in the generated objects sandbox.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ObjectsRotationPlayTests : LevelRobotFixture
    {
        const string PoweredDoor = "Socket_R_02";
        static readonly Vector3 InitialBox = new Vector3(-2.5f, 0.5f, 16f);
        // These are world coordinates: the room-local (1.5, -2) target is at world z = 14 - 2.
        static readonly Vector3 TrayTarget = new Vector3(1.5f, 0.5f, 12f);
        protected override string SceneName => "Sandbox_Objects_01";
        static MovableBody Box => GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
        static RoomShell RoomR => Graph.RoomOf(PoweredDoor);
        static PressurePlate Plate => RoomR.transform.Find("InteractionPoints/Plate_R_01").GetComponent<PressurePlate>();

        static void AssertPower(bool powered)
        {
            Assert.AreEqual(powered, Plate.IsPressed, "plate state");
            Assert.AreEqual(powered, G.IsPowered(PoweredDoor), "R_02 power");
            Assert.AreEqual(powered, G.IsTraversable(PoweredDoor), "R_02 traversability");
            Assert.AreEqual(!powered, Graph.IsMembraneSolid(PoweredDoor), "R_02 membrane");
        }

        static void AssertBoxPose(Vector3 position, Quaternion rotation)
        {
            // After ExitStasis the box re-probes the ground and may settle within one skin width (0.01 m).
            Assert.Less(Vector3.Distance(position, Box.transform.position), 0.01f, "box world position held");
            Assert.Less(Quaternion.Angle(rotation, Box.transform.rotation), 0.01f, "box world orientation held");
        }

        static void PlaceBox(Vector3 center)
        {
            Box.EnterStasis();
            Box.transform.position = center;
            Box.ExitStasis();
            Physics.SyncTransforms();
        }

        static IEnumerator PlacePlayer(Vector3 feet)
        {
            Motor.Teleport(feet, Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Motor.IsGrounded, $"grounded at {Motor.FeetPosition}");
        }

        IEnumerator ResetAndAssertInitial()
        {
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(before + 1, Puzzle.ResetCount, "RequestReset applied exactly once");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            Assert.AreEqual(Quaternion.identity, RoomR.transform.rotation);
            Assert.AreEqual(new Vector3(0f, 0f, 14f), RoomR.transform.position);
            Assert.Less(Vector3.Distance(InitialBox, Box.transform.position), PosTolerance);
            Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
            Assert.IsTrue(Box.IsGrounded);
            Assert.IsFalse(Box.InStasis);
            Assert.IsFalse(Box.Visuals.IsPhased);
            Assert.IsNull(RoomR.ActiveTransaction);
            AssertPower(false);
            Assert.AreEqual("Socket_X_01", G.PartnerOf(PoweredDoor));
            Assert.AreEqual("Room_E", RoomName);
            AssertAtSpawn(new Vector3(0f, 0f, -2f), Vector3.forward);
        }

        IEnumerator EnterRByInput()
        {
            yield return LoadAndSettle();
            AssertPower(false);
            Assert.Less(Vector3.Distance(InitialBox, Box.transform.position), PosTolerance);
            yield return WalkThrough(new Vector3(0f, 0f, 12f), 1);
            yield return WalkTo(new Vector3(0f, 0f, 12f), 0.1f);
            Assert.AreEqual("Room_R", RoomName);
        }

        // As in ObjectsPlayTests.PushEast, W goes through PlayerInputController and the motor's collision push hook.
        // Stop slightly short: the motor's designed deceleration can push the box another ~0.05 m after release.
        IEnumerator PushTo(Vector3 axis, Vector3 target)
        {
            Vector3 start = Box.transform.position;
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + axis);
            Press(m_Keyboard.wKey);
            float end = Time.realtimeSinceStartup + 6f;
            while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && Time.realtimeSinceStartup < end)
            {
                Assert.IsTrue(Box.IsGrounded, "box stays on the current world floor while pushing");
                yield return null;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            Assert.Less(Mathf.Abs(Vector3.Dot(target - Box.transform.position, axis)), 0.12f,
                $"push reached {target:F3}; box={Box.transform.position:F3}, player={Motor.FeetPosition:F3}");
            Assert.Less(Vector3.ProjectOnPlane(Box.transform.position - start, axis).magnitude, 0.03f,
                "push stays on one axis and does not climb");
        }

        IEnumerator PushSouthByInput()
        {
            // Stay west of the open R_01 floor hatch at -90 (x in +/-1.1), and east of the box.
            yield return WalkTo(new Vector3(-1.5f, 0f, 12f), 0.08f);
            yield return WalkTo(new Vector3(-1.5f, 0f, 16.95f), 0.08f);
            yield return WalkTo(new Vector3(-2.5f, 0f, 16.95f), 0.08f);
            yield return PushTo(Vector3.back, new Vector3(-2.5f, 0.5f, 12f));
        }

        IEnumerator ApproachWestFaceByInput()
        {
            yield return WalkTo(new Vector3(-3.45f, 0f, 12.95f), 0.08f);
            yield return WalkTo(new Vector3(-3.45f, 0f, Box.transform.position.z), 0.08f);
        }

        IEnumerator AlignBoxByInput()
        {
            yield return PushSouthByInput();
            yield return ApproachWestFaceByInput();
            yield return PushTo(Vector3.right, TrayTarget);
            Assert.AreEqual(1.5f, Box.transform.position.x, 0.12f);
            Assert.AreEqual(12f, Box.transform.position.z, 0.12f);
            Assert.AreEqual(0.5f, Box.transform.position.y, PosTolerance);
            Assert.AreEqual(Vector3.down, RoomR.CellGravity, "turning the shell preserves the world floor plane");
            // Leave the future tray rim clear for the player capsule as well as for the box.
            yield return WalkTo(new Vector3(-1.5f, 0f, 12f), 0.1f);
        }

        IEnumerator FinishThroughPoweredDoor()
        {
            yield return WaitUntil(() => Box.IsGrounded && Plate.IsPressed, 2f);
            Assert.AreEqual(1, RoomR.QuarterTurns);
            AssertPower(true);
            yield return WalkTo(new Vector3(0f, 0f, 15f), 0.15f);
            string source = null, target = null;
            Traversal.Traversed += (a, b, _) => { source = a; target = b; };
            yield return WalkThrough(new Vector3(0f, 0f, 20f), 2);
            Assert.AreEqual("Socket_R_02", source);
            Assert.AreEqual("Socket_X_01", target);
            Assert.AreEqual("Room_X", RoomName);
            yield return WalkOntoGoal();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, 3f);
            Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            Assert.AreEqual(1, Puzzle.CompletionCount);
            Assert.AreEqual(3, Puzzle.Rotations);
            Assert.AreEqual(2, Puzzle.Traversals);
        }

        [UnityTest]
        public IEnumerator Trap2_MisalignedBox_RejectsPlus90_FlashesAndToasts_ThenReset()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(new Vector3(0.8f, 0.5f, 12f)); // intersects the future tray's west rim
            yield return WaitSeconds(0.2f);
            Vector3 boxPosition = Box.transform.position, shellPosition = RoomR.transform.position;
            Quaternion boxRotation = Box.transform.rotation, shellRotation = RoomR.transform.rotation;
            int completed = Rotation.CompletedRotations;
            var rejected = RoomRotationTransaction.Begin(RoomR, RotationAxis.X, +1);
            Assert.AreEqual(RotationTransactionState.Rejected, rejected.State);
            Assert.AreEqual(RotationRejection.ObjectBlocked, rejected.Rejection);
            Assert.AreSame(Box, rejected.BlockingPassenger);
            int events = 0;
            Rotation.Rejected += reason => { Assert.AreEqual(RotationRejection.ObjectBlocked, reason); events++; };
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(-1, Rotation.Direction);
            Assert.AreEqual(5, Rotation.Preview.FixtureOutlineCount, "only the feasible -90 direction is drawn");
            yield return Tap(m_Keyboard.dKey); // selecting +90 must report its actual ObjectBlocked reason
            Assert.AreEqual(1, events);
            Assert.AreEqual(RotationRejection.ObjectBlocked, Rotation.LastRejection);
            Assert.AreSame(Box, Rotation.LastBlocker);
            Assert.IsTrue(Box.Visuals.IsFlashing);
            Assert.AreEqual("BOX IN THE WAY", HUDController.RejectionText(RotationRejection.ObjectBlocked));
            Assert.AreEqual("BOX IN THE WAY", Hud.ToastText);
            Assert.AreEqual(completed, Rotation.CompletedRotations);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            Assert.AreEqual(shellPosition, RoomR.transform.position);
            Assert.AreEqual(shellRotation, RoomR.transform.rotation);
            AssertBoxPose(boxPosition, boxRotation);
            Assert.IsFalse(Box.InStasis);
            Assert.IsNull(RoomR.ActiveTransaction);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator AlignedBox_AnimationHoldsWorldPoseAndPhase_CommitReleasesAndLands()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(TrayTarget);
            yield return WaitSeconds(0.2f);
            Vector3 position = Box.transform.position;
            Quaternion orientation = Box.transform.rotation;
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            var transaction = RoomR.ActiveTransaction;
            Assert.IsNotNull(transaction);
            CollectionAssert.Contains(transaction.Passengers, Box);
            int samples = 0;
            float biggestAngle = 0f, end = Time.realtimeSinceStartup + 3f;
            while (Rotation.Mode == RotateMode.Rotating && Time.realtimeSinceStartup < end)
            {
                Assert.IsTrue(Box.InStasis);
                Assert.IsTrue(Box.Visuals.IsPhased);
                Assert.IsTrue(Box.Visuals.IsTinted);
                AssertBoxPose(position, orientation);
                biggestAngle = Mathf.Max(biggestAngle, Quaternion.Angle(Quaternion.identity, RoomR.transform.rotation));
                samples++;
                yield return null;
            }
            Assert.Greater(samples, 1, "sampled the animation on multiple frames");
            Assert.Greater(biggestAngle, 10f, "shell actually swept past the stationary box");
            Assert.AreEqual(RotationTransactionState.Committed, transaction.State);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.IsFalse(Box.InStasis);
            Assert.IsFalse(Box.Visuals.IsPhased);
            Assert.IsFalse(Box.Visuals.IsTinted, "original appearance restored");
            yield return WaitUntil(() => Box.IsGrounded && Plate.IsPressed, 2f);
            Assert.IsTrue(Box.IsGrounded);
            AssertPower(true);
            AssertBoxPose(position, orientation);
        }

        [UnityTest]
        public IEnumerator DisableControllerDuringAnimation_RollsBackAndReleasesBox_ThenReset()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            PlaceBox(TrayTarget);
            yield return WaitSeconds(0.2f);
            Vector3 boxPosition = Box.transform.position, shellPosition = RoomR.transform.position;
            Quaternion boxRotation = Box.transform.rotation, shellRotation = RoomR.transform.rotation;
            int completed = Rotation.CompletedRotations;
            yield return Tap(m_Keyboard.qKey);
            yield return Tap(m_Keyboard.rKey);
            var transaction = RoomR.ActiveTransaction;
            Assert.IsNotNull(transaction);
            yield return WaitUntil(() => transaction.Progress > 0.15f, 1f);
            Assert.AreEqual(RotateMode.Rotating, Rotation.Mode);
            Assert.IsTrue(Box.InStasis);
            Assert.Greater(Quaternion.Angle(shellRotation, RoomR.transform.rotation), 5f);
            Rotation.enabled = false;
            try
            {
                Assert.AreEqual(RotationTransactionState.RolledBack, transaction.State);
                Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
                Assert.AreEqual(completed, Rotation.CompletedRotations);
                Assert.IsNull(RoomR.ActiveTransaction);
                Assert.AreEqual(0, RoomR.QuarterTurns);
                Assert.AreEqual(shellPosition, RoomR.transform.position);
                Assert.AreEqual(shellRotation, RoomR.transform.rotation);
                AssertBoxPose(boxPosition, boxRotation);
                Assert.IsFalse(Box.InStasis);
                Assert.IsFalse(Motor.InStasis);
                Assert.IsFalse(Box.Visuals.IsPhased);
                Assert.IsFalse(Box.Visuals.IsTinted);
            }
            finally { Rotation.enabled = true; }
            yield return WaitUntil(() => Box.IsGrounded, 1f);
            Assert.IsTrue(Box.IsGrounded);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Preview_TwoFeasibleDirections_DrawTenFixtureOutlines_ThenReset()
        {
            yield return LoadAndSettle();
            yield return PlacePlayer(new Vector3(-1.5f, 0f, 14.5f));
            foreach (int direction in new[] { -1, +1 })
                Assert.AreEqual(RotationRejection.None, RoomRotationTransaction.Check(RoomR, RotationAxis.X,
                    direction, new[] { Rotation.PlayerOccupant() }));
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(10, Rotation.Preview.FixtureOutlineCount, "(Ridge 1 + Tray 4) x 2 feasible directions");
            Assert.IsFalse(Box.InStasis, "preview alone does not phase the box");
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(0, Rotation.Preview.FixtureOutlineCount, "cancel clears outlines");
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator MainSolution_Minus90_PushSouthThenEast_Plus90Twice_ReachGoalByInput()
        {
            yield return EnterRByInput();
            yield return RotateByInput(-1);
            Assert.AreEqual(3, RoomR.QuarterTurns);
            yield return AlignBoxByInput();
            yield return RotateByInput(+1);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            AssertPower(false);
            yield return RotateByInput(+1);
            yield return FinishThroughPoweredDoor();
        }

        [UnityTest]
        public IEnumerator Alternative_Plus90Twice_PushAt180_Minus90_ReachGoalByInput()
        {
            yield return EnterRByInput();
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(2, RoomR.QuarterTurns);
            yield return AlignBoxByInput();
            yield return RotateByInput(-1);
            yield return FinishThroughPoweredDoor();
        }

        [UnityTest]
        public IEnumerator Trap1_DirectPlus90_RealPlayerCannotPushBoxIntoTray_ThenReset()
        {
            yield return EnterRByInput();
            yield return RotateByInput(+1);
            AssertBoxPose(InitialBox, Quaternion.identity);
            AssertPower(false);
            yield return PushSouthByInput();
            yield return ApproachWestFaceByInput();
            FaceToward(Motor.FeetPosition + Vector3.right);
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(2.5f);
            Vector3 blocked = Box.transform.position;
            yield return WaitSeconds(0.5f);
            Release(m_Keyboard.wKey);
            Assert.Greater(blocked.x, -0.1f, "box reached the tray's west rim");
            Assert.Less(blocked.x, 0.05f, "west outer rim x=0.5 minus half box; cannot step over 0.6 m rim");
            // Pressing on may close the last sub-skin gap to the rim (< 0.01 m) but never passes it (see the x bound above).
            Assert.Less(Vector3.Distance(blocked, Box.transform.position), 0.01f, "held push stays blocked");
            Assert.AreEqual(0.5f, blocked.y, PosTolerance);
            AssertPower(false);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Trap3_PlayerLeavesPoweredTray_WalksIntoOfflineDoorWithoutCrossing_ThenReset()
        {
            yield return EnterRByInput();
            yield return RotateByInput(+1);
            yield return PlacePlayer(new Vector3(1.5f, 0f, 12f));
            yield return WaitUntil(() => Plate.IsPressed, 1f);
            AssertPower(true);
            FaceToward(new Vector3(0f, 0f, 15f));
            Press(m_Keyboard.wKey);
            yield return Tap(m_Keyboard.spaceKey);
            yield return WaitSeconds(0.8f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            yield return WaitUntil(() => !Plate.IsPressed, 1f);
            AssertPower(false);
            yield return WalkTo(new Vector3(0f, 0f, 16f), 0.15f);
            int before = Traversal.TraversalCount;
            FaceToward(new Vector3(0f, 0f, 20f));
            Press(m_Keyboard.wKey);
            float end = Time.realtimeSinceStartup + 1f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                AssertPower(false);
                Assert.IsFalse(Traversal.IsTransitioning);
            }
            Release(m_Keyboard.wKey);
            Assert.AreEqual(before, Traversal.TraversalCount);
            Assert.Greater(Motor.FeetPosition.z, 17f, "actually reached R_02");
            Assert.Less(Motor.FeetPosition.z, 18f, "offline membrane stopped the player");
            Assert.AreEqual("Room_R", RoomName);
            yield return ResetAndAssertInitial();
        }

        [UnityTest]
        public IEnumerator Trap4_At180_OfflineHatchSupportsStandingAndJumpLanding_ThenReset()
        {
            yield return EnterRByInput();
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            DoorFrame hatch = Graph.FrameOf(PoweredDoor);
            Assert.AreEqual(DoorClass.FloorHatch, hatch.Class);
            AssertPower(false);
            yield return WalkTo(hatch.InnerCenter, 0.1f);
            Assert.IsTrue(Motor.IsGrounded, "standing on the offline hatch");
            int before = Traversal.TraversalCount;
            yield return Tap(m_Keyboard.spaceKey);
            float peak = Motor.FeetPosition.y, end = Time.realtimeSinceStartup + 1.2f;
            while (Time.realtimeSinceStartup < end)
            {
                yield return null;
                peak = Mathf.Max(peak, Motor.FeetPosition.y);
                AssertPower(false);
                Assert.IsFalse(Traversal.IsTransitioning);
                Assert.Greater(Motor.FeetPosition.y, -0.2f, "never fell through the offline membrane");
            }
            Assert.Greater(peak, 0.8f, "jumped above the hatch before landing");
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(before, Traversal.TraversalCount);
            Assert.AreEqual("Room_R", RoomName);
            yield return ResetAndAssertInitial();
        }
    }
}
