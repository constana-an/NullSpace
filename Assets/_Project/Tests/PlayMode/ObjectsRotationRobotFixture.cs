using System.Collections;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Shared input routes and assertions for the objects sandbox and Level 04 (§4.8–4.9).</summary>
    public abstract class ObjectsRotationRobotFixture : LevelRobotFixture
    {
        protected const string PoweredDoor = "Socket_R_02";
        const float Skin = 0.01f;
        protected static readonly Vector3 InitialBox = new Vector3(-2.5f, 0.5f, 16f);
        // These are world coordinates: the room-local (1.5, -2) target is at world z = 14 - 2.
        protected static readonly Vector3 TrayTarget = new Vector3(1.5f, 0.5f, 12f);
        protected static MovableBody Box => GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
        protected static RoomShell RoomR => Graph.RoomOf(PoweredDoor);
        protected static PressurePlate Plate => RoomR.transform.Find("InteractionPoints/Plate_R_01").GetComponent<PressurePlate>();

        protected static void AssertPower(bool powered)
        {
            Assert.AreEqual(powered, Plate.IsPressed, "plate state");
            Assert.AreEqual(powered, G.IsPowered(PoweredDoor), "R_02 power");
            Assert.AreEqual(powered, G.IsTraversable(PoweredDoor), "R_02 traversability");
            Assert.AreEqual(!powered, Graph.IsMembraneSolid(PoweredDoor), "R_02 membrane");
        }

        protected static void AssertBoxPose(Vector3 position, Quaternion rotation)
        {
            // After ExitStasis the box re-probes the ground and may settle within one skin width (0.01 m).
            Assert.LessOrEqual(Vector3.Distance(position, Box.transform.position), Skin, "box world position held");
            Assert.Less(Quaternion.Angle(rotation, Box.transform.rotation), 0.01f, "box world orientation held");
        }

        protected static void PlaceBox(Vector3 center)
        {
            Box.EnterStasis();
            Box.transform.position = center;
            Box.ExitStasis();
            Physics.SyncTransforms();
        }

        protected static IEnumerator PlacePlayer(Vector3 feet)
        {
            Motor.Teleport(feet, Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Motor.IsGrounded, $"grounded at {Motor.FeetPosition}");
        }

        protected IEnumerator ResetAndAssertInitial()
        {
            int before = Puzzle.ResetCount;
            Puzzle.RequestReset();
            yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 3f);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(before + 1, Puzzle.ResetCount, "RequestReset applied exactly once");
            AssertInitialState();
        }

        protected static void AssertInitialState()
        {
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            Assert.AreEqual(Quaternion.identity, RoomR.transform.rotation);
            Assert.AreEqual(new Vector3(0f, 0f, 14f), RoomR.transform.position);
            Assert.LessOrEqual(Vector3.Distance(InitialBox, Box.transform.position), Skin);
            Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
            Assert.IsTrue(Box.IsGrounded);
            Assert.IsFalse(Box.InStasis);
            Assert.IsFalse(Box.Visuals.IsPhased);
            Assert.IsNull(RoomR.ActiveTransaction);
            AssertPower(false);
            Assert.AreEqual("Socket_R_01", G.PartnerOf("Socket_E_01"));
            Assert.AreEqual("Socket_X_01", G.PartnerOf(PoweredDoor));
            Assert.AreEqual("Room_E", RoomName);
            AssertAtSpawn(new Vector3(0f, 0f, -2f), Vector3.forward);
        }

        protected IEnumerator EnterRByInput(bool loadScene = true)
        {
            if (loadScene) yield return LoadAndSettle();
            AssertPower(false);
            Assert.LessOrEqual(Vector3.Distance(InitialBox, Box.transform.position), Skin);
            yield return WalkThrough(new Vector3(0f, 0f, 12f), 1);
            yield return WalkTo(new Vector3(0f, 0f, 12f), 0.1f);
            Assert.AreEqual("Room_R", RoomName);
        }

        // As in ObjectsPlayTests.PushEast, W goes through PlayerInputController and the motor's collision push hook.
        // Stop slightly short: the motor's designed deceleration can push the box another ~0.05 m after release.
        protected IEnumerator PushTo(Vector3 axis, Vector3 target)
        {
            Vector3 start = Box.transform.position;
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + axis);
            Press(m_Keyboard.wKey);
            float end = RobotTime + 6f;
            while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && RobotTime < end)
            {
                Assert.IsTrue(Box.IsGrounded, "box stays on the current world floor while pushing");
                yield return null;
            }
            Release(m_Keyboard.wKey);
            Vector3 released = Box.transform.position;
            yield return WaitSeconds(0.3f);
            // 0.07: the release is read one frame later, and one 60 fps frame at walking speed is 0.067 m.
            Assert.LessOrEqual(Vector3.Distance(released, Box.transform.position), 0.07f,
                "deceleration after releasing the push stays within 0.07 m");
            Assert.Less(Mathf.Abs(Vector3.Dot(target - Box.transform.position, axis)), 0.12f,
                $"push reached {target:F3}; box={Box.transform.position:F3}, player={Motor.FeetPosition:F3}");
            Vector3 off = Vector3.ProjectOnPlane(Box.transform.position - start, axis);
            float rise = Vector3.Dot(off, Vector3.up);
            Assert.Less(Vector3.ProjectOnPlane(off, Vector3.up).magnitude, 0.05f, "push stays on one axis");
            // A box may ride over door-frame lips (<= MaxStepOver) but never climbs anything taller.
            Assert.LessOrEqual(Mathf.Abs(rise), MovableBody.MaxStepOver + 0.01f, "push never climbs more than a lip");
        }

        protected IEnumerator PushSouthByInput()
        {
            // Stay west of the open R_01 floor hatch at -90 (x in +/-1.1), and east of the box.
            yield return WalkTo(new Vector3(-1.5f, 0f, 12f), 0.08f);
            yield return WalkTo(new Vector3(-1.5f, 0f, 16.95f), 0.08f);
            yield return WalkTo(new Vector3(-2.5f, 0f, 16.95f), 0.08f);
            yield return PushTo(Vector3.back, new Vector3(-2.5f, 0.5f, 12f));
        }

        protected IEnumerator ApproachWestFaceByInput()
        {
            yield return WalkTo(new Vector3(-3.45f, 0f, 12.95f), 0.08f);
            yield return WalkTo(new Vector3(-3.45f, 0f, Box.transform.position.z), 0.08f);
        }

        protected IEnumerator AlignBoxByInput()
        {
            yield return PushSouthByInput();
            yield return ApproachWestFaceByInput();
            yield return PushTo(Vector3.right, TrayTarget);
            Assert.AreEqual(1.5f, Box.transform.position.x, 0.12f);
            Assert.AreEqual(12f, Box.transform.position.z, 0.12f);
            Assert.AreEqual(0.5f, Box.transform.position.y, Skin);
            Assert.AreEqual(Vector3.down, RoomR.CellGravity, "turning the shell preserves the world floor plane");
            // Leave the future tray rim clear for the player capsule as well as for the box.
            yield return WalkTo(new Vector3(-1.5f, 0f, 12f), 0.1f);
        }

        protected IEnumerator FinishThroughPoweredDoor()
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
            bool advances = UnityEngine.Object.FindAnyObjectByType<LevelFlowDirector>().NextLevel != null;
            yield return WalkOntoGoal();
            Assert.AreEqual(1, Puzzle.CompletionCount);
            Assert.AreEqual(3, Puzzle.Rotations);
            Assert.AreEqual(2, Puzzle.Traversals);
            // Sequence completion loads the successor synchronously; inspect 04's stats before that handoff.
            if (!advances)
            {
                yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, 3f);
                Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            }
        }

        protected IEnumerator RunTrap2()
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
            AssertPower(false);
            yield return ResetAndAssertInitial();
        }

        protected IEnumerator RunMainSolution(bool loadScene = true)
        {
            yield return EnterRByInput(loadScene);
            yield return RotateByInput(-1);
            Assert.AreEqual(3, RoomR.QuarterTurns);
            yield return AlignBoxByInput();
            yield return RotateByInput(+1);
            Assert.AreEqual(0, RoomR.QuarterTurns);
            AssertPower(false);
            yield return RotateByInput(+1);
            yield return FinishThroughPoweredDoor();
        }

        protected IEnumerator RunAlternativeSolution()
        {
            yield return EnterRByInput();
            yield return RotateByInput(+1);
            yield return RotateByInput(+1);
            Assert.AreEqual(2, RoomR.QuarterTurns);
            yield return AlignBoxByInput();
            yield return RotateByInput(-1);
            yield return FinishThroughPoweredDoor();
        }

        protected IEnumerator RunTrap1()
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
            Assert.AreEqual(0.5f, blocked.y, Skin);
            AssertPower(false);
            yield return ResetAndAssertInitial();
        }

        protected IEnumerator RunTrap3()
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
            float end = RobotTime + 1f;
            while (RobotTime < end)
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

        protected IEnumerator RunTrap4()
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
            float peak = Motor.FeetPosition.y, end = RobotTime + 1.2f;
            while (RobotTime < end)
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
