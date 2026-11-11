using System.Collections;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Step 1 seamless doors: a gravity-compatible crossing is applied in the frame it happens (no Transitioning, Stasis,
    /// fade or veil; speed, heading and held input carry through; the camera is inside a room on both sides), while an
    /// incompatible one keeps a short veiled transition. Sandbox_Connect_01 (Greybox; layout in ConnectTraversalPlayTests:
    /// A_01 north wall, centre plane z = 4.125 ↔ C_01 west wall, centre plane x = 19.875; A_02 east → D_02 ceiling hatch)
    /// and Prototype_01 (Art_v2 through-view: A_01 north ↔ B_01 south).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SeamlessTraversalPlayTests : InputTestFixture
    {
        const string SceneName = "Sandbox_Connect_01";
        const string Source = "Socket_A_01", Target = "Socket_C_01";

        Keyboard m_Keyboard;

        public override void Setup()
        {
            base.Setup();
            m_Keyboard = InputSystem.AddDevice<Keyboard>();
            GameSettings.ResetToDefaults(includeComfort: false);
        }

        public override void TearDown()
        {
            TestRunClock.Restore();
            base.TearDown();
        }

        static PlayerMotor Motor => Object.FindAnyObjectByType<PlayerMotor>();
        static RoomGraphManager Graph => Object.FindAnyObjectByType<RoomGraphManager>();
        static DoorTraversalController Traversal => Object.FindAnyObjectByType<DoorTraversalController>();
        static ConnectController Connect => Object.FindAnyObjectByType<ConnectController>();
        static Camera Cam => Motor.GetComponentInChildren<Camera>();

        IEnumerator Load(string scene = SceneName)
        {
            yield return SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Motor.IsGrounded, "Player should start grounded");
        }

        static IEnumerator WaitSeconds(float seconds)
        {
            float end = Time.time + seconds;
            while (Time.time < end) yield return null;
        }

        static float Depth(in DoorFrame frame, Vector3 point) => Vector3.Dot(point - frame.Center, frame.Normal);

        /// <summary>No collider other than the player's capsule within the camera's near-clip distance.</summary>
        static void AssertCameraClear(string context)
        {
            Camera cam = Cam;
            Collider own = Motor.GetComponent<Collider>();
            foreach (Collider c in Physics.OverlapSphere(cam.transform.position, cam.nearClipPlane, ~0, QueryTriggerInteraction.Ignore))
                Assert.AreSame(own, c, $"{context}: camera within near clip of {c.name}");
        }

        /// <summary>
        /// Holds W from the spawn through A_01. Every frame: never Transitioning / Stasis / faded / veiled; before the
        /// crossing the camera is on the source side of A_01's plane, after it on the room side of C_01's; the horizontal
        /// speed never drops while W is held.
        /// </summary>
        IEnumerator WalkThroughSeamlessly(float captureDeltaTime)
        {
            Time.captureDeltaTime = captureDeltaTime;
            PlayerMotor motor = Motor;
            DoorTraversalController traversal = Traversal;
            DoorFrame source = Graph.FrameOf(Source), target = Graph.FrameOf(Target);
            Press(m_Keyboard.wKey);
            Vector3 lastVelocity = Vector3.zero, lastForward = Vector3.zero;
            float minSpeedNearDoor = float.PositiveInfinity;
            float end = Time.time + 4f;
            try
            {
                while (traversal.TraversalCount == 0 && Time.time < end)
                {
                    yield return null;
                    Assert.IsFalse(traversal.IsTransitioning, "never Transitioning");
                    Assert.IsFalse(motor.InStasis, "never in Stasis");
                    Assert.AreEqual(0f, traversal.FadeAlpha, "never black");
                    Assert.AreEqual(0f, traversal.VeilAlpha, "never veiled");
                    if (traversal.TraversalCount > 0) break;
                    Assert.Less(Depth(source, Cam.transform.position), 0f, "camera still on the source side before the swap");
                    lastVelocity = motor.Velocity;
                    lastForward = motor.transform.forward;
                    if (Depth(source, motor.transform.position) > -1f) minSpeedNearDoor = Mathf.Min(minSpeedNearDoor, motor.HorizontalSpeed);
                }
                Assert.AreEqual(1, traversal.TraversalCount, "crossed A_01");
                Assert.IsTrue(traversal.LastTraversalSeamless, "applied seamlessly");
                Assert.IsTrue(traversal.LastResult.Compatible);
                Assert.AreEqual(1, traversal.SeamlessPassCount);
                Assert.AreEqual(0, traversal.SeamlessCount, "SeamlessCount stays the SYS-21 self-loop count");

                // The swap frame: camera on C_01's room side, inside Room_C (with the wall's margin), clear of geometry.
                Vector3 cam = Cam.transform.position;
                Assert.LessOrEqual(Depth(target, cam), 0.0001f, "camera on the room side of C_01");
                Assert.IsTrue(Graph.RoomOf(Target).Contains(cam, 0.6f), $"camera in Room_C ({cam})");
                AssertCameraClear("swap frame");

                // Speed and heading through the rigid map (A north → C west: +Z becomes +X).
                Quaternion rigid = DoorTraversalSolver.RigidRotation(source, target);
                Vector3 expected = rigid * lastVelocity;
                Assert.AreEqual(expected.magnitude, motor.Velocity.magnitude, 0.5f, "speed kept through the map");
                Assert.Greater(Vector3.Dot(motor.Velocity.normalized, expected.normalized), 0.99f, "velocity direction mapped");
                Assert.Greater(Vector3.Dot(motor.transform.forward, rigid * lastForward), 0.999f, "heading mapped");
                Assert.Greater(Vector3.Dot(motor.transform.forward, Vector3.right), 0.99f, "facing into C");

                // Held W keeps walking: no dropped input, no stall at the doorway.
                float before = motor.transform.position.x;
                float watch = Time.time + 0.3f;
                while (Time.time < watch)
                {
                    yield return null;
                    Assert.IsFalse(traversal.IsTransitioning);
                    AssertCameraClear("after the swap");
                    minSpeedNearDoor = Mathf.Min(minSpeedNearDoor, motor.HorizontalSpeed);
                }
                Assert.Greater(motor.transform.position.x - before, 0.8f, "kept walking into C");
                Assert.Greater(minSpeedNearDoor, 3.5f, "horizontal speed never dropped while W was held");
                Assert.IsTrue(Graph.RoomOf(Target).Contains(Cam.transform.position), "camera inside Room_C's interior");
            }
            finally { Release(m_Keyboard.wKey); }
        }

        [UnityTest]
        public IEnumerator CompatibleWallPass_IsSeamless_At60Fps()
        {
            yield return Load();
            yield return WalkThroughSeamlessly(1f / 60f);
        }

        [UnityTest]
        public IEnumerator CompatibleWallPass_IsSeamless_AtShortBatchFrames()
        {
            yield return Load();
            yield return WalkThroughSeamlessly(0f);
        }

        [UnityTest]
        public IEnumerator CompatibleWallPass_LogsSeamless_AndPlaysOnePassCue()
        {
            yield return Load();
            SpatialFeedbackAudio audio = Object.FindAnyObjectByType<SpatialFeedbackAudio>();
            var lines = new List<string>();
            void Collect(string line, string stack, LogType type)
            {
                if (line.StartsWith("[Playtest] traverse ") || line.StartsWith("[Audio] play Traverse")) lines.Add(line);
            }
            Application.logMessageReceived += Collect;
            try { yield return WalkThroughSeamlessly(0f); }
            finally { Application.logMessageReceived -= Collect; }
            string log = lines.Find(l => l.StartsWith("[Playtest] traverse "));
            Assert.IsNotNull(log, string.Join("\n", lines));
            StringAssert.Contains("compatible=true seamless=true", log);
            Assert.AreEqual(SpatialCue.Traverse, audio.LastCue);
            Assert.AreEqual(1, lines.FindAll(l => l.StartsWith("[Audio] play TraversePass")).Count, string.Join("\n", lines));
            Assert.AreEqual(0, lines.FindAll(l => l.StartsWith("[Audio] play TraverseStart") || l.StartsWith("[Audio] play TraverseArrive")).Count,
                string.Join("\n", lines));
        }

        /// <summary>
        /// Walk-back fall (step 1): walks through A_01 at 60 fps and reverses at once — turning round and holding W, or
        /// backing off with S. A wall exit stays armed, so the reversal crosses C_01 back into A (seamless) instead of
        /// walking out of C's opening into the gap between rooms (the film has no collider). Every frame the body is
        /// inside a room (with the wall's margin); it ends standing in A. Then a walk past 1 m and back still works.
        /// </summary>
        IEnumerator WalkThroughThenStraightBack(bool turnRound)
        {
            Time.captureDeltaTime = 1f / 60f;
            PlayerMotor motor = Motor;
            DoorTraversalController traversal = Traversal;
            RoomGraphManager graph = Graph;
            Press(m_Keyboard.wKey);
            float through = Time.time + 4f;
            while (traversal.TraversalCount == 0 && Time.time < through) yield return null;
            Assert.AreEqual(1, traversal.TraversalCount, "crossed A_01");
            Assert.IsTrue(traversal.LastTraversalSeamless);
            Assert.IsTrue(traversal.Arming.IsArmed(Target), "a wall exit stays armed");
            Assert.IsTrue(traversal.Arming.IsArmed(Source));

            ButtonControl key = m_Keyboard.wKey;
            if (turnRound)
                motor.transform.rotation = Quaternion.LookRotation(-motor.transform.forward, motor.Up);
            else
            {
                key = m_Keyboard.sKey;
                Release(m_Keyboard.wKey);
                yield return null; // one keyboard event per frame
                Press(key);
            }
            float end = Time.time + 3f, settle = float.PositiveInfinity;
            try
            {
                while (Time.time < end && Time.time < settle)
                {
                    yield return null;
                    Vector3 p = motor.transform.position;
                    Assert.IsNotNull(graph.FindRoomContaining(p, 0.6f), $"body outside every room at {p} (fell out through the exit)");
                    Assert.Greater(motor.FeetPosition.y, -0.05f, $"falling at {p}");
                    Assert.LessOrEqual(traversal.TraversalCount, 2, "no ping-pong at the door plane");
                    if (traversal.TraversalCount == 2 && float.IsPositiveInfinity(settle)) settle = Time.time + 0.5f;
                }
            }
            finally { Release(key); }
            Assert.AreEqual(2, traversal.TraversalCount, "walked straight back through C_01");
            Assert.IsTrue(traversal.LastTraversalSeamless);
            yield return WaitSeconds(0.3f);
            Assert.AreSame(graph.RoomOf(Source), graph.PlayerRoom, "back in A");
            Assert.IsTrue(motor.IsGrounded);
            Assert.AreEqual(0f, motor.FeetPosition.y, 0.02f);
            Assert.Less(Depth(graph.FrameOf(Source), motor.transform.position), 0f, "on A's side of A_01");
        }

        [UnityTest]
        public IEnumerator WalkingBackImmediately_TurningRound_ReturnsThroughTheExit_At60Fps()
        {
            yield return Load();
            yield return WalkThroughThenStraightBack(turnRound: true);
        }

        [UnityTest]
        public IEnumerator WalkingBackImmediately_BackingOff_ReturnsThroughTheExit_At60Fps()
        {
            yield return Load();
            yield return WalkThroughThenStraightBack(turnRound: false);
        }

        /// <summary>Stopping inside the exit and walking back later also goes back through it, seamlessly.</summary>
        [UnityTest]
        public IEnumerator StoppingInTheExit_ThenWalkingBack_ReturnsSeamlessly()
        {
            yield return Load();
            Press(m_Keyboard.wKey);
            float through = Time.time + 4f;
            while (Traversal.TraversalCount == 0 && Time.time < through) yield return null;
            Release(m_Keyboard.wKey);
            Assert.AreEqual(1, Traversal.TraversalCount);
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(1, Traversal.TraversalCount, "no bounce back through the exit while stopping");
            Assert.AreSame(Graph.RoomOf(Target), Graph.PlayerRoom);

            Motor.transform.rotation = Quaternion.LookRotation(Vector3.left, Vector3.up);
            Press(m_Keyboard.wKey);
            float end = Time.time + 3f;
            while (Traversal.TraversalCount < 2 && Time.time < end)
            {
                yield return null;
                Assert.IsFalse(Traversal.IsTransitioning);
            }
            Assert.AreEqual(2, Traversal.TraversalCount, "walked back through C_01");
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            Assert.Greater(Vector3.Dot(Motor.transform.forward, Vector3.back), 0.99f, "out of A_01 heading south");
            yield return WaitSeconds(0.3f); // a few steps clear of the doorway
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.3f);
            Assert.AreSame(Graph.RoomOf(Source), Graph.PlayerRoom);
        }

        [UnityTest]
        public IEnumerator IncompatiblePass_StillTransitions_UnderTheVeilNotBlack()
        {
            yield return Load();
            PlayerMotor motor = Motor;
            motor.Teleport(new Vector3(2.5f, 0f, 0f), Quaternion.Euler(0f, 90f, 0f));
            yield return WaitSeconds(0.2f);
            bool saw = false;
            float maxVeil = 0f;
            Press(m_Keyboard.wKey);
            float end = Time.time + 3f;
            while ((Traversal.TraversalCount == 0 || Traversal.IsTransitioning || Traversal.VeilAlpha > 0f) && Time.time < end)
            {
                yield return null;
                Assert.AreEqual(0f, Traversal.FadeAlpha, "no black frame");
                if (Traversal.IsTransitioning)
                {
                    saw = true;
                    Assert.IsTrue(motor.InStasis, "frozen while transitioning");
                    Release(m_Keyboard.wKey);
                }
                maxVeil = Mathf.Max(maxVeil, Traversal.VeilAlpha);
            }
            Release(m_Keyboard.wKey);
            Assert.AreEqual(1, Traversal.TraversalCount);
            Assert.IsTrue(saw, "incompatible crossings keep the Transitioning state");
            Assert.IsFalse(Traversal.LastTraversalSeamless);
            Assert.IsFalse(Traversal.LastResult.Compatible);
            Assert.AreEqual(DoorCategory.Ceiling, Traversal.LastResult.ExitCategory);
            Assert.Greater(maxVeil, 0.99f, "fully veiled on the swap frame");
            Assert.AreEqual(0f, Traversal.VeilAlpha, "veil cleared");
            Assert.IsFalse(motor.InStasis);
        }

        [UnityTest]
        public IEnumerator ExitBlocked_StillRefuses_WithoutTransition()
        {
            yield return Load();
            RoomShell c = Graph.RoomOf(Target);
            DoorTraversalSolver.GetExitBox(Graph.FrameOf(Target), out Vector3 centre, out _, out Quaternion rotation);
            var block = new GameObject("TestBlock");
            block.transform.SetParent(c.transform.Find(GreyboxRoomBuilder.CollisionName), false);
            block.transform.SetPositionAndRotation(centre, rotation);
            block.AddComponent<BoxCollider>().size = new Vector3(0.5f, 0.5f, 0.5f);
            Physics.SyncTransforms();

            int blocked = 0;
            Traversal.Blocked += _ => blocked++;
            Press(m_Keyboard.wKey);
            float end = Time.time + 3f;
            while (blocked == 0 && Time.time < end)
            {
                yield return null;
                Assert.IsFalse(Traversal.IsTransitioning);
            }
            Release(m_Keyboard.wKey);
            Assert.Greater(blocked, 0, "exit box occupied: refused");
            Assert.AreEqual(0, Traversal.TraversalCount);
            Assert.Less(Depth(Graph.FrameOf(Source), Motor.transform.position), 0f, "put back on the source side");
            Assert.AreSame(Graph.RoomOf(Source), Graph.FindRoomContaining(Motor.transform.position, 0.6f));
        }

        [UnityTest]
        public IEnumerator ConnectMode_SurvivesASeamlessPass()
        {
            yield return Load();
            PlayerMotor motor = Motor;
            DoorFrame source = Graph.FrameOf(Source);
            // Coasting at walking speed 0.1 m short of A_01's plane; CONNECT stops the walk input, the glide carries on.
            Vector3 centre = source.Center - source.Normal * 0.1f;
            centre.y = motor.transform.position.y;
            motor.Place(centre, Quaternion.LookRotation(source.Normal, Vector3.up), source.Normal * 4f);
            Assert.IsTrue(Connect.Enter());
            float end = Time.time + 2f;
            while (Traversal.TraversalCount == 0 && Time.time < end)
            {
                yield return null;
                Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode);
            }
            Assert.AreEqual(1, Traversal.TraversalCount, "glided through A_01");
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(ConnectMode.SelectSource, Connect.Mode, "CONNECT carries on in the next room");
            Assert.AreSame(Graph.RoomOf(Target), Connect.CurrentRoom);
            Connect.Exit();
        }

        /// <summary>
        /// Art_v2 through-view: the connected film shows the partner room (cube captured at the partner door), sealed films
        /// do not; walking through, the camera stays more than a near-clip distance in front of the film's outer face
        /// until the swap (it never clips into it).
        /// </summary>
        [UnityTest]
        public IEnumerator ArtThroughView_ConnectedFilmShowsPartner_AndCameraNeverClipsTheFilm()
        {
            yield return Load("Prototype_01");
            var view = Object.FindAnyObjectByType<MembraneThroughView>();
            Assert.IsNotNull(view, "Art_v2 levels have a through-view");
            Assert.AreEqual(MembraneThroughView.CaptureMode.PartnerDoor, view.Mode);
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(view.HasViewFor("Socket_A_01"), "A_01 shows B");
            Assert.IsFalse(view.HasViewFor("Socket_B_02"), "a sealed film shows nothing");
            Assert.GreaterOrEqual(view.CubeCount, 1);
            Debug.Log($"[SeamlessTraversal] through-view cubes={view.CubeCount} bytes={view.CubeBytes} lastCaptureMs={view.LastCaptureMs:F2}");

            DoorFrame a = Graph.FrameOf("Socket_A_01");
            Vector3 outer = a.Center + a.Normal * (a.Thickness * 0.5f);
            Motor.Teleport(new Vector3(0f, 0f, 3f), Quaternion.identity);
            yield return WaitSeconds(0.2f);
            Press(m_Keyboard.wKey);
            float end = Time.time + 4f;
            try
            {
                while (Traversal.TraversalCount == 0 && Time.time < end)
                {
                    yield return null;
                    if (Traversal.TraversalCount > 0) break;
                    float gap = Vector3.Dot(outer - Cam.transform.position, a.Normal);
                    Assert.Greater(gap, Cam.nearClipPlane * 2f, "film face stays beyond the near plane");
                }
            }
            finally { Release(m_Keyboard.wKey); }
            Assert.AreEqual(1, Traversal.TraversalCount);
            Assert.IsTrue(Traversal.LastTraversalSeamless);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(view.HasViewFor("Socket_B_01"), "looking back, B_01 shows A");
        }

        static IEnumerator WaitUntilIdle(MembraneThroughView view, float timeout = 2f)
        {
            float end = Time.time + timeout;
            while (view.Capturing && Time.time < end) yield return null;
            Assert.IsFalse(view.Capturing, "through-view captures settle");
        }

        /// <summary>
        /// Step 2: a film of the player's room that CONNECT opens shows its partner room from the frame of the connection
        /// (its cube is captured whole in that frame), not the plain open film for the six frames a face-by-face capture
        /// takes. Prototype_01: player in B, B_02 (ceiling hatch) ↔ C_01.
        /// </summary>
        [UnityTest]
        public IEnumerator ArtThroughView_NewlyConnectedFilm_ShowsPartnerFromTheConnectFrame()
        {
            yield return Load("Prototype_01");
            var view = Object.FindAnyObjectByType<MembraneThroughView>();
            Assert.IsNotNull(view, "Art_v2 levels have a through-view");
            RoomGraphManager graph = Graph;
            Motor.Teleport(new Vector3(0f, 0f, 20f), Quaternion.identity);
            yield return WaitSeconds(0.3f);
            Assert.AreSame(graph.RoomOf("Socket_B_02"), graph.PlayerRoom, "in B");
            yield return WaitUntilIdle(view);
            Assert.IsFalse(view.HasViewFor("Socket_B_02"), "sealed before the CONNECT");

            int immediate = view.ImmediateCaptureCount;
            graph.Graph.Discover("Socket_C_01");
            Assert.IsTrue(graph.TryConnect("Socket_B_02", "Socket_C_01").Succeeded);
            yield return null; // one LateUpdate after the connection
            Assert.IsTrue(view.HasViewFor("Socket_B_02"), "B_02 shows C from the CONNECT frame");
            Assert.AreEqual(immediate + 1, view.ImmediateCaptureCount, "one whole-cube capture, once");
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(immediate + 1, view.ImmediateCaptureCount, "no further immediate captures");
            Assert.IsTrue(view.HasViewFor("Socket_B_02"));
        }

        /// <summary>
        /// Step 2: a box moving in the partner room behind the film the player looks at is re-rendered into that film's
        /// cube while it moves (only the faces it covers, never more than the budget a frame), and nothing is re-rendered
        /// for it once it stops. Prototype_01: player at the spawn facing A_01, a box in B moving sideways.
        /// </summary>
        [UnityTest]
        public IEnumerator ArtThroughView_MovingBoxBehindTheFilm_IsRefreshedWithinBudget()
        {
            Assume.That(SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null,
                "the motion refresh is off without a graphics device (-nographics)");
            yield return Load("Prototype_01");
            var view = Object.FindAnyObjectByType<MembraneThroughView>();
            Assert.IsNotNull(view, "Art_v2 levels have a through-view");
            yield return WaitUntilIdle(view);
            Assert.IsTrue(view.HasViewFor("Socket_A_01"), "A_01 shows B");

            GameObject box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                box.name = "ThroughViewTestBox";
                box.transform.position = new Vector3(-1f, 1.5f, 19f);
                var body = box.AddComponent<NullSpace.Puzzles.MovableBody>();
                body.EnterStasis(); // moved by hand below, no simulation
                yield return null;
                int before = view.MotionFaceRenders;
                yield return null;
                Assert.AreEqual(before, view.MotionFaceRenders, "a box that has not moved is not re-rendered");

                float end = Time.time + 0.5f;
                while (Time.time < end)
                {
                    box.transform.position += new Vector3(0.03f, 0f, 0f);
                    int prev = view.MotionFaceRenders;
                    yield return null;
                    Assert.LessOrEqual(view.MotionFaceRenders - prev, MembraneThroughView.MotionFaceBudget, "face budget a frame");
                }
                Assert.Greater(view.MotionFaceRenders, before, "the moving box was re-rendered into A_01's view");
                Assert.AreEqual("Socket_B_01", view.LastMotionSocket);

                yield return WaitSeconds(0.2f); // faces still owed for the last moves drain
                int still = view.MotionFaceRenders;
                yield return WaitSeconds(0.3f);
                Assert.AreEqual(still, view.MotionFaceRenders, "nothing re-rendered for a box at rest");
                Assert.IsTrue(view.HasViewFor("Socket_A_01"));
            }
            finally { Object.Destroy(box); }
        }
    }
}
