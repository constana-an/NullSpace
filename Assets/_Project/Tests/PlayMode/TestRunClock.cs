using System;
using System.Globalization;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Fixed-step game clock for the whole PlayMode run (Issue #35: the suite ran in real time and took ~110 min).
    /// With <c>NULLSPACE_TEST_FPS=60</c> in the environment every frame advances game time by exactly 1/60 s however
    /// long it really took (<see cref="Time.captureFramerate"/>), so a batch run plays as fast as the machine can step
    /// it, and a host stall no longer shows up as one huge game step. Time.timeScale is untouched, so pause (0) and
    /// resume (1) behave as in the game. Unset or 0 = real time, as before. <c>Tools/verify.sh</c> sets it.
    /// </summary>
    [SetUpFixture]
    public class TestRunClock
    {
        public const string EnvVar = "NULLSPACE_TEST_FPS";
        static int s_Saved;
        static int s_RunFps;

        /// <summary>
        /// Back to the run's clock. A test that forces its own step (Time.captureDeltaTime = 1/60) must call this when
        /// it is done instead of writing 0: writing 0 switched every later test of the run back to real time.
        /// </summary>
        public static void Restore() => Time.captureFramerate = s_RunFps;

        /// <summary>Game seconds per frame when the run is fixed-step; 0 in real time.</summary>
        public static float FixedStep => Time.captureFramerate > 0 ? 1f / Time.captureFramerate : 0f;

        [OneTimeSetUp]
        public void Begin()
        {
            s_Saved = Time.captureFramerate;
            s_RunFps = 0;
            string raw = Environment.GetEnvironmentVariable(EnvVar);
            if (int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int fps) && fps > 0)
            {
                s_RunFps = fps;
                Time.captureFramerate = fps;
                Debug.Log($"[TestRunClock] fixed step 1/{fps} s per frame ({EnvVar}={raw})");
            }
        }

        [OneTimeTearDown]
        public void End() => Time.captureFramerate = s_Saved;
    }
}
