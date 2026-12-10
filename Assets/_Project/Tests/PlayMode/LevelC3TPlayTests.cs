using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Real controller / motor routes; no graph edits or authored discovery shortcuts.</summary>
    public abstract class LevelC3TPlayTests : LevelRobotFixture
    {
        protected static FoldController Fold => Object.FindAnyObjectByType<FoldController>();
        protected static SocketGazeDiscovery Gaze => Object.FindAnyObjectByType<SocketGazeDiscovery>();
        protected static MovableBody KeyBox => MovableBody.All.Single(b => b.Id == "Box_K");
        protected static PressurePlate KeyPlate => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_K");

        LevelLayout m_Layout;
        readonly Dictionary<string, bool> m_InitialDiscovery = new Dictionary<string, bool>();
        readonly Dictionary<string, (Vector3 position, Quaternion rotation)> m_RoomPoses = new Dictionary<string, (Vector3, Quaternion)>();
        readonly Dictionary<string, (Vector3 position, Quaternion rotation)> m_BoxPoses = new Dictionary<string, (Vector3, Quaternion)>();

        protected IEnumerator LoadRobot()
        {
            // sceneLoaded runs after Awake and before Start / Update: the same discovery state PuzzleDirector snapshots.
            m_InitialDiscovery.Clear();
            void CaptureInitialDiscovery(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != SceneName) return;
                foreach (var socket in G.Sockets) m_InitialDiscovery.Add(socket.SocketId, socket.IsDiscovered);
            }
            SceneManager.sceneLoaded += CaptureInitialDiscovery;
            try { yield return LoadAndSettle(); }
            finally { SceneManager.sceneLoaded -= CaptureInitialDiscovery; }
            Assert.AreEqual(G.Sockets.Count(), m_InitialDiscovery.Count, "captured every socket before level Start");
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.ClearInput();
            m_Layout = LevelLayout.FromJson(Graph.LevelJson.text);
            m_RoomPoses.Clear();
            m_BoxPoses.Clear();
            foreach (RoomShell room in Graph.Rooms) m_RoomPoses.Add(room.RoomId, (room.transform.position, room.transform.rotation));
            foreach (MovableBody box in MovableBody.All) m_BoxPoses.Add(box.Id, (box.transform.position, box.transform.rotation));
            Assert.AreEqual(0, Puzzle.Folds + Puzzle.Cuts + Puzzle.Connects + Puzzle.Rotations + Puzzle.Traversals,
                "no puzzle actions at level start");
        }

        protected IEnumerator DriveTo(Vector3 feet)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, 0.08f, Time.time + 12f);
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, 0.25f,
                $"reached {feet}, actual {Motor.FeetPosition}");
        }

        protected IEnumerator SeeFrom(Vector3 feet, string socket)
        {
            yield return DriveTo(feet);
            yield return WaitSeconds(0.2f);
            for (int attempt = 0; attempt < 3 && !G.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = C3TAutoplay.GazePoint(Gaze, Graph.FrameOf(socket), Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, $"Missing standing gaze line: {RoomName} -> {socket}, feet={Motor.FeetPosition}");
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " discovered by real dwell through glass");
            Camera.SetPitch(0f);
        }

        protected IEnumerator MakeFold(string source, string target, Action committed = null)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Fold.Enter(), "FOLD enters in " + RoomName);
            Assert.AreEqual(source, Fold.AimedPanel);
            Fold.Confirm();
            Assert.AreEqual(FoldMode.SelectTarget, Fold.Mode);
            Assert.IsTrue(Fold.SelectTarget(target), target + " is genuinely discovered and offered");
            Fold.Confirm();
            Assert.IsNotNull(Fold.LastResult);
            Assert.IsTrue(Fold.LastResult.Succeeded, $"{source} -> {target}: {Fold.LastResult.Rejection}");
            committed?.Invoke();
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 2f);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode, "waited for the 0.5 s hold");
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.IsFalse(Graph.IsHeldClosed(source) || Graph.IsMembraneSolid(source));
            Camera.SetPitch(0f);
        }

        protected IEnumerator MakeConnect(string source, string target)
        {
            Assert.AreEqual(G.Socket(source).RoomId, RoomName, source + " must be in the player's room before CONNECT");
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Connect.Enter());
            yield return null; // Like ConnectFromAim: Enter changes mode; Update refreshes AimedSocket.
            Assert.AreEqual(source, Connect.AimedSocket,
                $"CONNECT aim in {RoomName}, feet={Motor.FeetPosition}, eye={Camera.transform.position}");
            Connect.Confirm();
            Assert.IsTrue(Connect.SelectTarget(target));
            Connect.Confirm();
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Camera.SetPitch(0f);
        }

        protected IEnumerator CrossPanel(string source, string room, bool jump = false)
        {
            int before = Traversal.TraversalCount;
            DoorFrame frame = Graph.FrameOf(source);
            if (frame.Category == DoorCategory.Floor)
            {
                // Slow down at the hatch centre, rather than keeping W held after the fall maps to the ledge.
                float end = RobotTime + 8f;
                while (Traversal.TraversalCount == before && !Traversal.IsTransitioning && RobotTime < end)
                {
                    Vector3 to = Vector3.ProjectOnPlane(frame.Center - Motor.FeetPosition, Motor.Up);
                    if (to.magnitude < 0.08f) Motor.ClearInput();
                    else
                    {
                        FaceToward(frame.Center);
                        Motor.MoveInput = new Vector2(0f, Mathf.Clamp(to.magnitude / 0.8f, 0.25f, 1f));
                    }
                    yield return null;
                }
            }
            else
            {
                yield return DriveTo(frame.Center - frame.Normal * 1.8f);
                FaceToward(frame.Center + frame.Normal * 2f);
                Camera.SetPitch(0f);
                float end = RobotTime + 8f, nextJump = 0f;
                while (Traversal.TraversalCount == before && RobotTime < end)
                {
                    if (Traversal.IsTransitioning) Motor.ClearInput();
                    else
                    {
                        Motor.MoveInput = Vector2.up;
                        if (jump && Motor.IsGrounded && RobotTime >= nextJump
                            && Vector3.Dot(frame.Center - Motor.FeetPosition, frame.Normal) < 1f)
                        { Motor.RequestJump(); nextJump = RobotTime + 0.75f; }
                    }
                    yield return null;
                }
            }
            Motor.ClearInput();
            yield return WaitUntil(() => Traversal.TraversalCount == before + 1 && RoomName == room && !Traversal.IsTransitioning, 4f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount, $"{source} must cross once; blocked exit or unreachable sill at {Motor.FeetPosition}");
            Assert.AreEqual(room, RoomName);
            yield return WaitUntil(() => Motor.IsGrounded, 4f);
            Assert.IsTrue(Motor.IsGrounded, $"arrival must land in {room}, actual feet={Motor.FeetPosition}");
        }

        protected IEnumerator WalkOffSill(string socket)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            string room = RoomName;
            int before = Traversal.TraversalCount;
            // Arrival momentum may already have carried the player off the sill.
            if (Vector3.Dot(Motor.FeetPosition - frame.FloorPoint, -frame.Gravity) > 0.3f)
            {
                Vector3 inward = frame.Center - frame.Normal * 1.8f;
                Camera.SetPitch(0f);
                float end = RobotTime + 4f;
                try
                {
                    while (Vector3.Dot(Motor.FeetPosition - frame.FloorPoint, -frame.Gravity) > 0.05f && RobotTime < end)
                    {
                        Vector3 to = Vector3.ProjectOnPlane(inward - Motor.FeetPosition, Motor.Up);
                        FaceToward(inward);
                        Motor.MoveInput = to.magnitude < 0.08f ? Vector2.zero
                            : new Vector2(0f, Mathf.Clamp(to.magnitude / 0.8f, 0.25f, 1f));
                        yield return null;
                    }
                }
                finally { Motor.ClearInput(); }
            }
            yield return WaitUntil(() => Motor.IsGrounded, 4f);
            Assert.AreEqual(before, Traversal.TraversalCount, socket + ": walking inward must not traverse again");
            Assert.AreEqual(room, RoomName, socket + ": walking off the sill stays in the arrival room");
            Assert.IsTrue(Motor.IsGrounded, socket + $": must land after leaving the sill, feet={Motor.FeetPosition}");
        }

        protected IEnumerator HighPanelCannotDepart(string socket, float floorY)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            Assert.AreEqual(DoorClass.HighWall, frame.Class);
            Assert.AreEqual(1.6f, frame.Threshold, 0.001f);
            yield return DriveTo(frame.Center - frame.Normal * 0.7f);
            int before = Traversal.TraversalCount;
            FaceToward(frame.Center + frame.Normal);
            Camera.SetPitch(0f);
            float end = RobotTime + 3.5f, nextJump = 0f, highest = floorY;
            while (RobotTime < end)
            {
                Motor.MoveInput = Vector2.up;
                if (Motor.IsGrounded && RobotTime >= nextJump)
                { Motor.RequestJump(); nextJump = RobotTime + 0.75f; }
                highest = Mathf.Max(highest, Motor.FeetPosition.y);
                yield return null;
            }
            Motor.ClearInput();
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            Assert.AreEqual(before, Traversal.TraversalCount, "continuous jumps must not escape through " + socket);
            Assert.Less(highest, floorY + frame.Threshold, "jump apex remains below the sill");
            Assert.AreEqual(floorY + 0.01f, Motor.FeetPosition.y, 0.05f);
        }

        protected IEnumerator ResetAndAssertInitial()
        {
            // Freeze only automatic gaze during verification; otherwise spawn can legitimately rediscover a panel.
            var gaze = Gaze;
            bool enabled = gaze.enabled;
            gaze.enabled = false;
            bool blackFrame = false;
            var puzzle = Puzzle;
            void OnReset()
            {
                blackFrame = true;
                AssertRestoredSpace();
                foreach (var room in m_Layout.rooms)
                foreach (var door in room.doors)
                    Assert.AreEqual(m_InitialDiscovery[door.socketId], G.Socket(door.socketId).IsDiscovered,
                        door.socketId + " level-Start discovery snapshot on black frame");
            }
            puzzle.PuzzleReset += OnReset;
            int count = puzzle.ResetCount;
            try
            {
                puzzle.RequestReset();
                yield return WaitUntil(() => puzzle.ResetCount == count + 1 && puzzle.State == PuzzleState.Playing, 4f);
                Assert.IsTrue(blackFrame, "Reset applied its snapshot on the black frame");
                Assert.AreEqual(count + 1, puzzle.ResetCount);
                Assert.AreEqual(PuzzleState.Playing, puzzle.State);
                yield return WaitSeconds(0.3f);
                AssertRestoredSpace();
                Vector3 forward = Quaternion.Euler(0f, m_Layout.playerSpawn.yawDegrees, 0f) * Vector3.forward;
                AssertAtSpawn(m_Layout.playerSpawn.position, forward);
                string spawnRoom = Graph.PlayerRoom.RoomId;
                foreach (var room in m_Layout.rooms)
                foreach (var door in room.doors)
                    Assert.AreEqual(m_InitialDiscovery[door.socketId] || room.roomId == spawnRoom, G.Socket(door.socketId).IsDiscovered,
                        door.socketId + " Reset restores the Start snapshot, then rediscovers the spawn room");
                Assert.AreEqual(FoldMode.Idle, Fold.Mode);
                Assert.IsTrue(G.Sockets.All(s => !Graph.IsHeldClosed(s.SocketId)));
                Assert.IsFalse(Traversal.IsTransitioning);
                Assert.AreEqual(0, Traversal.Arming.Disarmed.Count);
                if (m_BoxPoses.Count > 0)
                {
                    Assert.IsFalse(KeyPlate.IsPressed);
                    Assert.IsFalse(G.IsPowered("Socket_X_01"));
                }
            }
            finally { puzzle.PuzzleReset -= OnReset; gaze.enabled = enabled; }
        }

        void AssertRestoredSpace()
        {
            Assert.AreEqual(m_Layout.connections.Count, G.Connections.Count());
            foreach (var edge in m_Layout.connections)
            {
                Assert.AreEqual(edge.b, G.PartnerOf(edge.a));
                Assert.AreEqual(edge.a, G.PartnerOf(edge.b));
            }
            Assert.AreEqual(0, G.ActiveFolds.Count, "no initial creases in any T level");
            foreach (var room in m_Layout.rooms)
            foreach (var door in room.doors)
            {
                string partner = m_Layout.connections.Where(e => e.a == door.socketId || e.b == door.socketId)
                    .Select(e => e.a == door.socketId ? e.b : e.a).SingleOrDefault();
                Assert.AreEqual(partner, G.PartnerOf(door.socketId), door.socketId + " initial link");
                Assert.IsFalse(G.IsCut(door.socketId), door.socketId + " no cuts");
                Assert.AreEqual(door.powered, G.IsPowered(door.socketId), door.socketId + " initial power");
                Assert.AreEqual(!G.IsTraversable(door.socketId), Graph.IsMembraneSolid(door.socketId), door.socketId + " membrane restored");
            }
            foreach (RoomShell room in Graph.Rooms)
            {
                Assert.AreEqual(room.InitialPose, room.Pose, room.RoomId + " pose");
                Assert.Less(Vector3.Distance(m_RoomPoses[room.RoomId].position, room.transform.position), 1e-4f);
                Assert.Less(Quaternion.Angle(m_RoomPoses[room.RoomId].rotation, room.transform.rotation), 0.01f);
            }
            Assert.AreEqual(m_BoxPoses.Count, MovableBody.All.Count);
            foreach (MovableBody box in MovableBody.All)
            {
                Assert.Less(Vector3.Distance(m_BoxPoses[box.Id].position, box.transform.position), 0.04f, box.Id + " reset position");
                Assert.Less(Quaternion.Angle(m_BoxPoses[box.Id].rotation, box.transform.rotation), 0.01f);
                Assert.IsFalse(box.InStasis);
                Assert.AreEqual(0, box.Traversal.TraversalCount);
            }
        }

        protected IEnumerator RunMain()
        {
            bool? passed = null;
            string reason = null;
            var lines = new List<string>();
            int[] counts = null;
            var puzzle = Puzzle;
            int[] before = { puzzle.Folds, puzzle.Connects, puzzle.Traversals, puzzle.Cuts, puzzle.Rotations };
            void Finished(AutoplayRunner run)
            {
                if (run.LevelId != SceneName) return;
                passed = run.Passed;
                reason = run.FailReason;
            }
            void Complete(GoalZone _) => counts = new[] { puzzle.Folds, puzzle.Connects, puzzle.Traversals, puzzle.Cuts, puzzle.Rotations };
            void Capture(string line, string stack, LogType type) { if (line.StartsWith("[Playtest] ")) lines.Add(line); }
            AutoplayRunner.Finished += Finished;
            puzzle.Completed += Complete;
            Application.logMessageReceived += Capture;
            try
            {
                var go = new GameObject("C3T test autoplay");
                if (SceneName == LevelC3T1Autoplay.Id) go.AddComponent<LevelC3T1Autoplay>();
                else if (SceneName == LevelC3T2Autoplay.Id) go.AddComponent<LevelC3T2Autoplay>();
                else go.AddComponent<LevelC3T3Autoplay>();
                yield return WaitUntil(() => passed.HasValue, 240f);
                Assert.AreEqual(true, passed, reason ?? "main-solution robot timed out in game time");
                Assert.IsNotNull(counts, "PASS requires PuzzleDirector completion");
                int connects = SceneName == LevelC3T3Autoplay.Id ? 1 : 0;
                int traversals = connects == 1 ? 5 : 2;
                CollectionAssert.AreEqual(new[] { 2, connects, traversals, 0, 0 }, counts.Zip(before, (after, start) => after - start),
                    "main-solution action counts");
                foreach (string verb in new[] { "fold", "connect", "traverse" })
                {
                    string[] events = lines.Where(l => l.StartsWith("[Playtest] " + verb + " ")).ToArray();
                    int expected = verb == "fold" ? 2 : verb == "connect" ? connects : traversals;
                    Assert.AreEqual(expected, events.Length, string.Join("\n", events));
                    Assert.IsTrue(events.All(l => l.Contains("result=ok")), string.Join("\n", events));
                }
                Assert.IsFalse(lines.Any(l => l.StartsWith("[Playtest] reset ")), "main solution does not reset");
            }
            finally
            {
                AutoplayRunner.Finished -= Finished;
                if (puzzle != null) puzzle.Completed -= Complete;
                Application.logMessageReceived -= Capture;
            }
        }

        // Read-only gaze sweep. Disable the dwell updater so an early discovery cannot hide a later forbidden ray.
        protected IEnumerator AssertHidden(string socket, float minX, float maxX, float minZ, float maxZ, params float[] heights)
        {
            Assert.IsFalse(G.Socket(socket).IsDiscovered, socket + " must still be unknown before the sweep");
            var gaze = Gaze;
            bool enabled = gaze.enabled;
            gaze.enabled = false;
            DoorFrame frame = Graph.FrameOf(socket);
            Vector3 origin = Graph.PlayerRoom.transform.position;
            try
            {
                foreach (float height in heights)
                for (float x = minX; x <= maxX + 0.001f; x += 0.3f)
                {
                    for (float z = minZ; z <= maxZ + 0.001f; z += 0.3f)
                    for (int i = -4; i <= 4; i++)
                    for (int j = -4; j <= 4; j++)
                    {
                        Vector3 eye = origin + new Vector3(x, height, z);
                        Vector3 point = frame.Center + frame.Right * (i * (frame.Width * 0.5f + 0.2f) / 4f)
                            + frame.Up * (j * (frame.Height * 0.5f + 0.2f) / 4f);
                        Assert.AreNotEqual(socket, gaze.FindGazedSocket(eye, (point - eye).normalized),
                            $"Forbidden early sightline {RoomName} -> {socket}: eye={eye}, target={point}");
                    }
                    yield return null;
                }
            }
            finally { gaze.enabled = enabled; }
        }

        protected IEnumerator EnterR()
        {
            yield return SeeFrom(new Vector3(-3.64f, 0f, -1.64f), "Socket_R_f1");
            yield return MakeFold("Socket_H_f1", "Socket_R_f1");
            yield return CrossPanel("Socket_H_f1", "Room_R");
            yield return DriveTo(new Vector3(12f, 0f, 0f));
        }

        protected IEnumerator EnterK()
        {
            yield return SeeFrom(new Vector3(8.36f, 0f, 1.86f), "Socket_K_01");
            yield return MakeConnect("Socket_R_01", "Socket_K_01");
            yield return CrossPanel("Socket_R_01", "Room_K");
        }

        protected IEnumerator PushBoxOntoPlate()
        {
            yield return DriveTo(new Vector3(26f, 0f, -2.2f));
            yield return DriveTo(new Vector3(22f, 0f, -2.2f));
            yield return DriveTo(ObjectPushRobot.PushStance(Motor, KeyBox, Vector3.forward));
            FaceToward(Motor.FeetPosition + Vector3.forward);
            float end = RobotTime + 12f;
            bool pushed = false;
            while (KeyBox.transform.position.z < 1.92f && RobotTime < end)
            {
                Motor.MoveInput = Vector2.up;
                pushed |= KeyBox.IsBeingPushed;
                yield return null;
            }
            Motor.ClearInput();
            yield return WaitSeconds(0.4f);
            Assert.IsTrue(pushed, "player collision hook actually pushed Box_K");
            Assert.IsTrue(KeyBox.IsGrounded);
            Assert.Less(Vector3.Distance(KeyBox.transform.position, new Vector3(24f, 0.5f, 2f)), 0.25f,
                "Box_K must cross the 0.06 m tray rim; do not teleport it onto the plate");
            yield return DriveTo(new Vector3(22f, 0f, 0f));
            yield return WaitSeconds(0.5f);
            Assert.IsTrue(KeyPlate.IsPressed && G.IsPowered("Socket_X_01"), "box supplies power with player away, beyond the 0.1 s debounce");
            Assert.AreEqual("Room_K", KeyBox.Room.RoomId);
            Assert.AreEqual(0, KeyBox.Traversal.TraversalCount);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3T1PlayTests : LevelC3TPlayTests
    {
        protected override string SceneName => LevelC3T1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_TwoFoldsTwoTraversals_Completes()
        { yield return LoadRobot(); yield return RunMain(); }

        // The documented fatal list is empty. Exercise the high arrival and capacity replacement, then Reset + solve.
        [UnityTest, Timeout(900000)]
        public IEnumerator HighArrival_OldPanelClosesInView_ResetThenMainCompletes()
        {
            yield return LoadRobot();
            yield return SeeFrom(new Vector3(-3.64f, 0f, -1.64f), "Socket_P_f1");
            yield return MakeFold("Socket_H_f1", "Socket_P_f1");
            yield return CrossPanel("Socket_H_f1", "Room_P");
            Assert.IsTrue(Traversal.LastResult.Compatible);
            yield return WalkOffSill("Socket_P_f1");
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f,
                $"P arrival lands on the floor after walking off the 1.6 m sill, feet={Motor.FeetPosition}");
            yield return HighPanelCannotDepart("Socket_P_f1", 0f);
            Assert.AreEqual("Room_P", RoomName);
            yield return SeeFrom(new Vector3(8.36f, 0f, -3.64f), "Socket_X_f1");
            yield return DriveTo(new Vector3(8.75f, 0f, -3f));
            yield return AimAt(Graph.FrameOf("Socket_P_f2").Center);
            var camera = Camera.GetComponent<UnityEngine.Camera>();
            foreach (string socket in new[] { "Socket_P_f1", "Socket_P_f2" })
            {
                Vector3 viewport = camera.WorldToViewportPoint(Graph.FrameOf(socket).Center);
                Assert.Greater(viewport.z, 0f);
                Assert.That(viewport.x, Is.InRange(0f, 1f), socket + " visible in the same default-FOV view");
                Assert.That(viewport.y, Is.InRange(0f, 1f));
            }
            yield return MakeFold("Socket_P_f2", "Socket_X_f1", () =>
            {
                Assert.IsTrue(Graph.IsMembraneSolid("Socket_P_f1") && Graph.IsMembraneSolid("Socket_H_f1"), "old crease closes at confirmation");
                Assert.IsTrue(Graph.IsHeldClosed("Socket_P_f2"), "new crease waits for Fold animation");
            });
            Assert.AreEqual(1, G.ActiveFolds.Count);
            yield return ResetAndAssertInitial();
            yield return RunMain();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator SpawnSightlines_OnlyPHighPanelUnlocksProgress()
        {
            yield return LoadRobot();
            yield return AssertHidden("Socket_P_f2", -3.64f, 3.64f, -3.64f, 3.64f, 1.65f, 2.2f, 2.75f);
            yield return AssertHidden("Socket_X_f1", -3.64f, 3.64f, -3.64f, 3.64f, 1.65f, 2.2f, 2.75f);
            yield return SeeFrom(new Vector3(-3.64f, 0f, -1.64f), "Socket_P_f1");
        }

        [UnityTest]
        public IEnumerator SpawnView_DiscoversP1WithoutMovingOrTurning_WithinOneAndHalfSeconds()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            float start = RobotTime;
            Vector3 spawn = Motor.FeetPosition;
            Vector3 forward = Camera.transform.forward;
            Assert.AreEqual(SceneName, ActiveScene);

            yield return WaitUntil(() => G.Socket("Socket_P_f1").IsDiscovered, 1.5f);
            Assert.IsTrue(G.Socket("Socket_P_f1").IsDiscovered,
                $"P-1 must be discovered from spawn facing without moving or turning (elapsed={RobotTime - start:F2}s)");
            Assert.LessOrEqual(RobotTime - start, 1.5f);
            Assert.Less(Vector3.Distance(spawn, Motor.FeetPosition), 0.05f, "player did not move");
            Assert.Less(Vector3.Angle(forward, Camera.transform.forward), 1f, "player did not turn");
            yield return null;

            string foldKey = Motor.GetComponent<PlayerInputController>().BindingLabel("FoldMode");
            Assert.AreEqual(UiText.Get("hint.fold", foldKey), Hud.TutorialText);
            StringAssert.Contains("through a window", Hud.TutorialText);
            StringAssert.Contains("隔着窗户", UiText.Get(UiLanguage.Chinese, "hint.fold", foldKey));
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3T2PlayTests : LevelC3TPlayTests
    {
        protected override string SceneName => LevelC3T2Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_SelfFoldToLedge_JumpFromHighPanel_Completes()
        { yield return LoadRobot(); yield return RunMain(); }

        static void AssertOnLedge(string context)
        {
            Assert.AreEqual("Room_L", RoomName);
            Assert.IsTrue(Motor.IsGrounded, context + ": no-input arrival must land on Ledge_L");
            Assert.AreEqual(3.21f, Motor.FeetPosition.y, 0.06f,
                context + $": fell off Ledge_L (x=[0.5,5], y=3.2), feet={Motor.FeetPosition}");
            Assert.That(Motor.FeetPosition.x, Is.InRange(0.5f, 4.66f), context + $": stays over the ledge, feet={Motor.FeetPosition}");
        }

        // No fatal entries are documented for T2. This checks the physical elevator and repeats the main after Reset.
        [UnityTest, Timeout(900000)]
        public IEnumerator Elevator_NoMovementLanding_ClearOldOpening_ResetThenMainCompletes()
        {
            yield return LoadRobot();
            yield return MakeFold("Socket_L_f1", "Socket_L_f2");
            yield return CrossPanel("Socket_L_f1", "Room_L");
            Assert.IsFalse(Traversal.LastResult.Compatible, "floor -> wall uses gravity-first mapping");
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_L_f2").Class);
            AssertOnLedge("normal walk-in hatch speed");
            yield return SeeFrom(new Vector3(2.5f, 3.2f, -4.4f), "Socket_X_f1");
            yield return DriveTo(new Vector3(3.5f, 3.2f, -2f));
            Assert.IsFalse(Fold.IsOccupied("Socket_L_f2"), "walk clear before closing the elevator");
            yield return MakeFold("Socket_L_f2", "Socket_X_f1");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_L_f1"));
            yield return CrossPanel("Socket_L_f2", "Room_X", jump: true);
            Assert.AreEqual(3.21f, Motor.FeetPosition.y, 0.06f, "ledge jump arrives on X's raised floor");
            yield return ResetAndAssertInitial();
            yield return RunMain();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MaxExitSpeed_CentreHatch_LandsOnLedgeWithoutInput()
        { yield return MaxSpeedLanding(0f); }

        [UnityTest, Timeout(900000)]
        public IEnumerator MaxExitSpeed_NorthHatchEdge_LandsOnLedgeWithoutInput()
        { yield return MaxSpeedLanding(0.65f); }

        [UnityTest, Timeout(900000)]
        public IEnumerator MaxExitSpeed_SouthHatchEdge_LandsOnLedgeWithoutInput()
        { yield return MaxSpeedLanding(-0.65f); }

        IEnumerator MaxSpeedLanding(float lateral)
        {
            yield return LoadRobot();
            yield return MakeFold("Socket_L_f1", "Socket_L_f2");
            int before = Traversal.TraversalCount;
            // Focused physics setup only: start a falling capsule inside the real hatch, with no MoveInput.
            // Main / fatal routes never place the player. Traversal, cap, exit collision and landing stay real.
            Motor.ClearInput();
            Motor.Place(new Vector3(-2f, 2.9f, -2f + lateral), Quaternion.identity, Vector3.down * 8f);
            yield return WaitUntil(() => Traversal.TraversalCount > before, 3f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount, "high ledge exit box must not report ExitBlocked");
            Assert.AreEqual(DoorTraversalSolver.WallExitMaxSpeed, Traversal.LastResult.Velocity.magnitude, 0.001f);
            // Where the player ends up, not where they first touch down: an 8 m/s arrival lands still moving at 8 m/s
            // and brakes for ~0.75 m (with Ledge_L x=[2,5] it landed near the edge and slid off).
            yield return WaitUntil(() => Motor.IsGrounded, 4f);
            yield return WaitUntil(() => !Motor.IsGrounded || Motor.HorizontalSpeed < 0.01f, 2f);
            yield return WaitSeconds(0.3f);
            AssertOnLedge("8 m/s exit, hatch offsetZ=" + lateral);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FloorSightlines_HideXIncludingJumpAndArrivalHeights()
        {
            yield return LoadRobot();
            yield return AssertHidden("Socket_X_f1", -4.64f, 1.64f, -4.64f, 4.64f, 1.65f, 2.2f, 2.75f, 3.3f);
            yield return SeeFrom(new Vector3(-4.64f, 0f, 0.86f), "Socket_S_f1");
            // The west high-door arrival recess is also below the high window.
            Assert.IsFalse(C3TAutoplay.GazePoint(Gaze, Graph.FrameOf("Socket_X_f1"), new Vector3(-4.9f, 3.3f, -3.6f), "Socket_X_f1").HasValue);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator SideRoomFixedReturn_LandsAwayFromHatch_ThenElevatorStillWorks()
        {
            yield return LoadRobot();
            yield return SeeFrom(new Vector3(-4.64f, 0f, 0.86f), "Socket_S_f1");
            yield return MakeFold("Socket_L_f1", "Socket_S_f1");
            yield return CrossPanel("Socket_L_f1", "Room_S");
            yield return HighPanelCannotDepart("Socket_S_f1", 0f);
            yield return CrossPanel("Socket_S_01", "Room_L");
            yield return WalkOffSill("Socket_L_01");
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f,
                $"Fixed return lands on L's floor after walking off the 1.6 m sill, feet={Motor.FeetPosition}");
            Assert.AreEqual(-3.6f, Motor.FeetPosition.z, 0.15f, "fixed return misses the still-open floor hatch");
            Assert.AreEqual("Socket_L_01", G.PartnerOf("Socket_S_01"));
            yield return DriveTo(new Vector3(0f, 0f, -3.8f));
            yield return MakeFold("Socket_L_f1", "Socket_L_f2");
            yield return CrossPanel("Socket_L_f1", "Room_L");
            AssertOnLedge("recovery via S's Fixed door");
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3T3PlayTests : LevelC3TPlayTests
    {
        protected override string SceneName => LevelC3T3Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_TwoFoldsOneConnectFiveTraversals_Completes()
        { yield return LoadRobot(); yield return RunMain(); }

        [UnityTest, Timeout(900000), AllowStuck("T: its fold panel sits 1.6 m up, blocks too tall to climb")]
        public IEnumerator FatalFromR_HighCompartmentHasNoDeparture_ResetThenMainCompletes()
        { yield return FatalRoute("Room_R"); }

        [UnityTest, Timeout(900000), AllowStuck("T: its fold panel sits 1.6 m up, blocks too tall to climb")]
        public IEnumerator FatalFromH_HighCompartmentHasNoDeparture_ResetThenMainCompletes()
        { yield return FatalRoute("Room_H"); }

        [UnityTest, Timeout(900000), AllowStuck("T: its fold panel sits 1.6 m up, blocks too tall to climb")]
        public IEnumerator FatalFromV_HighCompartmentHasNoDeparture_ResetBoxAndPowerThenMainCompletes()
        { yield return FatalRoute("Room_V"); }

        IEnumerator FatalRoute(string origin)
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return SeeFrom(new Vector3(8.36f, 0f, 1.86f), "Socket_K_f1");
            string source = "Socket_R_f1";
            if (origin == "Room_H")
            {
                yield return CrossPanel("Socket_R_f1", "Room_H");
                yield return DriveTo(new Vector3(0f, 0f, 0f));
                source = "Socket_H_f1";
            }
            else if (origin == "Room_V")
            {
                yield return EnterK();
                yield return PushBoxOntoPlate();
                yield return SeeFrom(new Vector3(21.36f, 0f, -3.64f), "Socket_V_f1");
                yield return DriveTo(new Vector3(26f, 0f, -1f));
                yield return CrossPanel("Socket_K_01", "Room_R");
                yield return DriveTo(new Vector3(12f, 0f, 0f));
                yield return MakeFold("Socket_R_f1", "Socket_V_f1");
                Assert.AreEqual("Socket_K_01", G.PartnerOf("Socket_R_01"), "Fold preserves CONNECT return route");
                yield return CrossPanel("Socket_R_f1", "Room_V");
                yield return DriveTo(new Vector3(24f, 0f, 12f));
                source = "Socket_V_f1";
            }
            Assert.AreEqual(origin, RoomName);
            yield return MakeFold(source, "Socket_K_f1");
            yield return CrossPanel(source, "Room_T");
            yield return WalkOffSill("Socket_K_f1");
            Assert.AreEqual(5.01f, Motor.FeetPosition.y, 0.06f,
                $"after walking off the 6.6 m sill, fatal landing is on T's 5 m floor above K, feet={Motor.FeetPosition}");
            Assert.AreEqual(1, Graph.PlayerRoom.Doors.Count);
            Assert.IsTrue(Graph.PlayerRoom.Doors.All(d => Graph.FrameOf(d.socketId).Class == DoorClass.HighWall), "T has no low door or floor hatch to depart");
            Assert.AreEqual(0, Graph.PlayerRoom.GetComponentsInChildren<WindowGlass>().Length, "no window to discover a new escape route");
            yield return HighPanelCannotDepart("Socket_K_f1", 5f);
            Assert.AreEqual("Room_T", RoomName, "sole high panel cannot be reached from T's floor");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "this is a dead state, not a completed level");
            Assert.AreEqual("Room_K", KeyBox.Room.RoomId, "the box never follows the player into T");
            yield return ResetAndAssertInitial();
            yield return RunMain();
        }

        [Exhaustive] // 31 s (2026-12-05)
        [UnityTest, Timeout(900000)]
        public IEnumerator Sightlines_HAndRCannotDiscoverVFold_DecoyAndRedDoorVisibleFromR()
        {
            yield return LoadRobot();
            yield return AssertHidden("Socket_K_f1", -3.64f, 3.64f, -3.64f, 3.64f, 1.65f, 2.75f);
            yield return AssertHidden("Socket_V_f1", -3.64f, 3.64f, -3.64f, 3.64f, 1.65f, 2.75f);
            yield return EnterR();
            yield return AssertHidden("Socket_V_f1", -3.64f, 3.64f, -3.64f, 3.64f, 1.65f, 2.75f);
            yield return SeeFrom(new Vector3(8.36f, 0f, 1.86f), "Socket_K_01");
            yield return SeeFrom(new Vector3(8.36f, 0f, 1.86f), "Socket_K_f1");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator NoBoxInV_ExitUnpowered_FoldAndRedReturnRecoverWithoutReset()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return EnterK();
            yield return SeeFrom(new Vector3(21.36f, 0f, -3.64f), "Socket_V_f1");
            yield return DriveTo(new Vector3(26f, 0f, -1f));
            yield return CrossPanel("Socket_K_01", "Room_R");
            yield return DriveTo(new Vector3(12f, 0f, 0f));
            yield return MakeFold("Socket_R_f1", "Socket_V_f1");
            yield return CrossPanel("Socket_R_f1", "Room_V");
            Assert.IsFalse(G.IsPowered("Socket_X_01"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_V_01") && Graph.IsMembraneSolid("Socket_X_01"));
            yield return DriveTo(new Vector3(27.3f, 0f, 12f));
            FaceToward(new Vector3(30f, 0f, 12f));
            int before = Traversal.TraversalCount;
            Motor.MoveInput = Vector2.up;
            yield return WaitSeconds(0.8f);
            Motor.ClearInput();
            Assert.AreEqual(before, Traversal.TraversalCount, "offline Fixed exit actually blocks the player");
            Assert.AreEqual("Room_V", RoomName);
            // No Reset needed: existing Fold returns to R and the red route still returns to K.
            yield return CrossPanel("Socket_V_f1", "Room_R");
            yield return CrossPanel("Socket_R_01", "Room_K");
            yield return PushBoxOntoPlate();
            yield return DriveTo(new Vector3(26f, 0f, -1f));
            yield return CrossPanel("Socket_K_01", "Room_R");
            yield return CrossPanel("Socket_R_f1", "Room_V");
            yield return CrossPanel("Socket_V_01", "Room_X");
            Assert.AreEqual(0, Puzzle.ResetCount);
            // The key remains on its plate after the player traverses three other rooms.
            Assert.IsTrue(KeyPlate.IsPressed && G.IsPowered("Socket_X_01"));
            Assert.IsTrue(KeyBox.IsGrounded);
            Assert.Less(Vector3.Distance(KeyBox.transform.position, new Vector3(24f, 0.5f, 2f)), 0.25f);
            Motor.GetComponent<PlayerInputController>().enabled = true;
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator SpawnView_DiscoversR1WithoutMovingOrTurning_WithinOneAndHalfSeconds()
        {
            yield return SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
            float start = RobotTime;
            Vector3 spawn = Motor.FeetPosition;
            Vector3 forward = Camera.transform.forward;
            Assert.AreEqual(SceneName, ActiveScene);

            yield return WaitUntil(() => G.Socket("Socket_R_f1").IsDiscovered, 1.5f);
            Assert.IsTrue(G.Socket("Socket_R_f1").IsDiscovered,
                $"R-1 must be discovered from spawn facing without moving or turning (elapsed={RobotTime - start:F2}s)");
            Assert.LessOrEqual(RobotTime - start, 1.5f);
            Assert.Less(Vector3.Distance(spawn, Motor.FeetPosition), 0.05f, "player did not move");
            Assert.Less(Vector3.Angle(forward, Camera.transform.forward), 1f, "player did not turn");
        }
    }
}
