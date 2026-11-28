using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Ch6 §2.4b (W2p) player sliding on ice: invariants N1–N6. The motor is stepped directly with a fixed dt on a course
    /// built in code (the component is disabled so Update never runs), so every run is bit-for-bit repeatable.
    /// </summary>
    public class PlayerIceMotionTests
    {
        const float Dt = 1f / 60f;
        static readonly Vector3 Origin = new Vector3(500f, 0f, 500f);
        const string ReferencePath = "Assets/_Project/Tests/PlayMode/Data/PlayerTrajectory_N4.txt";

        readonly List<GameObject> m_Objects = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in m_Objects) if (go != null) Object.DestroyImmediate(go);
            m_Objects.Clear();
            Physics.SyncTransforms();
        }

        // ---- course ----------------------------------------------------------------------------------------------

        GameObject Block(string name, Vector3 center, Vector3 size, Quaternion? rotation = null)
        {
            var go = new GameObject(name);
            go.transform.SetPositionAndRotation(Origin + center, rotation ?? Quaternion.identity);
            go.AddComponent<BoxCollider>().size = size;
            m_Objects.Add(go);
            return go;
        }

        IceSurface Ice(Vector3 center, Vector2 size)
        {
            var go = new GameObject("IceSurface_Test");
            go.transform.position = Origin + center;
            var ice = go.AddComponent<IceSurface>();
            ice.Configure("Test", size);
            m_Objects.Add(go);
            return ice;
        }

        /// <summary>Floor top y = 0; a 0.3 m step (z 3..5); a 1 m platform (x 5..7, z −1..1); a wall (face z = 9.5); a ramp.</summary>
        void BuildCourse()
        {
            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f));
            Block("Step", new Vector3(0f, 0.15f, 4f), new Vector3(6f, 0.3f, 2f));
            Block("Platform", new Vector3(6f, 0.5f, 0f), new Vector3(2f, 1f, 2f));
            Block("Wall", new Vector3(0f, 2f, 10f), new Vector3(30f, 4f, 1f));
            Block("Ramp", new Vector3(-6f, 0f, 2f), new Vector3(3f, 0.4f, 6f), Quaternion.AngleAxis(-15f, Vector3.right));
            Physics.SyncTransforms();
        }

        PlayerMotor Rig(Vector3 feet, float yaw = 0f)
        {
            var go = new GameObject("Player_IceTest");
            m_Objects.Add(go);
            var gravity = go.AddComponent<PlayerGravity>();
            var motor = go.AddComponent<PlayerMotor>();
            motor.enabled = false; // stepped by the test
            PlayerTuning tuning = LoadTuning();
            gravity.Tuning = tuning;
            motor.Tuning = tuning;
            motor.ApplyCapsuleDimensions();
            motor.Teleport(Origin + feet, Quaternion.Euler(0f, yaw, 0f));
            Step(motor, 0.3f, Vector2.zero); // settle onto the floor
            Assert.IsTrue(motor.IsGrounded, "rig starts grounded");
            return motor;
        }

        static PlayerTuning LoadTuning()
        {
#if UNITY_EDITOR
            var asset = UnityEditor.AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_Project/ScriptableObjects/SO_Player_Default.asset");
            if (asset != null) return Object.Instantiate(asset);
#endif
            return ScriptableObject.CreateInstance<PlayerTuning>();
        }

        static void Step(PlayerMotor motor, float seconds, Vector2 move, Action<PlayerMotor> each = null)
        {
            int steps = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < steps; i++)
            {
                motor.MoveInput = move;
                motor.Simulate(Dt);
                each?.Invoke(motor);
            }
        }

        static float Horizontal(PlayerMotor m) => Vector3.ProjectOnPlane(m.Velocity, m.Up).magnitude;
        static float Vertical(PlayerMotor m) => Vector3.Dot(m.Velocity, m.Up);

        // ---- N4: no ice → identical trajectory ---------------------------------------------------------------------

        struct Segment
        {
            public float Seconds, Yaw;
            public Vector2 Move;
            public bool Jump;
            public Segment(float seconds, float yaw, Vector2 move, bool jump = false) { Seconds = seconds; Yaw = yaw; Move = move; Jump = jump; }
        }

        static readonly Segment[] N4Script =
        {
            new Segment(0.3f, 0f, Vector2.zero),
            new Segment(2.0f, 0f, new Vector2(0f, 1f)),            // up the 0.3 m step and off it
            new Segment(0.5f, 0f, Vector2.zero),                   // ground stop
            new Segment(1.2f, 0f, new Vector2(0f, 1f), true),      // running jump, landing
            new Segment(1.5f, 0f, new Vector2(0.7f, 0.7f)),        // diagonal into the wall: slide along it
            new Segment(0.6f, 0f, Vector2.zero),
            new Segment(2.0f, 180f, new Vector2(0f, 1f)),          // back over the step (up, then down)
            new Segment(0.4f, 90f, Vector2.zero),
            new Segment(1.5f, 90f, new Vector2(0f, 1f), true),     // jump toward the 1 m platform
            new Segment(1.5f, 135f, new Vector2(-0.4f, 1f)),
            new Segment(1.0f, 270f, new Vector2(0f, 1f), true),
            new Segment(1.0f, 0f, Vector2.zero),
        };

        static string Bits(float f) => BitConverter.ToInt32(BitConverter.GetBytes(f), 0).ToString("x8");

        string RecordN4Trajectory()
        {
            BuildCourse();
            PlayerMotor motor = Rig(new Vector3(0f, 0f, -4f));
            int jumps = 0, landings = 0;
            motor.Jumped += () => jumps++;
            motor.Landed += _ => landings++;
            var sb = new StringBuilder();
            int frame = 0;
            foreach (Segment segment in N4Script)
            {
                motor.transform.rotation = Quaternion.Euler(0f, segment.Yaw, 0f);
                if (segment.Jump) motor.RequestJump();
                Step(motor, segment.Seconds, segment.Move, m =>
                {
                    Vector3 p = m.transform.position - Origin, v = m.Velocity;
                    sb.Append(frame++).Append(' ')
                        .Append(Bits(p.x)).Append(' ').Append(Bits(p.y)).Append(' ').Append(Bits(p.z)).Append(' ')
                        .Append(Bits(v.x)).Append(' ').Append(Bits(v.y)).Append(' ').Append(Bits(v.z)).Append(' ')
                        .Append(m.IsGrounded ? 'G' : 'A').Append(' ').Append(jumps).Append(' ').Append(landings)
                        .Append("  # ").Append(p.x.ToString("0.000")).Append(',').Append(p.y.ToString("0.000")).Append(',')
                        .Append(p.z.ToString("0.000")).Append('\n');
                });
            }
            return sb.ToString();
        }

        /// <summary>
        /// N4: a level with no IceSurface walks the exact same trajectory as before W2p (reference recorded on a11df21 with
        /// NULLSPACE_N4_RECORD=1). Compared bit for bit, frame by frame: positions, velocities, grounded, jump/land events.
        /// </summary>
        [UnityTest]
        public IEnumerator N4_NoIce_TrajectoryFrameIdenticalToBaseline()
        {
            yield return null;
            Assert.AreEqual(0, IceSurfaces.All.Count, "no ice registered");
            string actual = RecordN4Trajectory();
            if (Environment.GetEnvironmentVariable("NULLSPACE_N4_RECORD") == "1")
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ReferencePath));
                File.WriteAllText(ReferencePath, actual);
                Assert.Inconclusive("recorded " + ReferencePath);
            }
            Assert.IsTrue(File.Exists(ReferencePath), "reference trajectory missing: " + ReferencePath);
            string[] expected = File.ReadAllText(ReferencePath).Split('\n');
            string[] got = actual.Split('\n');
            for (int i = 0; i < Mathf.Min(expected.Length, got.Length); i++)
                Assert.AreEqual(expected[i], got[i], $"first difference at frame {i}");
            Assert.AreEqual(expected.Length, got.Length, "frame count");
        }

        // ---- helpers for the ice tests -----------------------------------------------------------------------------

        /// <summary>A large floor (top y = 0) entirely covered by ice.</summary>
        void BuildIceField(float size = 100f)
        {
            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(size, 1f, size));
            Ice(Vector3.zero, new Vector2(size, size));
            Physics.SyncTransforms();
        }

        /// <summary>Gives the grounded rig a horizontal velocity, then steps once so it is grounded with it.</summary>
        static void Launch(PlayerMotor motor, Vector3 horizontalVelocity)
        {
            motor.Place(motor.transform.position, motor.transform.rotation, horizontalVelocity);
            Step(motor, Dt, Vector2.zero);
            Assert.IsTrue(motor.IsGrounded, "grounded after launch");
        }

        // ---- tuning ----------------------------------------------------------------------------------------------

        [Test]
        public void Tuning_IceDefaults_AndMinimumAcceleration()
        {
            PlayerTuning tuning = LoadTuning();
            Assert.AreEqual(4f, tuning.iceAcceleration, "SO_Player_Default iceAcceleration (contract §2.4b)");
            Assert.AreEqual(1.5f, tuning.iceDeceleration, "SO_Player_Default iceDeceleration");
            tuning.iceAcceleration = 0f;
            tuning.iceDeceleration = -1f;
            Assert.AreEqual(PlayerTuning.MinIceAcceleration, tuning.IceAcceleration, "N5: never below 0.5");
            Assert.AreEqual(0.5f, PlayerTuning.MinIceAcceleration);
            Assert.AreEqual(0f, tuning.IceDeceleration);
            Object.DestroyImmediate(tuning);
        }

        // ---- N1 ----------------------------------------------------------------------------------------------------

        struct VerticalSample { public float Vy, Y; public bool Grounded; }

        List<VerticalSample> RunVerticalScript(bool ice)
        {
            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(60f, 1f, 60f));
            if (ice) Ice(Vector3.zero, new Vector2(60f, 60f));
            Physics.SyncTransforms();
            PlayerMotor motor = Rig(new Vector3(0f, 0f, -10f));
            var samples = new List<VerticalSample>();
            Action<PlayerMotor> record = m => samples.Add(new VerticalSample
                { Vy = Vertical(m), Y = m.transform.position.y, Grounded = m.IsGrounded });
            Step(motor, 1f, new Vector2(0f, 1f), record);        // walk (on ice: still accelerating)
            motor.RequestJump();
            Step(motor, 1.2f, new Vector2(0f, 1f), record);      // running jump + landing
            Step(motor, 0.5f, Vector2.zero, record);              // release (on ice: still gliding)
            motor.RequestJump();
            Step(motor, 1.2f, Vector2.zero, record);              // standing / gliding jump + landing
            Step(motor, 1f, new Vector2(1f, 0f), record);
            if (ice) Assert.IsTrue(motor.OnIce, "ice run ends on ice");
            else Assert.IsFalse(motor.OnIce);
            TearDown();
            return samples;
        }

        /// <summary>N1: ice never changes vertical velocity: walk / jump / land on ice gives the same vertical sequence as the same floor without ice.</summary>
        [UnityTest]
        public IEnumerator N1_Ice_DoesNotChangeVerticalMotion()
        {
            yield return null;
            List<VerticalSample> wood = RunVerticalScript(false);
            List<VerticalSample> ice = RunVerticalScript(true);
            Assert.AreEqual(wood.Count, ice.Count);
            int airborne = 0;
            for (int i = 0; i < wood.Count; i++)
            {
                Assert.AreEqual(wood[i].Grounded, ice[i].Grounded, $"grounded at step {i}");
                Assert.AreEqual(wood[i].Vy, ice[i].Vy, 1e-4f, $"vertical speed at step {i}");
                Assert.AreEqual(wood[i].Y, ice[i].Y, 1e-4f, $"height at step {i}");
                if (!wood[i].Grounded) airborne++;
            }
            Assert.Greater(airborne, 60, "the script jumped twice");
        }

        // ---- N2 ----------------------------------------------------------------------------------------------------

        /// <summary>N2: with no input on ice the horizontal speed never grows and drops by exactly iceDeceleration·dt per step, to 0.</summary>
        [UnityTest]
        public IEnumerator N2_NoInputOnIce_DeceleratesAtIceRate()
        {
            yield return null;
            BuildIceField();
            PlayerMotor motor = Rig(new Vector3(0f, 0f, -20f));
            Launch(motor, new Vector3(0f, 0f, 4f));
            float decel = motor.Tuning.iceDeceleration * Dt;
            float previous = Horizontal(motor);
            Vector3 start = motor.FeetPosition;
            Assert.Greater(previous, 3.9f, "launch speed kept on landing");
            int steps = 0;
            while (previous > 0f && steps++ < 600)
            {
                // ClearInput is what every "not reading input" state calls: it must not touch velocity (§2.4b).
                motor.ClearInput();
                motor.Simulate(Dt);
                float now = Horizontal(motor);
                Assert.IsTrue(motor.OnIce, $"on ice at step {steps}");
                Assert.LessOrEqual(now, previous + 1e-6f, $"monotonic at step {steps}");
                Assert.AreEqual(Mathf.Min(previous, decel), previous - now, 1e-4f, $"drop per step at {steps}");
                Assert.AreEqual(0f, Vertical(motor), 0f, "no vertical speed");
                previous = now;
            }
            Assert.AreEqual(0f, previous, "came to rest");
            float expected = 4f * 4f / (2f * motor.Tuning.iceDeceleration); // ≈ 5.33 m
            Assert.AreEqual(expected, Vector3.Distance(start, motor.FeetPosition), 0.15f, "glide distance");
            Assert.AreEqual(4f / motor.Tuning.iceDeceleration, steps * Dt, 0.05f, "glide time");
        }

        // ---- N3 ----------------------------------------------------------------------------------------------------

        /// <summary>N3: holding input on ice the speed stays ≤ max(entry, walkSpeed) and converges to wish·walkSpeed.</summary>
        [UnityTest]
        public IEnumerator N3_InputOnIce_BoundedAndConvergesToWalk([Values(0f, 2f, 8f)] float entryForward,
            [Values(0f, 6f)] float entrySideways)
        {
            yield return null;
            BuildIceField(160f);
            PlayerMotor motor = Rig(new Vector3(-30f, 0f, -60f));
            Vector3 entry = new Vector3(entrySideways, 0f, entryForward);
            if (entry.sqrMagnitude > 0f) Launch(motor, entry);
            float bound = Mathf.Max(entry.magnitude, motor.Tuning.walkSpeed) + 1e-4f;
            Vector3 target = Vector3.forward * motor.Tuning.walkSpeed;
            float previousError = (Vector3.ProjectOnPlane(motor.Velocity, Vector3.up) - target).magnitude;
            float accel = motor.Tuning.iceAcceleration * Dt;
            Step(motor, 4f, new Vector2(0f, 1f), m =>
            {
                Assert.IsTrue(m.OnIce);
                Assert.LessOrEqual(Horizontal(m), bound, "never faster than entry or walk speed");
                float error = (Vector3.ProjectOnPlane(m.Velocity, Vector3.up) - target).magnitude;
                Assert.LessOrEqual(error, previousError + 1e-4f, "approaches the wish velocity");
                Assert.AreEqual(Mathf.Min(previousError, accel), previousError - error, 1e-3f, "at iceAcceleration");
                previousError = error;
            });
            Assert.Less(previousError, 1e-3f, "converged to wish · walkSpeed");
        }

        // ---- N5 ----------------------------------------------------------------------------------------------------

        /// <summary>N5: from any entry speed ≤ 8 m/s, holding the opposite direction stops the slide in finite time.</summary>
        [UnityTest]
        public IEnumerator N5_IceAlwaysControllable([Values(2f, 4f, 8f)] float entry, [Values(false, true)] bool minimumAccel)
        {
            yield return null;
            BuildIceField(160f);
            PlayerMotor motor = Rig(new Vector3(0f, 0f, -70f));
            if (minimumAccel) motor.Tuning.iceAcceleration = 0f; // validated up to MinIceAcceleration
            float accel = minimumAccel ? PlayerTuning.MinIceAcceleration : motor.Tuning.iceAcceleration;
            Launch(motor, new Vector3(0f, 0f, entry));
            float limit = entry / accel + 0.2f;
            float elapsed = 0f;
            while (Vector3.Dot(motor.Velocity, Vector3.forward) > 0f && elapsed < limit + 1f)
            {
                Step(motor, Dt, new Vector2(0f, -1f));
                elapsed += Dt;
                Assert.IsTrue(motor.OnIce);
            }
            Assert.LessOrEqual(elapsed, limit, "stopped (forward speed ≤ 0) in time");
        }

        // ---- N6 (pure-motor parts) + wall -------------------------------------------------------------------------

        /// <summary>N6 step-up: gliding into a 0.3 m step climbs it unchanged; an icy top keeps the slide going.</summary>
        [UnityTest]
        public IEnumerator N6_StepUpWhileGliding_KeepsSlidingOnIcyTop()
        {
            yield return null;
            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f));
            Block("Step", new Vector3(0f, 0.15f, 4f), new Vector3(6f, 0.3f, 4f)); // z 2..6, top 0.3
            Ice(Vector3.zero, new Vector2(30f, 30f));
            Ice(new Vector3(0f, 0.3f, 4f), new Vector2(6f, 4f));
            Physics.SyncTransforms();
            PlayerMotor motor = Rig(new Vector3(0f, 0f, -1f));
            Launch(motor, new Vector3(0f, 0f, 4f));
            bool climbed = false;
            float speedOnTop = -1f;
            Step(motor, 2.5f, Vector2.zero, m =>
            {
                Assert.LessOrEqual(Vertical(m), 1e-4f, "a step never launches the body");
                if (!climbed && m.IsGrounded && Mathf.Abs(m.FeetPosition.y - 0.3f) < 0.03f)
                {
                    climbed = true;
                    speedOnTop = Horizontal(m);
                    Assert.IsTrue(m.OnIce, "the step top is ice");
                }
            });
            Assert.IsTrue(climbed, "climbed the step");
            Assert.Greater(speedOnTop, 2f, "kept gliding speed over the step");
            Assert.Greater(motor.FeetPosition.z - Origin.z, 3f, "kept gliding on the icy top");
        }

        /// <summary>Wall contact is unchanged on ice: the into-wall part is removed, the along-wall part kept, no bounce.</summary>
        [UnityTest]
        public IEnumerator Ice_WallContact_SlidesAlongWithoutBounce()
        {
            yield return null;
            BuildIceField(40f);
            Block("Wall", new Vector3(0f, 2f, 3f), new Vector3(40f, 4f, 1f)); // face z = 2.5
            Physics.SyncTransforms();
            PlayerMotor motor = Rig(new Vector3(0f, 0f, 0f));
            Launch(motor, new Vector3(3f, 0f, 3f));
            bool touched = false;
            Step(motor, 1.5f, Vector2.zero, m =>
            {
                Assert.LessOrEqual(m.Velocity.z, 3f + 1e-4f);
                if (m.FeetPosition.z - Origin.z > 2.5f - m.Tuning.radius - 0.02f) touched = true;
                if (touched)
                {
                    Assert.GreaterOrEqual(m.Velocity.z, -1e-4f, "no bounce off the wall");
                    Assert.Greater(m.Velocity.x, 0.5f, "along-wall speed kept");
                }
            });
            Assert.IsTrue(touched, "reached the wall");
        }

        /// <summary>Landing on ice keeps the horizontal speed; landing on a plain floor stops as before.</summary>
        [UnityTest]
        public IEnumerator Landing_OnIceKeepsSpeed_OffIceStops()
        {
            yield return null;
            Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(30f, 1f, 30f));
            Ice(new Vector3(0f, 0f, -5f), new Vector2(30f, 10f)); // z −10..0 ice, z > 0 plain
            Physics.SyncTransforms();
            PlayerMotor motor = Rig(new Vector3(0f, 0f, -8f));
            Step(motor, 1.2f, new Vector2(0f, 1f));
            Assert.AreEqual(4f, Horizontal(motor), 1e-3f, "full speed on ice");
            motor.RequestJump();
            Step(motor, 0.4f, Vector2.zero);
            Assert.IsFalse(motor.IsGrounded, "airborne");
            float landedSpeed = -1f;
            Step(motor, 0.7f, Vector2.zero, m => { if (landedSpeed < 0f && m.IsGrounded) landedSpeed = Horizontal(m); });
            Assert.IsTrue(motor.OnIce, $"landed on the ice at z {motor.FeetPosition.z - Origin.z:0.00}");
            // The landing step already probes the ground at its start, so it brakes once at the ice rate.
            Assert.AreEqual(4f - motor.Tuning.iceDeceleration * Dt, landedSpeed, 1e-3f, "air keeps the speed, landing on ice keeps it");
            float glide = Horizontal(motor);
            Step(motor, 0.2f, Vector2.zero);
            Assert.AreEqual(glide - 0.2f * motor.Tuning.iceDeceleration, Horizontal(motor), 0.02f, "then glides at ice rate");
            // Glide off the ice onto the plain floor: stops at groundDeceleration within a few steps.
            Step(motor, 2f, new Vector2(0f, 1f));
            Assert.IsFalse(motor.OnIce, "now off the ice");
            float speed = Horizontal(motor);
            Step(motor, 0.2f, Vector2.zero);
            Assert.AreEqual(0f, Horizontal(motor), 1e-4f, $"plain floor stops in 0.2 s from {speed:0.00} m/s");
        }
    }

    /// <summary>
    /// Ch6 §2.4b / §2.5 in a generated level (Sandbox_Objects_01): ice surfaces are added at runtime (no level JSON change).
    /// Room_E (z −4..4) North door ↔ Room_R (8 m cube at z 10..18, rotatable about X, box at (−2.5, 0.5, 16)).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class PlayerIceScenePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Objects_01";
        static readonly float WallThickness = new RoomLayout().wallThickness;

        readonly List<string> m_Logs = new List<string>();
        void OnLog(string message, string stack, LogType type) => m_Logs.Add(message);

        public override void Setup()
        {
            base.Setup();
            m_Logs.Clear();
            Application.logMessageReceived += OnLog;
        }

        public override void TearDown()
        {
            Application.logMessageReceived -= OnLog;
            Time.timeScale = 1f;
            base.TearDown();
        }

        static RoomShell Shell(string roomId)
        {
            foreach (RoomShell shell in Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None))
                if (shell.RoomId == roomId) return shell;
            Assert.Fail("no room " + roomId);
            return null;
        }

        /// <summary>An ice patch on a room's floor, parented to its shell (so it turns with ROTATE), world centre on the floor.</summary>
        static IceSurface AddIce(string roomId, Vector3 worldCenter, Vector2 size)
        {
            RoomShell shell = Shell(roomId);
            var go = new GameObject(IceSurface.ObjectPrefix + "Test_" + roomId);
            go.transform.SetParent(shell.transform, false);
            go.transform.position = worldCenter;
            var ice = go.AddComponent<IceSurface>();
            ice.Configure("Test_" + roomId, size);
            return ice;
        }

        static IEnumerator PlaceGliding(Vector3 feet, Vector3 velocity)
        {
            Motor.Teleport(feet, Quaternion.LookRotation(Vector3.forward));
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Motor.Place(Motor.transform.position, Motor.transform.rotation, velocity);
            yield return null;
            yield return null;
        }

        /// <summary>§2.5: ROTATE is refused while the player slides on ice (on Q), HUD names it, and works once stopped.</summary>
        [UnityTest]
        public IEnumerator Rotate_WhileSliding_RejectedPlayerSliding_ThenAllowed()
        {
            yield return LoadAndSettle();
            AddIce("Room_R", new Vector3(0f, 0f, 14f), new Vector2(8f, 8f));
            yield return PlaceGliding(new Vector3(-2f, 0f, 13.5f), new Vector3(2f, 0f, 0f));
            Assert.IsTrue(Motor.OnIce, "on ice");
            Assert.Greater(Motor.HorizontalSpeed, 1.5f, "gliding");
            var view = Motor.GetComponentInChildren<PlayerViewMotion>();
            int footsteps = view.FootstepCount;

            Assert.IsFalse(Rotation.TryEnterPreview(), "Q while sliding");
            Assert.AreEqual(RotationRejection.PlayerSliding, Rotation.LastRejection);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.AreEqual(UiText.Get("rotate.reject.playerSliding"), HUDController.RejectionText(RotationRejection.PlayerSliding));
            Assert.AreEqual(UiText.Get("rotate.reject.sliding"), HUDController.RejectionText(RotationRejection.BodySliding));
            Assert.IsTrue(m_Logs.Exists(l => l.Contains("rotate") && l.Contains("reason=PlayerSliding")), "playtest log");

            // Pause (timeScale 0): the glide freezes.
            Time.timeScale = 0f;
            Vector3 frozen = Motor.FeetPosition;
            for (int i = 0; i < 10; i++) yield return null;
            Assert.Less(Vector3.Distance(frozen, Motor.FeetPosition), 1e-5f, "no motion while paused");
            Time.timeScale = 1f;

            yield return WaitUntil(() => Motor.HorizontalSpeed <= RoomRotationTransaction.PlayerSlideThreshold, 3f);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(0f, Motor.HorizontalSpeed, 1e-4f, "glided to rest");
            Assert.AreEqual(footsteps, view.FootstepCount, "no footsteps while gliding without input");
            Assert.IsFalse(m_Logs.Exists(l => l.Contains("[Playtest] input drift")), "drift probe silent on ice");
            Assert.IsTrue(m_Logs.Exists(l => l.Contains("[Playtest] input slide speed=")), "slide logged");

            Assert.IsTrue(Rotation.TryEnterPreview(), $"Q once stopped (rejection {Rotation.LastRejection})");
            Rotation.Cancel();
        }

        /// <summary>§2.4b input hygiene: a "not reading input" state (input controller disabled) keeps decelerating at the ice rate.</summary>
        [UnityTest]
        public IEnumerator SuspendedInput_KeepsGlidingAtIceRate()
        {
            yield return LoadAndSettle();
            AddIce("Room_R", new Vector3(0f, 0f, 14f), new Vector2(8f, 8f));
            yield return PlaceGliding(new Vector3(-2f, 0f, 13.5f), new Vector3(3f, 0f, 0f));
            var input = Motor.GetComponent<PlayerInputController>();
            input.enabled = false; // Suspend("disabled") → ClearInput
            float before = Motor.HorizontalSpeed, t0 = RobotTime;
            yield return WaitSeconds(0.5f);
            float expected = before - Motor.Tuning.iceDeceleration * (RobotTime - t0);
            Assert.AreEqual(expected, Motor.HorizontalSpeed, 0.1f, "still gliding, at iceDeceleration");
            input.enabled = true;
        }

        /// <summary>N6 traversal: gliding through a seamless door carries the speed; the slide continues on the exit side's ice.</summary>
        [UnityTest]
        public IEnumerator N6_SeamlessTraversal_CarriesGlide()
        {
            yield return LoadAndSettle();
            // Ice runs on through the door sill (the floor inside the wall's thickness), or the sill's plain floor
            // brakes the glide at groundDeceleration for a few frames.
            AddIce("Room_E", new Vector3(0f, 0f, 2.75f), new Vector2(6f, 3.5f));  // z 1..4.5
            AddIce("Room_R", new Vector3(0f, 0f, 12.75f), new Vector2(8f, 6.5f)); // z 9.5..16
            int seamless = Traversal.SeamlessPassCount;
            yield return PlaceGliding(new Vector3(0f, 0f, 1.5f), new Vector3(0f, 0f, 4f));
            float peakAfter = 0f;
            yield return WaitUntil(() =>
            {
                if (Traversal.SeamlessPassCount > seamless && peakAfter == 0f) peakAfter = Motor.HorizontalSpeed;
                return Traversal.SeamlessPassCount > seamless && Motor.HorizontalSpeed == 0f;
            }, 4f);
            Assert.AreEqual(seamless + 1, Traversal.SeamlessPassCount, "one seamless pass");
            Assert.AreEqual("Room_R", RoomName);
            // v at the door ≈ √(16 − 2·1.5·2.5) ≈ 2.9 m/s, carried across.
            Assert.Greater(peakAfter, 2.5f, "speed carried through the door");
            float glide = 4f * 4f / (2f * Motor.Tuning.iceDeceleration);
            // Door mapping: E's socket plane (z = 4 + t/2) onto R's (z = 10 − t/2), so R z = E z + 6 − t.
            float t = WallThickness;
            Assert.AreEqual(1.5f + glide + 6f - t, Motor.FeetPosition.z, 0.25f, "stopped where an uninterrupted glide would");
        }

        /// <summary>N6 push: pushing a box on ice still works (TryPush along the room axis); the player keeps up at ice rates.</summary>
        [UnityTest]
        public IEnumerator N6_PushBoxOnIce()
        {
            yield return LoadAndSettle();
            AddIce("Room_R", new Vector3(0f, 0f, 14f), new Vector2(8f, 8f));
            MovableBody box = GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
            Vector3 boxStart = box.transform.position;
            Motor.Teleport(new Vector3(boxStart.x, 0f, 14.2f), Quaternion.LookRotation(Vector3.forward));
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            var input = Motor.GetComponent<PlayerInputController>();
            input.enabled = false;
            bool onIce = false;
            float end = RobotTime + 2f;
            while (RobotTime < end)
            {
                Motor.MoveInput = new Vector2(0f, 1f);
                onIce |= Motor.OnIce;
                yield return null;
            }
            Motor.MoveInput = Vector2.zero;
            input.enabled = true;
            Assert.IsTrue(onIce, "pushed from the ice");
            Assert.Greater(box.transform.position.z - boxStart.z, 0.3f, "the box moved");
            Assert.AreEqual(boxStart.x, box.transform.position.x, 0.02f, "along the room axis");
        }
    }
}
