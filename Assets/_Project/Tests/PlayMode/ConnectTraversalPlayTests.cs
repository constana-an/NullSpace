using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// CONNECT + door traversal end to end in the generated Sandbox_Connect_01.
    /// A: 8×4×8 at the origin; A_01 north (z = 4.125), A_02 east, A_03 west (Fixed). Spawn feet (0, 0, −1.5) facing +Z.
    /// B: 8 m rotatable cube at z = 24 (B_01 south, Fixed ↔ A_03; B_02 ceiling, z = 26.75, u = South).
    /// C: 8×4×8 at x = 24; C_01 west wall (inner face x = 20). D: 6 m cube at x = −24; D_01 floor hatch, D_02 ceiling
    /// hatch, D_03 east. Initial links: A_01↔C_01, A_02↔D_02, A_03↔B_01.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ConnectTraversalPlayTests : InputTestFixture
    {
        const string SceneName = "Sandbox_Connect_01";
        const float PosTolerance = 0.05f;

        Keyboard m_Keyboard;
        Mouse m_Mouse;
        RotationComfort m_SavedComfort;

        public override void Setup()
        {
            base.Setup();
            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            m_Mouse = InputSystem.AddDevice<Mouse>();
            m_SavedComfort = ComfortSettings.Rotation;
        }

        public override void TearDown()
        {
            ComfortSettings.Rotation = m_SavedComfort;
            base.TearDown();
        }

        static PlayerMotor Motor => Object.FindAnyObjectByType<PlayerMotor>();
        static RoomGraphManager Graph => Object.FindAnyObjectByType<RoomGraphManager>();
        static DoorTraversalController Traversal => Object.FindAnyObjectByType<DoorTraversalController>();
        static ConnectController Connect => Object.FindAnyObjectByType<ConnectController>();

        IEnumerator LoadAndSettle()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Motor.IsGrounded, "Player should start grounded");
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        /// <summary>Holds W until a traversal has been applied (or timeout), recording whether Transitioning was seen.</summary>
        IEnumerator WalkUntilTraversed(float timeout, int count = 1, System.Action<bool> sawTransitioning = null)
        {
            bool saw = false;
            Press(m_Keyboard.wKey);
            float end = Time.time + timeout;
            while (Traversal.TraversalCount < count && Time.time < end)
            {
                yield return null;
                if (Traversal.IsTransitioning)
                {
                    saw = true;
                    Assert.IsTrue(Motor.InStasis, "Frozen while transitioning");
                }
            }
            Release(m_Keyboard.wKey);
            Assert.AreEqual(count, Traversal.TraversalCount, "Should have gone through the door");
            sawTransitioning?.Invoke(saw);
        }

        static void AssertNoOverlap(PlayerMotor motor)
        {
            var capsule = motor.GetComponent<CapsuleCollider>();
            float half = capsule.height * 0.5f - capsule.radius;
            Vector3 up = motor.transform.up, c = motor.transform.position;
            foreach (Collider other in Physics.OverlapCapsule(c + up * half, c - up * half, capsule.radius - 0.005f, ~0,
                         QueryTriggerInteraction.Ignore))
                Assert.AreSame(capsule, other, $"Player overlaps {other.name}");
        }

        [UnityTest]
        public IEnumerator WalkingThroughLinkedDoor_ArrivesInsideTargetFacingIn()
        {
            yield return LoadAndSettle();
            PlayerMotor motor = Motor;
            bool saw = false;

            yield return WalkUntilTraversed(3f, 1, s => saw = s);
            // Step 1: compatible crossings are seamless (no Transitioning state; SeamlessTraversalPlayTests).
            Assert.IsFalse(saw, "a compatible crossing never enters Transitioning");
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            Assert.IsTrue(Traversal.LastResult.Compatible, "upright wall → upright wall");

            // A_01 faces north, C_01 faces west: you come out of C_01 heading east, on its inner side.
            Assert.Greater(Vector3.Dot(motor.transform.forward, Vector3.right), 0.999f, "facing into C");
            Assert.Greater(motor.FeetPosition.x, 19.875f, "on the room side of C_01");
            Assert.AreEqual(0f, motor.FeetPosition.z, 0.1f, "centred in the doorway");
            Assert.Greater(motor.Velocity.x, 1f, "kept walking speed into C");

            yield return WaitSeconds(0.5f);
            Assert.AreSame(Graph.RoomOf("Socket_C_01"), Graph.PlayerRoom, "in Room_C");
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(0f, motor.FeetPosition.y, PosTolerance, "on C's floor");
            AssertNoOverlap(motor);
            Assert.IsTrue(Graph.Graph.Socket("Socket_C_02").IsDiscovered, "entering C discovers its doors");
        }

        [UnityTest]
        public IEnumerator EastDoorToCeilingHatch_DropsIntoDLookingDown()
        {
            yield return LoadAndSettle();
            PlayerMotor motor = Motor;
            motor.Teleport(new Vector3(2.5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            yield return WaitSeconds(0.2f);

            yield return WalkUntilTraversed(3f);
            TraversalResult r = Traversal.LastResult;
            Assert.IsFalse(r.Compatible);
            Assert.AreEqual(DoorCategory.Ceiling, r.ExitCategory);
            Assert.AreEqual(35f, motor.GetComponentInChildren<PlayerCamera>().Pitch, 0.01f, "looking down at the landing");
            Assert.Less(motor.Velocity.y, -0.5f, "dropping");

            yield return WaitSeconds(1.5f);
            // Lands on D_01, which is sealed: its membrane sits mid-slab, 0.1 m below the floor surface.
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(-0.1f, motor.FeetPosition.y, PosTolerance);
            Assert.AreSame(Graph.RoomOf("Socket_D_01"), Graph.PlayerRoom);
            AssertNoOverlap(motor);
        }

        [UnityTest]
        public IEnumerator ConnectByInput_ThenWalkThrough_StandOnHatchUntilClear()
        {
            yield return LoadAndSettle();
            PlayerMotor motor = Motor;
            RoomGraphManager graph = Graph;
            ConnectController connect = Connect;
            graph.Graph.Discover("Socket_D_01"); // as if seen on an earlier visit

            // C: select source with the crosshair (A_01 straight ahead).
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.SelectSource, connect.Mode);
            Assert.AreEqual("Socket_A_01", connect.AimedSocket);
            Assert.IsTrue(Object.FindAnyObjectByType<ScannerView>().IsVisible, "scanner opens with CONNECT");

            yield return Tap(m_Keyboard.rKey);
            Assert.AreEqual(ConnectMode.SelectTarget, connect.Mode);
            Assert.AreEqual("Socket_A_01", connect.Source);
            CollectionAssert.AreEqual(new[] { "Socket_A_02", "Socket_D_01" }, connect.Targets);

            yield return Tap(m_Keyboard.dKey);
            Assert.AreEqual("Socket_D_01", connect.Target, "strafe key cycles targets");
            yield return Tap(m_Keyboard.rKey);

            Assert.AreEqual(ConnectMode.Idle, connect.Mode);
            Assert.AreEqual("Socket_D_01", graph.Graph.PartnerOf("Socket_A_01"));
            Assert.IsTrue(graph.Graph.IsSealed("Socket_C_01"), "replace semantics");
            Assert.IsTrue(graph.IsMembraneSolid("Socket_C_01"), "old partner's membrane is solid again");
            Assert.IsFalse(graph.IsMembraneSolid("Socket_D_01"), "new link is open");
            Assert.AreEqual(SpatialCue.Connect, Object.FindAnyObjectByType<SpatialFeedbackAudio>().LastCue);
            StringAssert.StartsWith("LINKED A-1 <-> D-1", Object.FindAnyObjectByType<HUDController>().ToastText);
            Assert.Less(motor.Velocity.magnitude, 0.01f, "no walking while connecting");

            // Walk north through A_01: wall → floor hatch. Stand on D_01 at rest, heading = its u (North).
            yield return WalkUntilTraversed(3f);
            Assert.AreEqual(DoorCategory.Floor, Traversal.LastResult.ExitCategory);
            Assert.Greater(Vector3.Dot(motor.transform.forward, Vector3.forward), 0.999f, "u_tgt fallback heading");
            Assert.IsTrue(graph.IsMembraneSolid("Socket_D_01"), "hatch is ground while disarmed");

            yield return WaitSeconds(0.5f);
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(-0.1f, motor.FeetPosition.y, PosTolerance, "standing on the hatch membrane");
            Assert.AreSame(graph.RoomOf("Socket_D_01"), graph.PlayerRoom);
            Assert.AreEqual(1, Traversal.TraversalCount, "did not drop straight back through");

            // Walk off: once clear of the opening the hatch re-arms and opens again.
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(graph.IsMembraneSolid("Socket_D_01"), "re-armed");
            Assert.AreEqual(0f, motor.FeetPosition.y, PosTolerance, "on D's floor beside the hatch");
            Assert.AreEqual(1, Traversal.TraversalCount);
        }

        /// <summary>Playtest 2026-12-07: outside CONNECT the red door under the crosshair glows (frame lifted from
        /// Signal Red towards Ivory); a fixed door does not, and CONNECT's own blink takes over once C is pressed.</summary>
        [UnityTest]
        public IEnumerator IdleCrosshair_OnRedDoor_FrameGlows_FixedDoorAndConnectModeDoNot()
        {
            yield return LoadAndSettle();
            ConnectController connect = Connect;
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(ConnectMode.Idle, connect.Mode);
            Assert.AreEqual("Socket_A_01", connect.IdleHintSocket, "the red door straight ahead");
            var block = new MaterialPropertyBlock();
            Renderer frame = Graph.FrameRenderers("Socket_A_01").First();
            frame.GetPropertyBlock(block);
            Color c = block.GetColor("_BaseColor");
            Assert.Greater(c.g, NullSpacePalette.SignalRed.g + 0.05f, $"frame lifted towards Ivory ({c})");

            Motor.Teleport(new Vector3(0f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f)); // facing A_03 (west, Fixed)
            yield return WaitSeconds(0.2f);
            Assert.IsNull(connect.IdleHintSocket, "a fixed door gives no hint");
            frame.GetPropertyBlock(block);
            Assert.IsTrue(block.isEmpty, "the red door's frame is back to its own colour");

            Motor.Teleport(new Vector3(0f, 0f, 0f), Quaternion.identity);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual("Socket_A_01", connect.IdleHintSocket);
            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.SelectSource, connect.Mode);
            Assert.IsNull(connect.IdleHintSocket, "CONNECT's own highlight takes over");
        }

        [UnityTest]
        public IEnumerator ConnectFromFixedDoor_IsRejected()
        {
            yield return LoadAndSettle();
            Motor.Teleport(new Vector3(0f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f)); // facing A_03 (west, Fixed)
            yield return WaitSeconds(0.2f);
            string before = Graph.Graph.PartnerOf("Socket_A_03");

            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual("Socket_A_03", Connect.AimedSocket);
            yield return Tap(m_Keyboard.rKey);

            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode, "still choosing a source");
            Assert.AreEqual("FIXED DOOR: CANNOT BE RECONFIGURED", Object.FindAnyObjectByType<HUDController>().ToastText);
            Assert.AreEqual(before, Graph.Graph.PartnerOf("Socket_A_03"));

            yield return Tap(m_Keyboard.cKey);
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode, "C again leaves CONNECT");
        }

        [UnityTest]
        public IEnumerator RotateThenTraverse_CeilingDoorLeadsUprightIntoC()
        {
            ComfortSettings.Rotation = RotationComfort.Fast;
            yield return LoadAndSettle();
            PlayerMotor motor = Motor;
            RoomGraphManager graph = Graph;

            // Into B through the Fixed link A_03 → B_01.
            motor.Teleport(new Vector3(-2.5f, 0f, 0f), Quaternion.Euler(0f, -90f, 0f));
            yield return WaitSeconds(0.2f);
            yield return WalkUntilTraversed(3f);
            yield return WaitSeconds(0.4f);
            Assert.AreSame(graph.RoomOf("Socket_B_01"), graph.PlayerRoom, "in B");
            Assert.Greater(Vector3.Dot(motor.transform.forward, Vector3.forward), 0.999f, "B_01 faces south: facing north");

            motor.Teleport(new Vector3(0f, 0f, 23f), Quaternion.identity); // onto the safety band
            yield return WaitSeconds(0.3f);
            graph.Graph.Discover("Socket_C_01");
            Assert.IsTrue(graph.TryConnect("Socket_B_02", "Socket_C_01").Succeeded);
            var rotation = Object.FindAnyObjectByType<RoomRotationController>();
            Assert.IsTrue(rotation.RotateNow(+1), $"rotate rejected: {rotation.LastRejection}");
            while (rotation.Mode != RotateMode.Idle) yield return null;
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(DoorClass.LowWall, graph.FrameOf("Socket_B_02").Class, "ceiling door now at the foot of the north wall");

            yield return WalkUntilTraversed(4f, 2);
            Assert.IsTrue(Traversal.LastResult.Compatible);
            Assert.Greater(Vector3.Dot(motor.transform.forward, Vector3.right), 0.999f, "facing into C");
            Assert.Greater(motor.FeetPosition.x, 19.875f);

            yield return WaitSeconds(0.5f);
            Assert.AreSame(graph.RoomOf("Socket_C_01"), graph.PlayerRoom);
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(0f, motor.FeetPosition.y, PosTolerance);
            AssertNoOverlap(motor);
        }

        [UnityTest]
        public IEnumerator RotatedDoorSill_TinyApproachOffsets_PreserveWalkingSpeed()
        {
            ComfortSettings.Rotation = RotationComfort.Fast;
            yield return LoadAndSettle();
            PlayerMotor motor = Motor;
            RoomGraphManager graph = Graph;
            graph.Graph.Discover("Socket_B_02"); // TryConnect requires both endpoints to be discovered.
            graph.Graph.Discover("Socket_C_01");
            Assert.IsTrue(graph.TryConnect("Socket_B_02", "Socket_C_01").Succeeded);
            motor.Teleport(new Vector3(0f, 0f, 23f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            var rotation = Object.FindAnyObjectByType<RoomRotationController>();
            Assert.IsTrue(rotation.RotateNow(+1), $"rotate rejected: {rotation.LastRejection}");
            float end = RobotClock.Now + 4f;
            while (rotation.Mode != RotateMode.Idle && RobotClock.Now < end) yield return null;
            Assert.AreEqual(RotateMode.Idle, rotation.Mode);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(DoorClass.LowWall, graph.FrameOf("Socket_B_02").Class);

            DoorTraversalController traversal = Traversal;
            var input = motor.GetComponent<PlayerInputController>();
            bool traversalEnabled = traversal.enabled, inputEnabled = input.enabled, motorEnabled = motor.enabled;
            try
            {
                traversal.enabled = false;
                input.enabled = false;
                motor.enabled = false;
                for (int i = 0; i < 200; i++)
                {
                    motor.Teleport(new Vector3(0f, 0f, 25f + i * 4e-6f), Quaternion.identity);
                    motor.MoveInput = new Vector2(0f, 1f);
                    for (int step = 0; step < 30; step++) motor.Simulate(1f / 60f);
                    // Bound the loop so a motor stuck at the sill fails instead of hanging the runner.
                    for (int step = 0; motor.transform.position.z < 28.125f && step < 10000; step++)
                        motor.Simulate(0.0002f);
                    string context = $"offset i={i}, center={motor.transform.position:F7}, speed={motor.HorizontalSpeed:F5}";
                    Assert.GreaterOrEqual(motor.transform.position.z, 28.125f, context);
                    Assert.Greater(motor.HorizontalSpeed, 3.9f, context);
                }
            }
            finally
            {
                motor.ClearInput();
                motor.enabled = motorEnabled;
                input.enabled = inputEnabled;
                traversal.enabled = traversalEnabled;
            }
        }

        [UnityTest]
        public IEnumerator FloorHatchLinkedToCeilingHatch_IsAnEndlessShaftKeepingSpeed()
        {
            yield return LoadAndSettle();
            PlayerMotor motor = Motor;
            RoomGraphManager graph = Graph;
            motor.Teleport(new Vector3(-24f, 0f, 2f), Quaternion.identity);
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(graph.TryConnect("Socket_D_01", "Socket_D_02").Succeeded);
            Assert.IsTrue(graph.Graph.IsSealed("Socket_A_02"));

            motor.Teleport(new Vector3(-24f, 0.3f, 0f), Quaternion.identity);
            float end = Time.time + 4f;
            float fastest = 0f;
            while (Time.time < end)
            {
                yield return null;
                fastest = Mathf.Max(fastest, -motor.Velocity.y);
            }

            Assert.GreaterOrEqual(Traversal.TraversalCount, 3, "loops through the shaft");
            Assert.IsTrue(Traversal.LastResult.Compatible, "floor → ceiling keeps the fall (§2.5)");
            Assert.Greater(fastest, 15f, "speed builds past the 6 m/s wall-exit cap toward terminal");
            Assert.LessOrEqual(fastest, motor.Tuning.maxFallSpeed + 0.01f);
            Assert.AreEqual(-24f, motor.transform.position.x, 1.1f, "still in the shaft column");
            Assert.AreEqual(0f, motor.transform.position.z, 1.1f);
        }

        [UnityTest]
        public IEnumerator Tab_TogglesScannerWithRoomSocketsAndLinks()
        {
            yield return LoadAndSettle();
            var scanner = Object.FindAnyObjectByType<ScannerView>();
            Assert.IsFalse(scanner.IsVisible);

            yield return Tap(m_Keyboard.tabKey);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(scanner.IsVisible);
            StringAssert.Contains("ROOM_A", scanner.Text);
            StringAssert.Contains("A-1", scanner.Text);
            StringAssert.Contains("-> ?", scanner.Text, "partner not discovered yet");
            StringAssert.DoesNotContain("C-1", scanner.Text);

            yield return WalkUntilTraversed(3f);
            yield return WaitSeconds(0.3f);
            StringAssert.Contains("ROOM_C", scanner.Text);
            StringAssert.Contains("A-1 <-> C-1", scanner.Text, "link known once both ends are discovered");

            yield return Tap(m_Keyboard.tabKey);
            Assert.IsFalse(scanner.IsVisible);
        }
    }
}
