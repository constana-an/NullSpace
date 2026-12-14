using System.Collections;
using System.Text;
using NullSpace.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Issues #29 (S10B, 2026-11-06): a capsule exactly touching a tray-frame bar (distance = radius) and walking along it
    /// into the bars' inner corner with ~8° of diagonal input once stalled completely (speed 0.07). The Level 06 tray that
    /// showed it is gone, so this rebuilds the shape in the greybox sandbox: two 0.2 m bars (below the 0.3 m step height)
    /// meeting at an inner corner on Room_A's floor. The player starts touching the first bar's face, walks along it with
    /// 8° into it, and must never stand still with input held: it slides along the bar and then gets over or along the
    /// bars at the corner (both are lower than a step), instead of wedging. The corner is on the room's west side
    /// (mirrored in x), clear of the sandbox's DebugToggle pillar at (2.5, 0, 0).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class TrayCornerSlidePlayTests
    {
        const string SceneName = "Sandbox_Greybox_01";   // Room_A interior x∈[-4,4] z∈[-5,5], floor y = 0
        const float BarHeight = 0.2f;
        const float BarThickness = 0.1f;
        const float Corner = 2.5f;                         // inner corner of the two bars at (-2.5, 2.5)
        const float InputAngle = 8f;
        const float WalkSeconds = 2.5f;
        const float StallSpeed = 0.2f;                     // below this with input held = stalled
        const float StallSeconds = 0.4f;

        [SetUp]
        public void SetUp() => Time.captureDeltaTime = 1f / 60f;

        [TearDown]
        public void TearDown() => TestRunClock.Restore();

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static GameObject Bar(string name, Vector3 min, Vector3 max)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.position = (min + max) * 0.5f;
            go.transform.localScale = max - min;
            return go;
        }

        /// <param name="alongX">true: walk along the bar parallel to X (north face) into the corner; false: along the
        /// bar parallel to Z (its east face).</param>
        /// <param name="barHeight">0.2 m (a tray frame, below the 0.3 m step: the player may step onto it) or 0.5 m (a
        /// wall-like bar: the player slides along it and may only stop once it reaches the corner).</param>
        IEnumerator WalkIntoCorner(bool alongX, float barHeight = BarHeight)
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            yield return WaitSeconds(0.8f);
            var motor = Object.FindAnyObjectByType<PlayerMotor>();
            Assert.IsNotNull(motor, "player motor");
            var input = motor.GetComponent<PlayerInputController>();
            Assert.IsNotNull(input, "input controller");
            input.enabled = false;
            motor.ClearInput();

            // Bar N runs along X with its south face at z = Corner; bar W runs along Z with its east face at x = -Corner.
            Bar("TrayBar_N", new Vector3(-Corner - BarThickness, 0f, Corner), new Vector3(3.5f, barHeight, Corner + BarThickness));
            Bar("TrayBar_W", new Vector3(-Corner - BarThickness, 0f, -3.5f), new Vector3(-Corner, barHeight, Corner + BarThickness));
            Physics.SyncTransforms();

            float radius = motor.Tuning.radius;
            // Exactly touching the face (distance = radius, the "initial overlap" case of CLAUDE.md), 4 m from the corner.
            Vector3 feet = alongX ? new Vector3(4f - Corner, 0f, Corner - radius) : new Vector3(radius - Corner, 0f, Corner - 4f);
            Vector3 along = alongX ? Vector3.left : Vector3.forward;
            Vector3 into = alongX ? Vector3.forward : Vector3.left;
            Vector3 heading = (along * Mathf.Cos(InputAngle * Mathf.Deg2Rad) + into * Mathf.Sin(InputAngle * Mathf.Deg2Rad)).normalized;
            motor.Teleport(feet, Quaternion.LookRotation(heading, Vector3.up));
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(motor.IsGrounded, $"grounded at the start, feet={motor.FeetPosition:F3}");

            var trace = new StringBuilder();
            float stalledFor = 0f, worstStall = 0f, t = 0f;
            Vector3 start = motor.FeetPosition;
            Vector3 stallAt = start;
            motor.MoveInput = Vector2.up;
            try
            {
                while (t < WalkSeconds)
                {
                    yield return null;
                    t += Time.deltaTime;
                    if (t < 0.3f) continue;                  // let it accelerate (20 m/s² → 4 m/s in 0.2 s)
                    float speed = motor.HorizontalSpeed;
                    // Against a bar it cannot climb, standing still in the corner itself is correct: count stalls only
                    // while the body is still short of the corner (distance along the bar to the far bar's face − radius).
                    float toCorner = Vector3.Dot(alongX ? new Vector3(-Corner, 0f, 0f) : new Vector3(0f, 0f, Corner), along)
                                     - Vector3.Dot(motor.FeetPosition, along) - radius;
                    bool canStop = barHeight > motor.Tuning.stepHeight && toCorner < 0.15f;
                    if (speed < StallSpeed && !canStop)
                    {
                        if (stalledFor == 0f) stallAt = motor.FeetPosition;
                        stalledFor += Time.deltaTime;
                        worstStall = Mathf.Max(worstStall, stalledFor);
                    }
                    else stalledFor = 0f;
                    if (trace.Length < 4000 && Mathf.Repeat(t, 0.1f) < Time.deltaTime)
                        trace.Append($"\n t={t:F2} feet={motor.FeetPosition:F3} v={motor.Velocity:F3} grounded={motor.IsGrounded}");
                }
            }
            finally
            {
                motor.ClearInput();
                input.enabled = true;
            }

            float travelled = Vector3.Dot(motor.FeetPosition - start, along);
            string context = $"alongX={alongX}, bar={barHeight:F2} m, start={start:F3}, end={motor.FeetPosition:F3}, travelled={travelled:F2} m, " +
                             $"longest stall={worstStall:F2} s at {stallAt:F3}{trace}";
            Debug.Log("[Issue29] " + context);
            Assert.Less(worstStall, StallSeconds, "player stalled with input held (Issue #29): " + context);
            Assert.Greater(travelled, barHeight > motor.Tuning.stepHeight ? 4f - radius - 0.15f : 3f,
                "player did not slide along the bar to the corner: " + context);
        }

        [UnityTest] public IEnumerator AlongNorthBar_IntoInnerCorner_KeepsMoving() => WalkIntoCorner(alongX: true);
        [UnityTest] public IEnumerator AlongWestBar_IntoInnerCorner_KeepsMoving() => WalkIntoCorner(alongX: false);
        [UnityTest] public IEnumerator AlongNorthBar_TallBars_SlidesIntoCorner() => WalkIntoCorner(alongX: true, barHeight: 0.5f);
        [UnityTest] public IEnumerator AlongWestBar_TallBars_SlidesIntoCorner() => WalkIntoCorner(alongX: false, barHeight: 0.5f);
    }
}
