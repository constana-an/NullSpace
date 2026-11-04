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
    /// wall (clear width 1.4); Room_B interior x∈[-3,3] z∈[5.5,11.5]. Spawn feet at (0,0,-3.5) facing +Z.
    /// </summary>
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
            float end = Time.time + 4f;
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
        }
    }
}
