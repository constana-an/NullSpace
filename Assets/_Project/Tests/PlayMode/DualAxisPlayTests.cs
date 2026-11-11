using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class DualAxisPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_DualAxis_01";
        static RoomShell Dual => Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).Single(r => r.RoomId == "Room_B");
        static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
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

        static IEnumerator PlaceInCube(Vector3 feet)
        {
            Motor.Teleport(feet, Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.3f);
            Assert.AreEqual("Room_B", RoomName);
            Assert.IsTrue(Motor.IsGrounded);
        }

        static string PreviewText => Hud.GetComponent<UIDocument>().rootVisualElement.Q<Label>("rotate-hint").text;

        static void AssertAxisLines(RotationAxis selected)
        {
            var lines = Rotation.Preview.GetComponentsInChildren<LineRenderer>().Where(l => l.gameObject.activeSelf).ToArray();
            Assert.Greater(lines.Length, 2);
            for (int i = 0; i < 2; i++)
            {
                RotationAxis axis = Dual.Axes[i];
                Vector3 direction = (lines[i].GetPosition(1) - lines[i].GetPosition(0)).normalized;
                Assert.Greater(Vector3.Dot(direction, RoomRotationMath.AxisVector(axis)), 0.999f);
                Assert.AreEqual(axis == selected ? 0.7f : 0.2f, lines[i].startColor.a, 0.005f); // colour is stored as 8-bit (0.7 → 179/255)
            }
            // First predicted door outline is for the unselected direction, about the selected axis only.
            DoorOpening door = Dual.Doors[0];
            Vector3 c = door.Center - door.socket.forward * (Dual.WallThickness * 0.5f + 0.06f);
            Vector3 corner = c - door.socket.right * (door.width * 0.5f) - door.socket.up * (door.height * 0.5f);
            Vector3 expected = Dual.PivotWorld + RoomRotationMath.QuarterTurn(selected, -Rotation.Direction) * (corner - Dual.PivotWorld);
            Assert.Less(Vector3.Distance(expected, lines[2].GetPosition(0)), 1e-4f);
        }

        IEnumerator TurnByInput(RotationAxis axis)
        {
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode, Rotation.LastRejection.ToString());
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis, "every preview starts on Axes[0]");
            if (axis == RotationAxis.Z) yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(axis, Rotation.SelectedAxis);
            if (Rotation.Direction != 1) yield return Tap(m_Keyboard.dKey);
            int before = Rotation.CompletedRotations;
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 3f);
            Assert.AreEqual(before + 1, Rotation.CompletedRotations);
            yield return WaitSeconds(0.3f);
        }

        [UnityTest]
        public IEnumerator VInPreview_CyclesWorldAxes_LinesAndHudFollowSelection_MovementStaysFrozen()
        {
            yield return LoadAndSettle();
            yield return PlaceInCube(new Vector3(0f, 0f, -0.5f));
            int changed = 0;
            Rotation.AxisChanged += _ => changed++;
            yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(0, changed, "V is ignored outside preview");
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis);
            AssertAxisLines(RotationAxis.X);
            StringAssert.Contains(UiText.Get("rotate.axis", RotationAxis.X, Input.BindingLabel("RotateAxis")), PreviewText);
            yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(RotationAxis.Z, Rotation.SelectedAxis);
            AssertAxisLines(RotationAxis.Z);
            StringAssert.Contains(UiText.Get("rotate.axis", RotationAxis.Z, Input.BindingLabel("RotateAxis")), PreviewText);
            UiText.Language = UiLanguage.Chinese;
            yield return null;
            StringAssert.Contains(UiText.Get("rotate.axis", RotationAxis.Z, Input.BindingLabel("RotateAxis")), PreviewText);
            Vector3 feet = Motor.FeetPosition;
            // Keyboard state events are whole-device snapshots: issue one keyboard event per frame.
            Press(m_Keyboard.wKey);
            yield return null;
            Press(m_Keyboard.spaceKey);
            yield return null;
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            Assert.IsFalse(Motor.JumpBuffered);
            Assert.Less(Vector3.Distance(feet, Motor.FeetPosition), 0.01f);
            Release(m_Keyboard.wKey);
            yield return null;
            Release(m_Keyboard.spaceKey);
            yield return null;
            yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis);
            Assert.AreEqual(3, changed, "initial selection plus two cycles");
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.IsFalse(Rotation.Preview.IsShowing);
        }

        [UnityTest]
        public IEnumerator GamepadDown_CyclesOnlyInPreview_AndUsesItsBindingLabel()
        {
            yield return LoadAndSettle();
            yield return PlaceInCube(new Vector3(0f, 0f, -0.5f));
            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return Tap(m_Keyboard.qKey);
            yield return Tap(gamepad.dpad.down);
            Assert.AreEqual(RotationAxis.Z, Rotation.SelectedAxis);
            Assert.AreEqual(PlayerInputController.GamepadScheme, Input.ActiveScheme);
            StringAssert.Contains(UiText.Get("rotate.axis", RotationAxis.Z, Input.BindingLabel("RotateAxis")), PreviewText);
            yield return Tap(gamepad.buttonEast);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
        }

        [UnityTest]
        public IEnumerator XThenZ_CommitsPoseSix_LogsAxisAndPose_AndResetRestoresInitialPose()
        {
            yield return LoadAndSettle();
            yield return PlaceInCube(new Vector3(0f, 0f, -0.5f));
            Vector3 feet = Motor.FeetPosition;
            yield return TurnByInput(RotationAxis.X);
            Assert.AreEqual(RoomPose.Identity.Turn(RotationAxis.X, 1), Dual.Pose);
            StringAssert.Contains("axis=X pose=1", Log.LastLine);
            yield return TurnByInput(RotationAxis.Z);
            Assert.AreEqual(RoomPose.Identity.Turn(RotationAxis.X, 1).Turn(RotationAxis.Z, 1), Dual.Pose);
            Assert.AreEqual(6, Dual.Pose.Index);
            Assert.AreEqual(-1, Dual.QuarterTurns);
            StringAssert.Contains("axis=Z pose=6", Log.LastLine);
            Assert.Less(Vector3.Distance(feet, Motor.FeetPosition), PosTolerance);
            Assert.IsTrue(Motor.IsGrounded);
            yield return ResetByKey();
            Assert.AreEqual(Dual.InitialPose, Dual.Pose);
            Assert.AreEqual(RoomPose.Identity, Dual.Pose);
            Assert.AreEqual(0, Puzzle.Rotations);
            AssertAtSpawn(new Vector3(0f, 0f, -15.5f), Vector3.forward);
        }

        [UnityTest]
        public IEnumerator BandRejection_UsesSelectedAxisOnly_AndCanCycleBackWithoutLeavingPreview()
        {
            yield return LoadAndSettle();
            yield return PlaceInCube(new Vector3(3.2f, 0f, 0f));
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode, "inside X band even though outside Z band");
            yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(RotationAxis.Z, Rotation.SelectedAxis);
            Assert.AreEqual(RotationRejection.OutsideSafetyBand, Rotation.LastRejection);
            Assert.IsTrue(Rotation.IsBandFlashing);
            Assert.AreEqual(UiText.Get("rotate.reject.safetyBand"), Hud.ToastText);
            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            Assert.AreEqual(RoomPose.Identity, Dual.Pose);
            Assert.IsFalse(Motor.InStasis);
            yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis);
            Assert.AreEqual(RotationRejection.None, Rotation.LastRejection);
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 3f);
            Assert.AreEqual(RoomPose.Identity.Turn(RotationAxis.X, 1), Dual.Pose);
        }

        [UnityTest]
        public IEnumerator SingleAxisRoom_IgnoresV_AndKeepsLegacyQuarterTurns()
        {
            yield return SceneManager.LoadSceneAsync("Sandbox_Rotation_01", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            var room = Object.FindAnyObjectByType<RoomShell>();
            yield return Tap(m_Keyboard.qKey);
            Assert.AreEqual(RotateMode.Preview, Rotation.Mode);
            int changes = 0;
            Rotation.AxisChanged += _ => changes++;
            yield return Tap(m_Keyboard.vKey);
            Assert.AreEqual(0, changes);
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis);
            Assert.IsFalse(PreviewText.Contains(UiText.Get("rotate.axis", RotationAxis.X, Input.BindingLabel("RotateAxis"))));
            yield return Tap(m_Keyboard.rKey);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 3f);
            Assert.AreEqual(1, room.QuarterTurns);
        }

        [UnityTest]
        public IEnumerator RealBox_PreservesWorldPoseAndStasisThroughBothAxisTurns()
        {
            yield return LoadAndSettle();
            yield return PlaceInCube(new Vector3(0f, 0f, -0.5f));
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.transform.position = new Vector3(1f, 0.51f, 1f);
            go.AddComponent<Rigidbody>().isKinematic = true;
            MovableBody box = go.AddComponent<MovableBody>();
            box.Configure("DualTestBox", 1f, Graph);
            try
            {
                yield return WaitSeconds(0.3f);
                Assert.AreSame(Dual, box.Room);
                foreach (RotationAxis axis in new[] { RotationAxis.X, RotationAxis.Z })
                {
                    yield return Tap(m_Keyboard.qKey);
                    if (axis == RotationAxis.Z) yield return Tap(m_Keyboard.vKey);
                    Vector3 position = box.transform.position;
                    Quaternion orientation = box.transform.rotation;
                    yield return Tap(m_Keyboard.rKey);
                    float end = RobotTime + 3f;
                    while (Rotation.Mode == RotateMode.Rotating && RobotTime < end)
                    {
                        Assert.IsTrue(box.InStasis);
                        Assert.Less(Vector3.Distance(position, box.transform.position), 1e-4f);
                        Assert.Less(Quaternion.Angle(orientation, box.transform.rotation), 0.01f);
                        yield return null;
                    }
                    Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
                    Assert.IsFalse(box.InStasis);
                    yield return WaitSeconds(0.3f);
                    Assert.IsTrue(box.IsGrounded);
                }
            }
            finally { Object.Destroy(go); }
        }

        [UnityTest]
        public IEnumerator Sandbox_WalkFromEntry_RotateXThenZ_ExitToFarRoom_AndComplete()
        {
            yield return LoadAndSettle();
            Assert.AreEqual("Room_A", RoomName);
            yield return WalkThrough(new Vector3(0f, 0f, -9f), 1);
            Assert.AreEqual("Room_B", RoomName);
            yield return WalkTo(new Vector3(0f, 0f, -0.5f));
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_B_02").Class);
            yield return TurnByInput(RotationAxis.X);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_B_02").Class);
            yield return TurnByInput(RotationAxis.Z);
            Assert.AreEqual(DoorClass.LowWall, Graph.FrameOf("Socket_B_02").Class);
            yield return WalkThrough(new Vector3(5f, 0f, 0f), 2);
            Assert.AreEqual("Room_C", RoomName);
            yield return WalkOntoGoal();
            Assert.AreEqual(2, Puzzle.Rotations);
            Assert.AreEqual(0, Puzzle.Connects);
        }

        /// <summary>
        /// Walk-back fall after a veiled crossing: a +90° turn about Z stands B_02 on its side at the foot of the north
        /// wall (sill 0.15 m, door up horizontal), so C_01 → B_02 is an incompatible wall → wall crossing. Easing in from
        /// C, turning round as soon as control returns and walking back must cross B_02 back into C (a wall exit stays
        /// armed) — never step out of B's opening into the void. Fixed 60 fps step.
        /// </summary>
        [UnityTest]
        public IEnumerator VeiledWallCrossing_WalkingStraightBack_ReturnsThroughTheExit_At60Fps()
        {
            Time.captureDeltaTime = 1f / 60f;
            try
            {
                yield return LoadAndSettle();
                yield return PlaceInCube(new Vector3(0f, 0f, -0.5f));
                yield return TurnByInput(RotationAxis.Z);
                DoorFrame exit = Graph.FrameOf("Socket_B_02"), entry = Graph.FrameOf("Socket_C_01");
                Assert.AreEqual(DoorClass.LowWall, exit.Class, $"B_02 on its side at the foot of the wall (sill {exit.Threshold:F2})");
                Assert.IsFalse(DoorTraversalSolver.IsCompatible(entry, exit), "C_01 → B_02 re-orients: a veiled crossing");

                Vector3 start = entry.InnerCenter - entry.Normal * 2f;
                start.y = 0f;
                Motor.Teleport(start, Quaternion.LookRotation(entry.Normal, Vector3.up));
                Traversal.ResetState();
                yield return WaitSeconds(0.3f);
                Assert.AreEqual("Room_C", RoomName);

                // Easing in: 1 cm short of the plane at 1.5 m/s, no input (it crosses at under 1 m/s). A 4 m/s walk-in
                // arrives in the air over the 0.15 m sill and, air control never braking, drifts past the old 1 m
                // re-arm distance before landing, which hid the hole.
                PlayerMotor motor = Motor;
                Vector3 centre = entry.Center - entry.Normal * 0.01f;
                centre.y = motor.transform.position.y;
                motor.Place(centre, Quaternion.LookRotation(entry.Normal, Vector3.up), entry.Normal * 1.5f);
                try
                {
                    yield return WaitUntil(() => Traversal.TraversalCount == 1 && !Traversal.IsTransitioning, 4f);
                    Assert.AreEqual(1, Traversal.TraversalCount, "crossed C_01");
                    Assert.IsFalse(Traversal.LastTraversalSeamless);
                    Assert.AreEqual(DoorCategory.Wall, Traversal.LastResult.ExitCategory);
                    Assert.IsTrue(Traversal.Arming.IsArmed("Socket_B_02"), "a wall exit stays armed");

                    // Control is back: turn round at once and keep walking.
                    motor.transform.rotation = Quaternion.LookRotation(-motor.transform.forward, motor.Up);
                    Press(m_Keyboard.wKey);
                    float end = RobotTime + 4f, settle = float.PositiveInfinity;
                    while (RobotTime < end && RobotTime < settle)
                    {
                        yield return null;
                        Vector3 p = motor.transform.position;
                        Assert.IsNotNull(Graph.FindRoomContaining(p, 0.6f), $"body outside every room at {p} (walked out of B_02)");
                        Assert.LessOrEqual(Traversal.TraversalCount, 2, "no ping-pong at the door plane");
                        if (Traversal.TraversalCount == 2 && !Traversal.IsTransitioning && float.IsPositiveInfinity(settle))
                            settle = RobotTime + 0.5f;
                    }
                }
                finally { Release(m_Keyboard.wKey); }
                Assert.AreEqual(2, Traversal.TraversalCount, "walked straight back through B_02");
                Assert.IsFalse(Traversal.LastTraversalSeamless);
                yield return WaitSeconds(0.4f);
                Assert.AreEqual("Room_C", RoomName);
                Assert.IsTrue(motor.IsGrounded);
                Assert.AreEqual(0f, motor.FeetPosition.y, PosTolerance);
            }
            finally { TestRunClock.Restore(); }
        }
    }
}
