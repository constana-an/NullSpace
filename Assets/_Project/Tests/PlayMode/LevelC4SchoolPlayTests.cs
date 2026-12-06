using System.Collections;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter 4 "the school" robots: the main solution of Level_C4_School_v0.3 driven through the same components a
    /// player uses (<see cref="LevelC4SchoolAutoplay"/>, also what -autoplay runs in a build).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC4SchoolPlayTests : LevelRobotFixture
    {
        protected override string SceneName => LevelC4SchoolAutoplay.Id;

        IEnumerator RunTo(string stopAfter, float gameSeconds, System.Action<LevelC4SchoolAutoplay> configure = null)
        {
            yield return LoadAndSettle();
            bool? verdict = null;
            string reason = $"no verdict before {gameSeconds} game seconds";
            void OnFinished(AutoplayRunner r) { if (r.LevelId == SceneName) { verdict = r.Passed; reason = r.FailReason; } }
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C4_Robot");
            LevelC4SchoolAutoplay runner = go.AddComponent<LevelC4SchoolAutoplay>();
            runner.StopAfter = stopAfter;
            configure?.Invoke(runner);
            try
            {
                yield return WaitUntil(() => verdict.HasValue, gameSeconds);
                foreach ((string zone, float seconds) in runner.ZoneTimes) Debug.Log($"[C4Robot] zone {zone} finished at {seconds:F1} s");
                Assert.AreEqual(true, verdict, $"to {stopAfter ?? "the exit"}: {reason}");
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ZoneA_CutPartition_FoldForTheLight_CutFloor_DropsTo403()
        {
            yield return RunTo("A", 240f);
            Assert.AreEqual("Room_403", RoomName);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        [Exhaustive] // 30 s (2026-12-05)
        [UnityTest, Timeout(900000)]
        public IEnumerator ZoneB_LightOpensDoors_BoxTakesOver_LightGoesDown()
        {
            yield return RunTo("B", 400f);
            Assert.AreEqual("Room_Q4", RoomName);
        }

        /// <summary>The main solution, out through the porch onto the playground; before the goal the robot runs and
        /// jumps into all four edges of the playground (user decision 2026-11-17: the level ends outside).</summary>
        [UnityTest, Timeout(1800000)]
        public IEnumerator MainSolution_AllSixZones_OutOnThePlayground_EdgesHold()
        {
            yield return RunTo(null, 900f, r => r.ProbeYardEdges = true);
            Assert.IsTrue(Puzzle.State == PuzzleState.Completing || Puzzle.IsComplete, "level complete");
        }

        [UnityTest, Timeout(1800000)]
        [Exhaustive] // 33 s (2026-12-03)
        public IEnumerator Variants_TeachingLineInA_WrongIdeaInShaft_EveryCubeDoor()
        {
            yield return RunTo("C", 900f, r => { r.TeachingLineInA = true; r.WrongFirstIdeaInShaft = true; r.EveryCubeDoor = true; });
            Assert.AreEqual("Room_G1", RoomName);
        }

        /// <summary>
        /// 403's red floor hatch sits on 303's ceiling: linked, it carries light but nobody can drop through it
        /// (playtest 2026-11-18: the player sank into the recess and thought the door was broken). A glass plate keeps
        /// the player on floor level, stepping on it explains itself, and CONNECT can still aim at it.
        /// </summary>
        [Exhaustive] // 50 s (2026-12-05)
        [UnityTest, Timeout(900000)]
        public IEnumerator LightOnlyHatch403_GlassHoldsThePlayer_ToastExplains_StillAimable()
        {
            yield return RunTo("A", 240f); // zone A brings the light down into 403
            var plate = Object.FindAnyObjectByType<NullSpace.Rooms.LightOnlyHatch>();
            Assert.IsNotNull(plate, "403_rF has a light-only plate");
            Assert.AreEqual("Socket_403_rF", plate.SocketId);
            Vector3 hatch = new Vector3(17f - 0.875f, 12f, 1.6f);
            Motor.Teleport(hatch + new Vector3(0f, 0f, -2.6f), Quaternion.identity);
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_403", 3f);
            G.DiscoverRoom("Room_402");
            Assert.IsTrue(Graph.TryConnect("Socket_403_rF", "Socket_402_rC").Rejection == NullSpace.Rooms.ConnectRejection.None, "links like before");
            yield return WaitUntil(() => G.IsPowered("Socket_403_n"), 3f);
            Assert.IsTrue(G.IsPowered("Socket_403_n"), "the light still goes through the glass to 402's sensor");

            // CONNECT's aim: standing 2.6 m south of the hatch, looking down at it.
            Camera.SetPitch(32f);
            yield return null;
            Assert.AreEqual("Socket_403_rF", NullSpace.Rooms.SocketAim.FindAimed(Camera.GetComponent<UnityEngine.Camera>(),
                Graph.PlayerRoom, null, 10f), "the glass does not hide the hatch from the crosshair");

            int steps = NullSpace.Rooms.LightOnlyHatch.StepCount;
            Motor.Teleport(hatch + new Vector3(0.3f, 0.4f, -0.2f), Quaternion.identity); // drop onto it from 0.4 m
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            float settle = RobotTime + 1f;
            yield return WaitUntil(() => RobotTime > settle, 2f);
            Assert.Greater(Motor.FeetPosition.y, 12f - 0.03f, $"feet stay on the floor (feet {Motor.FeetPosition})");
            Assert.AreEqual("Room_403", RoomName, "nobody drops through");
            Assert.AreEqual(steps + 1, NullSpace.Rooms.LightOnlyHatch.StepCount, "stepping on fires once");
            Assert.AreEqual(NullSpace.Core.UiText.Get("toast.lightOnly", NullSpace.Rooms.RoomGraphManager.ShortName("Socket_403_rF")), Hud.ToastText);
        }

        /// <summary>
        /// Playtest 2026-11-19: Q1's red door linked to Q2's, walking at an angle along the door's west jamb, the body
        /// crossed the plane 1 cm outside the old opening test (half width − radius), no traversal fired and the player
        /// walked on through the linked film into the void (fell to −8.9 m, sent back to a checkpoint).
        /// </summary>
        [UnityTest, Timeout(300000)]
        public IEnumerator Q1RedDoor_DiagonalAlongTheJamb_GoesThrough_DoesNotFallOut()
        {
            yield return LoadAndSettle();
            G.DiscoverRoom("Room_Q1");
            G.DiscoverRoom("Room_Q2");
            Assert.IsTrue(Graph.TryConnect("Socket_Q1_r", "Socket_Q2_r").Succeeded, "Q1 ↔ Q2 like the playtest");
            int before = Traversal.TraversalCount;
            Motor.Teleport(new Vector3(-6.6f, 0f, 5.2f), Quaternion.identity);
            yield return WaitUntil(() => Motor.IsGrounded && RoomName == "Room_Q1", 3f);
            // opening x ∈ [−7.6, −5.4], wall plane z = 7.625: this line meets the jamb (centre x = −7.25) just before
            // the plane, so the capsule slides north along the jamb like the playtest (centre x = −7.26)
            FaceToward(new Vector3(-8.5f, 0.9f, 11f));
            Press(m_Keyboard.wKey);
            float end = RobotTime + 3f;
            while (Traversal.TraversalCount == before && RobotTime < end) yield return null;
            Release(m_Keyboard.wKey);
            yield return WaitSeconds(0.5f);
            Assert.Greater(Traversal.TraversalCount, before, $"went through the red door (at {Motor.FeetPosition})");
            Assert.Greater(Motor.FeetPosition.y, 3.5f, "arrived upstairs in Q2, not below the building");
        }

        /// <summary>Ch4 §2.1 in the real level: the reset key in zone B puts B back (link, doors, box) and the player on
        /// cp_b; zone A's cuts stay, so the way the player came is still open above.</summary>
        [UnityTest, Timeout(900000)]
        public IEnumerator ZoneReset_InB_RestoresB_KeepsA()
        {
            yield return RunTo("A", 240f);
            Assert.IsTrue(G.IsCut("Socket_503_cF"), "floor cut open after zone A");
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            G.DiscoverRoom("Room_402"); // the robot of the main line finds it by gaze through the partition window
            Assert.IsTrue(Graph.TryConnect("Socket_403_rF", "Socket_402_rC").Rejection == NullSpace.Rooms.ConnectRejection.None, "403's floor hatch links to 402's ceiling hatch");
            yield return WaitUntil(() => G.IsPowered("Socket_403_n"), 3f);
            Assert.IsTrue(G.IsPowered("Socket_403_n"), "the light opens 403's corridor door");

            Puzzle.RequestZoneReset();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Resetting, 2f);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing, 5f);
            yield return WaitUntil(() => Motor.IsGrounded, 3f);

            Assert.AreEqual("Room_403", RoomName, "back on zone B's checkpoint");
            Vector3 spawn = new Vector3(17f - 2.75f, 12f, -1.6f);
            Assert.Less(Vector3.Distance(Motor.FeetPosition, spawn), 0.5f, $"on cp_b (feet {Motor.FeetPosition})");
            Assert.IsNull(G.PartnerOf("Socket_403_rF"), "zone B's link is undone");
            Assert.IsFalse(G.IsPowered("Socket_403_n"), "the corridor door is closed again");
            Assert.IsTrue(G.IsCut("Socket_503_cF") && G.IsCut("Socket_502_cE"), "zone A's cuts are kept");
            Assert.AreEqual("Socket_503_fH", G.PartnerOf("Socket_502_fH"), "zone A's fold is kept: the light still comes down");
        }

        [UnityTest, Timeout(300000)]
        public IEnumerator LightOnlyHatch403_StuckSolver_NeverCountsAsPlayerExit()
        {
            yield return RunTo("A", 240f);
            var detector = Object.FindAnyObjectByType<StuckDetector>();
            Assert.IsNotNull(detector);
            StuckWorld world = detector.BuildWorld();
            Assert.IsTrue(world.Sockets.TryGetValue("Socket_403_rF", out StuckSocket s403), "403_rF in StuckWorld");
            Assert.IsTrue(s403.LightOnly, "403_rF flagged LightOnly in StuckDetector");
            Assert.IsFalse(s403.Departable, "403_rF never flagged Departable");

            // Isolate 403_rF by disabling the corridor door, 404 doorway, and ceiling climb back into 503:
            // even with a box in 403 and 403_rF linked to 402_rC, 403_rF must never let the player escape.
            world.Sockets["Socket_403_n"].PowerControlled = false;
            world.Sockets["Socket_403_n"].Powered = false;
            world.Sockets["Socket_403_e"].Partner = null;
            world.Sockets["Socket_403_e"].CutPartner = null;
            world.Sockets["Socket_403_cC"].Partner = null;
            world.Sockets["Socket_403_cC"].CutPartner = null;
            world.Sockets["Socket_403_cC"].Departable = false;
            world.BoxRooms.Add("Room_403");
            world.Link("Socket_403_rF", "Socket_402_rC");
            StuckVerdict v = StuckSolver.Evaluate(world);
            Assert.IsTrue(v.Stuck, $"player must not escape Room_403 via LightOnly 403_rF ({v.Reason})");
            Assert.IsFalse(v.Reachable.Contains("Room_402"), "Room_402 must not be reachable via LightOnly 403_rF");
        }

        [UnityTest, Timeout(900000)]
        [Exhaustive] // 33 s (2026-12-03)
        public IEnumerator PostGameReturn_InSchool_CompletesAndReturnsToLobby_WithPoweredBell()
        {
            yield return RunTo(null, 900f);
            Assert.AreSame(StagedOutroShot.School, Puzzle.Outro.Shot, "Chapter 4 uses dedicated yard look-back outro shot");
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Complete, 15f);
            Assert.AreEqual(PuzzleState.Complete, Puzzle.State);
            Assert.IsTrue(Puzzle.CanReturnToExplore, "Chapter 4 offers post-game campus return");
            Assert.AreEqual("cp_l", Puzzle.ReturnCheckpoint?.id);

            Puzzle.RequestReturnToExplore();
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Playing && RoomName == "Room_LOBBY", 5f);
            yield return WaitUntil(() => Motor.IsGrounded, 3f);

            var bell = Object.FindAnyObjectByType<SchoolDismissalBell>();
            Assert.IsNotNull(bell);
            Assert.IsTrue(bell.IsPowered, "Lobby sunlight & bell power stay active after post-game return");
            bell.Interact();
            Assert.IsTrue(bell.HasRung);
        }
    }
}
