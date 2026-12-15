using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Chapter-3 finale robots (Levels_C3_F_v0.2): the documented main solution, every documented fatal family
    /// driven into its verified dead state, and Reset back to the authored initial state (then the main solution
    /// again where it matters). The drivers live in <see cref="LevelC3F1Autoplay"/> etc. so -autoplay builds run the
    /// same steps.
    /// </summary>
    public abstract class LevelC3FPlayTests : LevelRobotFixture
    {
        protected abstract Vector3 Spawn { get; }
        protected abstract Vector3 SpawnForward { get; }
        protected abstract C3FAutoplay AddRunner(GameObject go);

        Dictionary<string, (Vector3 position, Quaternion rotation)> m_Rooms;
        Dictionary<string, (string partner, bool powered)> m_Sockets;
        Dictionary<string, Vector3> m_Boxes;
        DoorConnection[] m_Folds;

        protected IEnumerator StartLevel()
        {
            yield return LoadAndSettle();
            AssertAtSpawn(Spawn, SpawnForward);
            m_Rooms = Graph.Rooms.ToDictionary(r => r.RoomId, r => (r.transform.position, r.transform.rotation));
            m_Sockets = G.Sockets.ToDictionary(s => s.SocketId, s => (G.PartnerOf(s.SocketId), s.IsPowered));
            m_Boxes = MovableBody.All.ToDictionary(b => b.Id, b => b.transform.position);
            m_Folds = G.ActiveFolds.ToArray();
            Assert.IsFalse(G.Sockets.Any(s => G.IsCut(s.SocketId)), "no cut is open at level start");
            Assert.AreEqual(0, Puzzle.Rotations + Puzzle.Connects + Puzzle.Folds + Puzzle.Cuts, "no verbs at level start");
            foreach (RoomShell room in Graph.Rooms) Assert.AreEqual(room.InitialPose, room.Pose, room.RoomId);
        }

        void AssertInitialState()
        {
            foreach (RoomShell room in Graph.Rooms)
            {
                Assert.AreEqual(room.InitialPose, room.Pose, room.RoomId + " reset pose");
                Assert.Less(Vector3.Distance(m_Rooms[room.RoomId].position, room.transform.position), 1e-4f, room.RoomId + " reset position");
                Assert.Less(Quaternion.Angle(m_Rooms[room.RoomId].rotation, room.transform.rotation), 0.01f, room.RoomId + " reset orientation");
            }
            foreach (DoorSocketInfo s in G.Sockets)
            {
                Assert.AreEqual(m_Sockets[s.SocketId].partner, G.PartnerOf(s.SocketId), s.SocketId + " reset partner");
                Assert.AreEqual(m_Sockets[s.SocketId].powered, s.IsPowered, s.SocketId + " reset power");
                Assert.IsFalse(G.IsCut(s.SocketId), s.SocketId + " reset cut");
                Assert.IsFalse(Graph.IsHeldClosed(s.SocketId), s.SocketId + " fold hold released");
            }
            CollectionAssert.AreEqual(m_Folds, G.ActiveFolds, "initial folds restored");
            foreach (MovableBody b in MovableBody.All)
                Assert.Less(Vector3.Distance(m_Boxes[b.Id], b.transform.position), 0.05f, b.Id + " reset position");
            foreach (LightSensor sensor in Object.FindObjectsByType<LightSensor>(FindObjectsSortMode.None))
            {
                bool authoredLit = m_Sockets.Any(kv => sensor.Powers.Contains(kv.Key) && kv.Value.powered);
                Assert.AreEqual(authoredLit, sensor.IsActive, sensor.Id + " reset light");
            }
        }

        protected IEnumerator ResetAndAssertInitial()
        {
            yield return ResetByKey();
            AssertNoStuckPrompt();
            yield return WaitSeconds(0.3f);
            AssertInitialState();
            AssertAtSpawn(Spawn, SpawnForward);
        }

        /// <summary>Runs a route of the level's autoplay driver; returns when it finished, asserting PASS.</summary>
        protected IEnumerator RunRoute(string route, bool expectDead, bool expectComplete)
        {
            bool? verdict = null;
            string reason = "no verdict before 300 game seconds";
            bool dead = false;
            void OnFinished(AutoplayRunner runner)
            {
                if (runner.LevelId != SceneName) return;
                verdict = runner.Passed;
                reason = runner.FailReason;
                dead = ((C3FAutoplay)runner).ReachedDeadState;
            }
            int resets = Puzzle.ResetCount;
            AutoplayRunner.Finished += OnFinished;
            var go = new GameObject("C3F_Robot_" + route);
            try
            {
                C3FAutoplay runner = AddRunner(go);
                runner.Route = route;
                yield return WaitUntil(() => verdict.HasValue, 300f);
                Assert.AreEqual(true, verdict, route + ": " + reason);
                Assert.AreEqual(expectDead, dead, route + " dead state");
                Assert.AreEqual(resets, Puzzle.ResetCount, route + " never Resets");
                if (expectComplete)
                    Assert.Greater(Puzzle.CompletionCount, 0, "PASS requires PuzzleDirector to register the goal");
                else
                    Assert.AreEqual(PuzzleState.Playing, Puzzle.State, route + " must not complete the level");
            }
            finally
            {
                AutoplayRunner.Finished -= OnFinished;
                if (go != null) Object.Destroy(go);
                // AutoplayRunner disables the player's input for its run; hand the controls back (Reset by key).
                var input = Motor.GetComponent<NullSpace.Player.PlayerInputController>();
                if (input != null) input.enabled = true;
            }
            yield return WaitSeconds(0.2f);
        }

        /// <summary>
        /// Stuck hint (2026-11-14): within ~4 s of a verified dead state the HUD says "no way out, press [reset]" with
        /// the bound key, logs it once, and names the player's room.
        /// </summary>
        protected IEnumerator ExpectStuckPrompt(string room)
        {
            yield return WaitUntil(() => Hud.StuckPromptVisible, 4f);
            StuckDetector detector = StuckDetector.Active;
            Assert.IsNotNull(detector, "level has a stuck detector");
            Assert.IsTrue(Hud.StuckPromptVisible, $"stuck prompt within 4 s in {room} (stuck={detector.IsStuck}, " +
                $"verdict: {detector.LastVerdict?.Reason}, reach {string.Join(",", detector.LastVerdict?.Reachable ?? new HashSet<string>())})");
            Assert.AreEqual(room, detector.StuckRoom);
            Assert.AreEqual(1, detector.PromptCount, "[Playtest] stuck logged once");
            string key = Motor.GetComponent<NullSpace.Player.PlayerInputController>().BindingLabel("ResetPuzzle");
            StringAssert.Contains("[" + key + "]", Hud.StuckPromptText, "the reset key comes from the binding");
        }

        protected static void AssertNoStuckPrompt()
        {
            Assert.IsFalse(Hud.StuckPromptVisible, "stuck prompt hidden after Reset");
            Assert.IsFalse(StuckDetector.Active.IsStuck, "not stuck at the start");
            Assert.IsFalse(StuckDetector.Active.PromptVisible);
        }

        protected IEnumerator Main() => RunRoute("Main", false, true);
        protected IEnumerator Fatal(string route) => RunRoute(route, true, false);
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3F1PlayTests : LevelC3FPlayTests
    {
        protected override string SceneName => LevelC3F1Autoplay.Id;
        protected override Vector3 Spawn => new Vector3(-28f, 0f, -15f);
        protected override Vector3 SpawnForward => Vector3.forward;
        protected override C3FAutoplay AddRunner(GameObject go) => go.AddComponent<LevelC3F1Autoplay>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_TwoIntroCubes_ZminusXminus_Connect_Completes()
        {
            yield return StartLevel();
            yield return Main();
            Assert.AreEqual(4, Puzzle.Rotations, "IA Z-, IB X-, T Z- X-");
            Assert.AreEqual(1, Puzzle.Connects);
            Assert.AreEqual(0, Puzzle.Folds + Puzzle.Cuts);
        }

        // §1.5: no fatal route. The single-axis temptation (pose 1) lights the red door but strands the player;
        // Reset restores everything, then the main solution still completes.
        [UnityTest, Timeout(900000)]
        public IEnumerator Temptation_PoseOne_StrandsButRecoverable_ResetThenMain()
        {
            yield return StartLevel();
            yield return RunRoute("TemptPose1", false, false);
            Assert.AreEqual("Room_T", RoomName);
            yield return ResetAndAssertInitial();
            yield return Main();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3F2PlayTests : LevelC3FPlayTests
    {
        protected override string SceneName => LevelC3F2Autoplay.Id;
        protected override Vector3 Spawn => new Vector3(-9.5f, 0f, 0f);
        protected override Vector3 SpawnForward => Vector3.right;
        protected override C3FAutoplay AddRunner(GameObject go) => go.AddComponent<LevelC3F2Autoplay>();

        [UnityTest]
        public IEnumerator FirstPaperCut_KeepsWarningAndShowsBothEdgesUntilReset()
        {
            yield return StartLevel();
            const string id = "Socket_H_c";
            Renderer Lip(string socket) => Graph.RoomOf(socket).transform
                .Find($"Geometry/CutEdge_{socket}_Return").GetComponent<Renderer>();
            Renderer entry = Lip(id), exit = Lip("Socket_G_c");
            Assert.IsFalse(entry.enabled || exit.enabled);
            var frame = Graph.FrameOf(id);
            Motor.Teleport(frame.LowestPoint - frame.Normal * 2.25f, Quaternion.LookRotation(frame.Normal));
            yield return AimAt(frame.Center);
            yield return WaitSeconds(.15f);
            string key = Motor.GetComponent<PlayerInputController>().InteractLabel;
            Assert.AreEqual(UiText.Get("cut.paper", key), Hud.PromptText);
            Assert.AreEqual(UiText.Get("hint.paper"), Hud.TutorialText);
            Press(m_Keyboard.eKey);
            yield return WaitSeconds(.2f);
            Assert.IsTrue(Motor.GetComponent<CutInteraction>().IsHolding);
            Assert.AreEqual(UiText.Get("hint.paper"), Hud.TutorialText);
            Release(m_Keyboard.eKey);
            yield return null;
            Assert.IsFalse(entry.enabled || exit.enabled);
            Assert.AreEqual(1, Hud.HintShowCount("hint.cut"));
            Press(m_Keyboard.eKey);
            yield return WaitUntil(() => G.IsCut(id), 1.5f);
            Release(m_Keyboard.eKey);
            Assert.IsTrue(G.IsCut(id) && G.IsCut("Socket_G_c"));
            yield return WaitUntil(() => entry.enabled && exit.enabled, RoomGraphManager.CutAnimationSeconds + .25f);
            Assert.IsTrue(entry.enabled && exit.enabled, "both returns must appear when the cut animation finishes");
            Assert.AreNotEqual(UiText.Get("hint.paper"), Hud.TutorialText);
            yield return ResetAndAssertInitial();
            Assert.IsFalse(entry.enabled || exit.enabled);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_CutPushConnectCutFoldCutDrop_Completes()
        {
            yield return StartLevel();
            Assert.AreEqual(1, G.MaxActiveFolds);
            yield return Main();
            Assert.AreEqual(1, Puzzle.Connects);
            Assert.AreEqual(1, Puzzle.Folds);
            Assert.AreEqual(3, Puzzle.Cuts, "H_c, A_w, B_c");
            Assert.AreEqual(0, Puzzle.Rotations);
        }

        [UnityTest, Timeout(900000), AllowStuck("pit A2: only a ceiling cut")]
        public IEnumerator Fatal_LightIntoA_JumpIntoPitA2_ResetRestores()
        {
            yield return StartLevel();
            yield return Fatal("FatalPit");
            Assert.AreEqual("Room_A2", RoomName);
            yield return ExpectStuckPrompt("Room_A2");
            yield return ResetAndAssertInitial();
        }

        [UnityTest, Timeout(900000), AllowStuck("dark B2: its exit is powered by a sensor no beam can reach")]
        public IEnumerator Fatal_JumpIntoB2BeforeLight_ResetThenMain()
        {
            yield return StartLevel();
            yield return Fatal("FatalEarlyDrop");
            Assert.AreEqual("Room_B2", RoomName);
            yield return ExpectStuckPrompt("Room_B2");
            yield return ResetAndAssertInitial();
            yield return Main();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3F3PlayTests : LevelC3FPlayTests
    {
        protected override string SceneName => LevelC3F3Autoplay.Id;
        protected override Vector3 Spawn => new Vector3(-18f, 20f, 0f);
        protected override Vector3 SpawnForward => Vector3.right;
        protected override C3FAutoplay AddRunner(GameObject go) => go.AddComponent<LevelC3F3Autoplay>();

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_ScoutThenRelayTheBeamDown_Completes()
        {
            yield return StartLevel();
            Assert.IsFalse(G.Socket("Socket_R_f").IsDiscovered, "R's roof panel is hidden from the overlook");
            yield return Main();
            Assert.AreEqual(3, Puzzle.Rotations);
            Assert.AreEqual(2, Puzzle.Connects, "E_r -> S_r scouting, R_r -> Q_r for the light");
            Assert.AreEqual(2, Puzzle.Folds);
            Assert.AreEqual(1, Puzzle.Cuts);
            // V26 (V25 r2): the pull-back opens the exit roof, rises high, and closes the roof within 3.4 s.
            var outro = Object.FindAnyObjectByType<ChapterOutroDirector>();
            Assert.IsNotNull(outro, "chapter outro director");
            yield return WaitUntil(() => outro.IsPlaying, 10f);
            Assert.IsTrue(outro.ExitCutawayOpen, "exit roof opens for the pull-back");
            Assert.IsTrue(outro.HighArc, "the Origami pull-back takes the high arc");
            yield return WaitUntil(() => !outro.ExitCutawayOpen, 6f);
            Assert.IsTrue(outro.IsPlaying, "the roof closes while the overview is still playing");
        }

        [UnityTest, Timeout(900000), AllowStuck("Q with no light chain: X's exit can never be powered")]
        public IEnumerator Fatal_ConnectOverlookToQ_WalkIn_ResetRestores()
        {
            yield return StartLevel();
            yield return Fatal("FatalEarlyQ");
            Assert.AreEqual("Room_Q", RoomName);
            yield return ExpectStuckPrompt("Room_Q");
            yield return ResetAndAssertInitial();
        }

        // Covers fatal families 2 (drop R -> Q with no light) and 4 (jump into the dark hall).
        // The hint already appears in Q (no beam can ever reach the hall from there) and stays on in X.
        [UnityTest, Timeout(900000), AllowStuck("dark pose: no beam can reach the hall from Q or X; 4 m cut above X, unpowered exit")]
        public IEnumerator Fatal_DarkPoseDropThenDarkHall_ResetRestores()
        {
            yield return StartLevel();
            yield return Fatal("FatalDarkDrop");
            Assert.AreEqual("Room_X", RoomName);
            yield return ExpectStuckPrompt("Room_X");
            yield return ResetAndAssertInitial();
        }

        // Issues #39 regression at the level scale: pose 4, full-speed run into T_f, then the dark hall.
        [UnityTest, Timeout(900000), AllowStuck("dark pose: no beam can reach the hall from Q or X; 4 m cut above X, unpowered exit")]
        public IEnumerator Fatal_DarkPose4_FullSpeedHatchRunIn_DropsThroughToDarkHall()
        {
            yield return StartLevel();
            yield return Fatal("FatalDarkDrop4");
            Assert.AreEqual("Room_X", RoomName);
            yield return ExpectStuckPrompt("Room_X");
        }

        [UnityTest, Timeout(900000), AllowStuck("pit K: only a ceiling cut")]
        public IEnumerator Fatal_FloorDecoyIntoPitK_ResetThenMain()
        {
            yield return StartLevel();
            yield return Fatal("FatalPit");
            Assert.AreEqual("Room_K", RoomName);
            yield return ExpectStuckPrompt("Room_K");
            yield return ResetAndAssertInitial();
            yield return Main();
        }
    }
}
