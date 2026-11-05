using System.Collections;
using NullSpace.Player;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Drives the real player rig in the generated sandbox through simulated keyboard/mouse devices
    /// (InputTestFixture), so the whole chain Input System → PlayerInputController → PlayerMotor is covered.
    ///
    /// Sandbox geometry (from Sandbox_Greybox_01.json): Room_A interior x∈[-4,4] z∈[-5,5]; door at x=0 on its north
    /// wall (2.2 m square opening); Room_B interior x∈[-3,3] z∈[5.5,11.5]. Spawn feet at (0,0,-3.5) facing +Z.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class PlayerMovementTests : InputTestFixture
    {
        const string SceneName = "Sandbox_Greybox_01";
        const float PosTolerance = 0.05f;

        Keyboard m_Keyboard;
        Mouse m_Mouse;

        public override void Setup()
        {
            base.Setup();
            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            m_Mouse = InputSystem.AddDevice<Mouse>();
            // Player settings live in the Editor PlayerPrefs (S6C): run against the shipped defaults.
            NullSpace.Core.GameSettings.ResetToDefaults(includeComfort: false);
        }

        static PlayerMotor Motor => Object.FindAnyObjectByType<PlayerMotor>();

        // The motor rests half a skin width away from surfaces.
        static float ContactOffset(PlayerMotor motor) => motor.Tuning.radius + motor.Tuning.skinWidth * 0.5f;

        IEnumerator LoadSandboxAndSettle()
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

        IEnumerator Hold(ButtonControl key, float seconds)
        {
            Press(key);
            yield return WaitSeconds(seconds);
            Release(key);
            yield return null;
        }

        [UnityTest]
        public IEnumerator HoldingForward_WalksThroughDoorFrameIntoRoomB()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            Assert.AreEqual(-3.5f, motor.FeetPosition.z, PosTolerance);

            bool crossedDoorway = false;
            float maxAbsX = 0f;
            Press(m_Keyboard.wKey);
            float end = Time.time + 5f;
            while (Time.time < end)
            {
                yield return null;
                Vector3 feet = motor.FeetPosition;
                maxAbsX = Mathf.Max(maxAbsX, Mathf.Abs(feet.x));
                if (feet.z > 5.0f && feet.z < 5.5f) crossedDoorway = true;
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);

            Vector3 final = motor.FeetPosition;
            Assert.IsTrue(crossedDoorway, "Player never passed through the door frame");
            Assert.Less(maxAbsX, PosTolerance, "Player drifted sideways");
            // Stopped by Room_B's far wall (inner face z = 11.5).
            Assert.AreEqual(11.5f - ContactOffset(motor), final.z, PosTolerance, "Final depth");
            Assert.AreEqual(0f, final.x, PosTolerance, "Final x");
            Assert.AreEqual(0f, final.y, PosTolerance, "Feet on the floor");
            Assert.IsTrue(motor.IsGrounded);
            Assert.Less(motor.Velocity.magnitude, 0.01f, "Came to rest");
        }

        [UnityTest]
        public IEnumerator StrafingRight_IsStoppedByEastWall()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;

            yield return Hold(m_Keyboard.dKey, 3f);
            yield return WaitSeconds(0.3f);

            Vector3 final = motor.FeetPosition;
            Assert.AreEqual(4f - ContactOffset(motor), final.x, PosTolerance);
            Assert.AreEqual(-3.5f, final.z, PosTolerance);
            Assert.IsTrue(motor.IsGrounded);
        }

        [UnityTest]
        public IEnumerator Jump_ReachesJumpHeightAndLands()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            float startY = motor.FeetPosition.y;

            Press(m_Keyboard.spaceKey);
            yield return null;
            Release(m_Keyboard.spaceKey);

            float peak = startY;
            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                yield return null;
                peak = Mathf.Max(peak, motor.FeetPosition.y);
            }

            Assert.AreEqual(motor.Tuning.jumpHeight, peak - startY, 0.15f, "Jump apex");
            Assert.IsTrue(motor.IsGrounded, "Landed");
            Assert.AreEqual(startY, motor.FeetPosition.y, PosTolerance);
        }

        [UnityTest]
        public IEnumerator MouseDelta_TurnsBodyBySensitivity()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            float before = motor.transform.eulerAngles.y;

            Set(m_Mouse.delta, new Vector2(100f, 0f), queueEventOnly: true);
            yield return WaitSeconds(0.2f);

            float turned = Mathf.DeltaAngle(before, motor.transform.eulerAngles.y);
            Assert.AreEqual(100f * motor.Tuning.mouseSensitivity, turned, 0.5f);
        }

        [UnityTest]
        public IEnumerator SideGravity_PlayerLandsOnWallAndWalksAlongIt()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;

            motor.GetComponent<PlayerGravity>().SetDown(Vector3.right);
            yield return WaitSeconds(2f);

            Assert.IsTrue(motor.IsGrounded, "Standing on the east wall");
            Assert.Less(Vector3.Angle(motor.Up, Vector3.left), 0.5f, "Body up follows gravity");
            Assert.AreEqual(4f, motor.FeetPosition.x, PosTolerance, "Feet on the wall's inner face");

            float startZ = motor.FeetPosition.z;
            yield return Hold(m_Keyboard.wKey, 1f);
            Assert.Greater(motor.FeetPosition.z - startZ, 2f, "Walked forward along the wall");
            Assert.AreEqual(4f, motor.FeetPosition.x, PosTolerance, "Stayed on the wall");
        }

        [UnityTest]
        public IEnumerator InteractKey_TogglesDeviceUnderCrosshair()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            var device = Object.FindAnyObjectByType<DebugToggleInteractable>();
            var interaction = motor.GetComponent<InteractionController>();

            // Stand 1.25 m in front of the pillar and look 30° down at it.
            motor.Teleport(new Vector3(2.5f, 0f, -1.5f), Quaternion.identity);
            motor.GetComponentInChildren<PlayerCamera>().SetPitch(30f);
            yield return WaitSeconds(0.2f);

            Assert.AreSame(device, interaction.CurrentTarget as DebugToggleInteractable, "Crosshair on the device");
            Assert.IsFalse(device.IsOn);

            Press(m_Keyboard.eKey);
            yield return null;
            Release(m_Keyboard.eKey);
            yield return null;

            Assert.IsTrue(device.IsOn, "E toggled the device");
            Assert.AreEqual("E", motor.GetComponent<PlayerInputController>().InteractLabel, "HUD key label comes from the binding");
        }

        static GameObject SpawnBlock(Vector3 bottomCentre, Vector3 size)
        {
            var block = GameObject.CreatePrimitive(PrimitiveType.Cube);
            block.transform.position = bottomCentre + Vector3.up * (size.y * 0.5f);
            block.transform.localScale = size;
            Physics.SyncTransforms();
            return block;
        }

        [UnityTest]
        public IEnumerator Walking_ClimbsStepWithinStepHeight()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            // 0.25 m step spanning z∈[-2,-1] in front of the spawn (baseline step height is 0.3 m).
            SpawnBlock(new Vector3(0f, 0f, -1.5f), new Vector3(3f, 0.25f, 1f));

            float peak = 0f;
            Press(m_Keyboard.wKey);
            float end = Time.time + 1.5f;
            while (Time.time < end)
            {
                yield return null;
                peak = Mathf.Max(peak, motor.FeetPosition.y);
            }
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);

            Assert.Greater(motor.FeetPosition.z, -0.5f, "Walked over the step");
            Assert.AreEqual(0.25f, peak, PosTolerance, "Stood on top of the step");
            Assert.AreEqual(0f, motor.FeetPosition.y, PosTolerance, "Stepped back down onto the floor");
            Assert.IsTrue(motor.IsGrounded);
        }

        [UnityTest]
        public IEnumerator Walking_UpAFullHeightStep_HasNoForwardPop()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            Transform eye = motor.GetComponentInChildren<Camera>().transform;
            // 0.3 m step (the maximum) spanning z∈[-2,-1].
            SpawnBlock(new Vector3(0f, 0f, -1.5f), new Vector3(3f, 0.3f, 1f));

            // The body still gets pushed ~0.18 m forward on the step that climbs the edge (that is what reliably
            // lands it on top), but the eye — what the player sees — never moves much faster than walking speed.
            float savedScale = motor.Tuning.viewBobScale;
            motor.Tuning.viewBobScale = 0f; // no lateral sway in the measurement
            float worstEye = 0f, worstBody = 0f, peak = 0f;
            try
            {
                Vector3 lastEye = eye.position, lastBody = motor.FeetPosition;
                Press(m_Keyboard.wKey);
                float end = Time.time + 1.5f;
                while (Time.time < end)
                {
                    yield return null;
                    float allowed = motor.Tuning.walkSpeed * Mathf.Min(Time.deltaTime, 0.1f);
                    worstEye = Mathf.Max(worstEye, Vector3.ProjectOnPlane(eye.position - lastEye, Vector3.up).magnitude - allowed);
                    worstBody = Mathf.Max(worstBody, Vector3.ProjectOnPlane(motor.FeetPosition - lastBody, Vector3.up).magnitude - allowed);
                    peak = Mathf.Max(peak, motor.FeetPosition.y);
                    lastEye = eye.position;
                    lastBody = motor.FeetPosition;
                }
                Release(m_Keyboard.wKey);
            }
            finally
            {
                motor.Tuning.viewBobScale = savedScale;
            }

            Assert.AreEqual(0.3f, peak, PosTolerance, "climbed the step");
            Assert.Greater(worstBody, 0.05f, "precondition: the body itself is pushed forward over the edge");
            Assert.Less(worstEye, 0.03f, "the eye does not jump forward");
        }

        [UnityTest]
        public IEnumerator Walking_IsBlockedByLedgeAboveStepHeight()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            // 0.5 m ledge: above step height, below jump height.
            SpawnBlock(new Vector3(0f, 0f, -1.5f), new Vector3(3f, 0.5f, 1f));

            yield return Hold(m_Keyboard.wKey, 1.5f);
            yield return WaitSeconds(0.3f);

            Assert.AreEqual(-2f - ContactOffset(motor), motor.FeetPosition.z, PosTolerance, "Stopped at the ledge face");
            Assert.AreEqual(0f, motor.FeetPosition.y, PosTolerance);
        }

        [UnityTest]
        public IEnumerator Jump_MountsOneMetreLedge()
        {
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            // GDD v1.1 §4.1: a 1.1 m jump apex must reach ledges and thresholds up to 1.0 m. Deep block so we stay on it.
            SpawnBlock(new Vector3(0f, 0f, -0.5f), new Vector3(3f, 1f, 3f));

            Press(m_Keyboard.wKey);
            yield return WaitSeconds(0.8f); // reach the face
            Press(m_Keyboard.spaceKey);
            yield return null;
            Release(m_Keyboard.spaceKey);
            yield return WaitSeconds(0.6f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);

            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(1f, motor.FeetPosition.y, PosTolerance, "Standing on top of the ledge");
        }

        [UnityTest]
        public IEnumerator GamepadLeftStick_MovesPlayer()
        {
            var gamepad = InputSystem.AddDevice<Gamepad>();
            yield return LoadSandboxAndSettle();
            PlayerMotor motor = Motor;
            float startZ = motor.FeetPosition.z;

            Set(gamepad.leftStick, new Vector2(0f, 1f));
            yield return WaitSeconds(1f);
            Set(gamepad.leftStick, Vector2.zero);
            yield return WaitSeconds(0.3f);

            Assert.Greater(motor.FeetPosition.z - startZ, 3f, "Stick forward walks forward");
            Assert.AreEqual(PlayerInputController.GamepadScheme, motor.GetComponent<PlayerInputController>().ActiveScheme);
        }
    }
}
