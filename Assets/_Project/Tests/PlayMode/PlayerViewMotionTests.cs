using System.Collections;
using NullSpace.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// "Walking, not gliding": checks that real input produces a stride rhythm in the camera, footstep sounds,
    /// a take-off/landing dip, and a smoothed (not popping) eye on steps — and that the comfort scale disables it.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class PlayerViewMotionTests : InputTestFixture
    {
        const string SceneName = "Sandbox_Greybox_01";

        Keyboard m_Keyboard;

        public override void Setup()
        {
            base.Setup();
            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            // Player settings live in the Editor PlayerPrefs (S6C): run against the shipped defaults.
            NullSpace.Core.GameSettings.ResetToDefaults(includeComfort: false);
        }

        static PlayerMotor Motor => Object.FindAnyObjectByType<PlayerMotor>();
        static PlayerViewMotion View => Object.FindAnyObjectByType<PlayerViewMotion>();

        static IEnumerator LoadSandbox()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return WaitSeconds(0.5f);
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        [UnityTest]
        public IEnumerator Walking_ProducesStrideBobAndFootsteps()
        {
            yield return LoadSandbox();
            PlayerMotor motor = Motor;
            PlayerViewMotion view = View;
            PlayerTuning tuning = motor.Tuning;
            var audio = motor.GetComponent<PlayerFootstepAudio>();
            float startZ = motor.FeetPosition.z;
            int startSteps = view.FootstepCount;

            Press(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f); // reach full speed and full bob weight
            float minY = float.MaxValue, maxY = float.MinValue, minX = float.MaxValue, maxX = float.MinValue;
            float end = Time.time + 1.2f;
            while (Time.time < end)
            {
                yield return null;
                minY = Mathf.Min(minY, view.Offset.y);
                maxY = Mathf.Max(maxY, view.Offset.y);
                minX = Mathf.Min(minX, view.Offset.x);
                maxX = Mathf.Max(maxX, view.Offset.x);
            }
            Release(m_Keyboard.wKey);
            yield return null;

            float walked = motor.FeetPosition.z - startZ;
            int steps = view.FootstepCount - startSteps;
            Assert.AreEqual(walked / tuning.stepLength, steps, 1.5f, "One footfall per step length");
            Assert.AreEqual(tuning.bobVerticalAmplitude, maxY - minY, tuning.bobVerticalAmplitude * 0.3f, "Vertical bob");
            Assert.Less(minX, -tuning.bobLateralAmplitude * 0.7f, "Sways left");
            Assert.Greater(maxX, tuning.bobLateralAmplitude * 0.7f, "Sways right");
            Assert.GreaterOrEqual(audio.PlayedCount, steps, "Every footfall makes a sound");
        }

        [UnityTest]
        public IEnumerator Stopping_ViewSettlesBackToRest()
        {
            yield return LoadSandbox();
            PlayerViewMotion view = View;

            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1f);
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.8f);

            Assert.Less(view.Offset.magnitude, 0.003f, "Eye back at rest height");
            Assert.Less(Mathf.Abs(view.Roll), 0.05f, "No leftover roll");
        }

        [UnityTest]
        public IEnumerator JumpAndLanding_DipTheViewThenRecover()
        {
            yield return LoadSandbox();
            PlayerMotor motor = Motor;
            PlayerViewMotion view = View;

            int landings = 0;
            float impact = 0f;
            motor.Landed += speed => { landings++; impact = speed; };

            Press(m_Keyboard.spaceKey);
            yield return null;
            Release(m_Keyboard.spaceKey);
            yield return null;
            yield return null;
            Assert.Less(view.DipOffset, 0f, "Take-off crouch");

            while (landings == 0) yield return null;
            float deepest = 0f;
            float end = Time.time + 0.4f; // time, not frames: batch-mode frames can be sub-millisecond
            while (Time.time < end)
            {
                deepest = Mathf.Min(deepest, view.DipOffset);
                yield return null;
            }
            yield return WaitSeconds(0.6f);

            float expected = Mathf.Min(impact * motor.Tuning.landingDipPerSpeed, motor.Tuning.maxLandingDip);
            Assert.Greater(impact, 3f, "Landed with real impact speed");
            Assert.AreEqual(-expected, deepest, expected * 0.35f, "Landing dip scales with impact");
            Assert.Less(Mathf.Abs(view.DipOffset), 0.002f, "Recovered");
        }

        [UnityTest]
        public IEnumerator StepUp_EyeRisesSmoothlyInsteadOfPopping()
        {
            yield return LoadSandbox();
            PlayerMotor motor = Motor;
            Camera camera = motor.GetComponentInChildren<Camera>();

            var step = GameObject.CreatePrimitive(PrimitiveType.Cube);
            step.transform.position = new Vector3(0f, 0.15f, -1.5f);
            step.transform.localScale = new Vector3(3f, 0.3f, 1f);
            Physics.SyncTransforms();

            // Turn bob off so only the step smoothing moves the eye vertically.
            float savedScale = motor.Tuning.viewBobScale;
            motor.Tuning.viewBobScale = 0f;
            try
            {
                float maxBodyJump = 0f, maxEyeJump = 0f;
                float lastBody = motor.transform.position.y, lastEye = camera.transform.position.y;
                Press(m_Keyboard.wKey);
                float end = Time.time + 1.2f;
                while (Time.time < end)
                {
                    yield return null;
                    maxBodyJump = Mathf.Max(maxBodyJump, motor.transform.position.y - lastBody);
                    maxEyeJump = Mathf.Max(maxEyeJump, camera.transform.position.y - lastEye);
                    lastBody = motor.transform.position.y;
                    lastEye = camera.transform.position.y;
                }
                Release(m_Keyboard.wKey);

                Assert.Greater(maxBodyJump, 0.15f, "The body itself pops up the step");
                Assert.Less(maxEyeJump, maxBodyJump * 0.6f, "The eye eases up instead");
            }
            finally
            {
                motor.Tuning.viewBobScale = savedScale;
            }
        }

        [UnityTest]
        public IEnumerator ComfortScaleZero_DisablesBobAndDip()
        {
            yield return LoadSandbox();
            PlayerMotor motor = Motor;
            PlayerViewMotion view = View;
            float savedScale = motor.Tuning.viewBobScale;
            motor.Tuning.viewBobScale = 0f;
            try
            {
                float maxOffset = 0f, maxRoll = 0f;
                string worst = "";
                Press(m_Keyboard.dKey); // strafe: would normally bob and roll
                Press(m_Keyboard.spaceKey);
                yield return null;
                Release(m_Keyboard.spaceKey);
                float end = Time.time + 1.5f;
                while (Time.time < end)
                {
                    yield return null;
                    if (view.Offset.magnitude > maxOffset)
                        worst = $"offset={view.Offset:F4} grounded={motor.IsGrounded} vUp={Vector3.Dot(motor.Velocity, motor.Up):F2} feetY={motor.FeetPosition.y:F3}";
                    maxOffset = Mathf.Max(maxOffset, view.Offset.magnitude);
                    maxRoll = Mathf.Max(maxRoll, Mathf.Abs(view.Roll));
                }
                Release(m_Keyboard.dKey);

                Assert.Less(maxOffset, 1e-4f, worst);
                Assert.Less(maxRoll, 1e-4f);
            }
            finally
            {
                motor.Tuning.viewBobScale = savedScale;
            }
        }
    }
}
