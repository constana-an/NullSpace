using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Puzzles;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1B1PlayTests : LevelC1BPlayTests
    {
        protected override string SceneName => "Level_C1_B1_BurnTheBridge";

        protected override Dictionary<string, string[]> Visible => new Dictionary<string, string[]>
        {
            { "Room_H", new[] { "Socket_A_01", "Socket_A_02", "Socket_D_01" } },
            { "Room_A", new[] { "Socket_D_01" } },
            { "Room_D", new[] { "Socket_A_01", "Socket_B_01", "Socket_B_02" } },
            { "Room_B", new[] { "Socket_D_01" } },
            { "Room_K", new[] { "Socket_X_01" } },
            { "Room_X", new[] { "Socket_B_01", "Socket_B_02", "Socket_K_01" } },
        };
        protected override string[][] States => new[]
        {
            new string[0],
            new[] { "Socket_H_01", "Socket_D_01" },
            new[] { "Socket_H_01", "Socket_D_01", "Socket_D_01", "Socket_B_01" },
            new[] { "Socket_H_01", "Socket_D_01", "Socket_D_01", "Socket_B_01", "Socket_K_01", "Socket_X_01" },
            new[] { "Socket_D_01", "Socket_B_02" }, // burn the bridge
            new[] { "Socket_H_01", "Socket_A_01" },
        };

        [UnityTest, AllowStuck("A: a high red door and a red ceiling hatch only")]
        public IEnumerator DecoyAndBurnBridge_HighDoorsCannotDepart_ResetRestoresLinksAndDiscovery()
        {
            yield return LoadAndSettle();
            AssertInitial();
            Link("Socket_H_01", "Socket_A_01");
            yield return WalkTo(new Vector3(0f, 0f, 2.5f));
            yield return Cross(new Vector3(0f, 0f, 7f), "Room_A");
            yield return HighDoorCheck("Socket_A_01", "Room_A");
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_A_02").Class);
            yield return PushAgainst(Graph.FrameOf("Socket_A_02").Center, 7f, jump: true);
            Assert.AreEqual("Room_A", RoomName, "neither high wall nor ceiling hatch permits escape");
            yield return ResetByKey();
            AssertInitial();

            // Arrange discovery only; every crossing and landing still uses the real motor and geometry.
            Link("Socket_H_01", "Socket_B_01");
            yield return WalkTo(new Vector3(0f, 0f, 2.5f));
            yield return Cross(new Vector3(0f, 0f, 7f), "Room_B");
            yield return HighDoorCheck("Socket_B_01", "Room_B");
            Link("Socket_B_02", "Socket_D_01");
            Assert.IsNull(G.PartnerOf("Socket_K_01"), "replacing the bridge strands its hidden end");
            Assert.IsFalse(G.Socket("Socket_K_01").IsDiscovered);
            Assert.IsFalse(G.Socket("Socket_X_01").IsDiscovered);
            yield return ResetByKey();
            AssertInitial();
        }

        void AssertInitial()
        {
            Assert.AreEqual("Room_H", RoomName);
            AssertAtSpawn(new Vector3(0f, 0f, -1.5f), Vector3.forward);
            AssertLinksAndDiscovery("Socket_H_01", new[] { "Socket_B_02", "Socket_K_01" });
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Autoplay_Main_ThreeConnectsFourTraversals() { yield return RunAutoplay(4); }

        [UnityTest, Timeout(900000)]
        [Exhaustive] // ~70 s (2026-12-03)
        public IEnumerator Sightlines_AllRooms_InEachOfSixConnectionStates() { yield return SightlineSweep(); }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC1B2PlayTests : LevelC1BPlayTests
    {
        protected override string SceneName => "Level_C1_B2_TheRelay";

        protected override Dictionary<string, string[]> Visible => new Dictionary<string, string[]>
        {
            { "Room_S", new[] { "Socket_W_01", "Socket_E_01" } },
            { "Room_W", new[] { "Socket_N_01" } },
            { "Room_N", new string[0] },
            { "Room_K", new[] { "Socket_X_01" } },
            { "Room_E", new string[0] },
            { "Room_X", new[] { "Socket_K_01", "Socket_K_02", "Socket_E_02" } },
        };
        protected override string[][] States => new[]
        {
            new string[0],
            new[] { "Socket_S_01", "Socket_W_01" },
            new[] { "Socket_S_01", "Socket_W_01", "Socket_W_01", "Socket_N_01" },
            new[] { "Socket_S_01", "Socket_W_01", "Socket_W_01", "Socket_N_01", "Socket_E_01", "Socket_X_01" },
            new[] { "Socket_S_01", "Socket_W_01", "Socket_W_01", "Socket_N_01", "Socket_N_02", "Socket_S_01" }, // burn
            new[] { "Socket_S_01", "Socket_E_01" },
        };

        [UnityTest]
        public IEnumerator RecoveryRoute_ContinuesThroughHighDoorsAndFixedChute_ToGoal()
        {
            yield return LoadAndSettle();
            AssertInitial();
            var before = G.Connections.ToArray();
            Assert.AreEqual(ConnectRejection.NotReconfigurable, Graph.TryConnect("Socket_K_02", "Socket_X_01").Rejection);
            CollectionAssert.AreEquivalent(before, G.Connections, "rejected Fixed rewiring changes nothing");
            // Both E and W are genuinely discovered from S, then CONNECT is driven through the input UI.
            yield return DiscoverFrom(new Vector3(1.5f, 0f, -2f), "Socket_W_01");
            yield return DiscoverFrom(new Vector3(-3.64f, 0f, -2.64f), "Socket_E_01");
            yield return WalkTo(new Vector3(0f, 0f, -1f));
            yield return ConnectByInput("Socket_S_01", "Socket_E_01");
            yield return Cross(new Vector3(0f, 0f, -6f), "Room_E");
            yield return WalkTo(new Vector3(7.5f, 0f, 9f));
            yield return ConnectByInput("Socket_E_01", "Socket_W_01");
            yield return Cross(new Vector3(3f, 0f, 9f), "Room_W");
            yield return DiscoverFrom(new Vector3(-11.4f, 0f, 9f), "Socket_N_01");
            yield return WalkTo(new Vector3(-9f, 0f, 9f));
            yield return ConnectByInput("Socket_W_01", "Socket_N_01");
            yield return WalkTo(new Vector3(-7.5f, 0f, 9f));
            yield return Cross(new Vector3(-3f, 0f, 9f), "Room_N");
            yield return HighDoorCheck("Socket_N_01", "Room_N");
            yield return WalkTo(new Vector3(0f, 0f, 19.5f));
            yield return Cross(new Vector3(0f, 0f, 24f), "Room_K");
            yield return HighDoorCheck("Socket_K_01", "Room_K");
            yield return DiscoverFrom(new Vector3(8f, 0f, 18f), "Socket_X_01");
            yield return WalkTo(new Vector3(10.5f, 0f, 19.5f));
            yield return Cross(new Vector3(10.5f, 0f, 24f), "Room_E");
            yield return HighDoorCheck("Socket_E_02", "Room_E");
            yield return WalkTo(new Vector3(9f, 0f, 9f));
            yield return ConnectByInput("Socket_E_01", "Socket_X_01");
            yield return WalkTo(new Vector3(7.5f, 0f, 9f));
            yield return Cross(new Vector3(3f, 0f, 9f), "Room_X");
            Assert.AreEqual(4, Puzzle.Connects, "recovery adds one connect to the main solution");
            Assert.AreEqual(0, Puzzle.ResetCount, "recovery needs no reset");
            yield return WalkOntoGoal();
        }

        [UnityTest, AllowStuck("this fixture deliberately strands undiscovered K before Reset")]
        public IEnumerator BurnBaton_InN_StrandsUndiscoveredK_ResetRestoresBothBridges()
        {
            yield return LoadAndSettle();
            AssertInitial();
            yield return DiscoverFrom(new Vector3(1.5f, 0f, -2f), "Socket_W_01");
            yield return WalkTo(new Vector3(0f, 0f, -1f));
            yield return ConnectByInput("Socket_S_01", "Socket_W_01");
            yield return Cross(new Vector3(0f, 0f, -6f), "Room_W");
            yield return DiscoverFrom(new Vector3(-11.4f, 0f, 9f), "Socket_N_01");
            yield return WalkTo(new Vector3(-9f, 0f, 9f));
            yield return ConnectByInput("Socket_W_01", "Socket_N_01");
            yield return WalkTo(new Vector3(-7.5f, 0f, 9f));
            yield return Cross(new Vector3(-3f, 0f, 9f), "Room_N");
            yield return WalkTo(new Vector3(0f, 0f, 18f));
            yield return ConnectByInput("Socket_N_02", "Socket_S_01");
            Assert.IsNull(G.PartnerOf("Socket_K_01"));
            Assert.IsFalse(G.Socket("Socket_K_01").IsDiscovered);
            Assert.IsFalse(G.Socket("Socket_X_01").IsDiscovered);
            Assert.AreEqual("Socket_E_02", G.PartnerOf("Socket_K_02"), "Fixed chute survives a red rewire");
            yield return ResetByKey();
            AssertInitial();
        }

        void AssertInitial()
        {
            Assert.AreEqual("Room_S", RoomName);
            AssertAtSpawn(new Vector3(0f, 0f, -1f), Vector3.forward);
            AssertLinksAndDiscovery("Socket_S_01", new[] { "Socket_N_02", "Socket_K_01", "Socket_K_02", "Socket_E_02" });
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Autoplay_Main_ThreeConnectsFiveTraversals_IncludingFixedChute() { yield return RunAutoplay(5); }

        [UnityTest, Timeout(900000)]
        [Exhaustive] // ~70 s (2026-12-03)
        public IEnumerator Sightlines_AllRooms_InEachOfSixConnectionStates() { yield return SightlineSweep(); }
    }

    public abstract class LevelC1BPlayTests : LevelRobotFixture
    {
        protected abstract Dictionary<string, string[]> Visible { get; }
        // Each state applies these source/target pairs in order to the initial snapshot.
        protected abstract string[][] States { get; }

        protected static void Link(string source, string target)
        {
            G.Discover(source);
            G.Discover(target);
            Assert.AreEqual(ConnectRejection.None, Graph.TryConnect(source, target).Rejection, source + " -> " + target);
            Assert.AreEqual(target, G.PartnerOf(source));
        }

        protected IEnumerator Cross(Vector3 toward, string room)
        {
            yield return WalkThrough(toward, Traversal.TraversalCount + 1, 12f);
            Assert.AreEqual(room, RoomName);
        }

        protected static void AssertLinksAndDiscovery(string known, string[] pairs)
        {
            Assert.AreEqual(pairs.Length / 2, G.Connections.Count());
            for (int i = 0; i < pairs.Length; i += 2)
            {
                Assert.AreEqual(pairs[i + 1], G.PartnerOf(pairs[i]));
                Assert.AreEqual(pairs[i], G.PartnerOf(pairs[i + 1]));
                Assert.IsFalse(Graph.IsMembraneSolid(pairs[i]));
                Assert.IsFalse(Graph.IsMembraneSolid(pairs[i + 1]));
            }
            foreach (DoorSocketInfo socket in G.Sockets)
            {
                Assert.AreEqual(socket.SocketId == known, socket.IsDiscovered, socket.SocketId + " discovery reset");
                if (pairs.Contains(socket.SocketId)) continue;
                Assert.IsTrue(G.IsSealed(socket.SocketId), socket.SocketId);
                Assert.IsTrue(Graph.IsMembraneSolid(socket.SocketId), socket.SocketId);
            }
            Assert.AreEqual(0, Puzzle.Connects);
        }

        // Pick the middle of a visible patch, as the shipped C1B autoplay does, so turning does not lose an edge ray.
        static Vector3? GazePoint(SocketGazeDiscovery gaze, Vector3 eye, string socket)
        {
            DoorFrame f = Graph.FrameOf(socket);
            var visible = new bool[9, 9];
            var points = new Vector3[9, 9];
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 9; j++)
                {
                    points[i, j] = f.Center + f.Right * ((i / 8f - 0.5f) * f.Width * 0.9f)
                        + f.Up * ((j / 8f - 0.5f) * f.Height * 0.9f);
                    visible[i, j] = gaze.FindGazedSocket(eye, (points[i, j] - eye).normalized) == socket;
                }
            Vector3? best = null;
            int score = -1;
            for (int i = 0; i < 9; i++)
                for (int j = 0; j < 9; j++)
                {
                    if (!visible[i, j]) continue;
                    int neighbours = 0;
                    for (int a = Mathf.Max(0, i - 1); a <= Mathf.Min(8, i + 1); a++)
                        for (int b = Mathf.Max(0, j - 1); b <= Mathf.Min(8, j + 1); b++)
                            if (visible[a, b]) neighbours++;
                    if (neighbours <= score) continue;
                    score = neighbours;
                    best = points[i, j];
                }
            return best;
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return WalkTo(feet, 0.15f, 10f);
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            for (int attempt = 0; attempt < 3 && !G.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? aim = GazePoint(gaze, Camera.transform.position, socket);
                Assert.IsTrue(aim.HasValue, $"{socket} has a real gaze ray from {feet}");
                yield return AimAt(aim.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " discovered by dwell");
            Camera.SetPitch(0f);
        }

        protected IEnumerator HighDoorCheck(string socket, string room)
        {
            DoorFrame f = Graph.FrameOf(socket);
            Assert.AreEqual(room, RoomName);
            Assert.AreEqual(DoorClass.HighWall, f.Class, socket);
            Assert.AreEqual(1.600f, f.Threshold, 0.001f, socket);
            float top = f.Center.y + f.Height * 0.5f;
            Assert.AreEqual(3.800f, top, 0.001f, socket);
            Assert.AreEqual(3.950f, top + 0.15f, 0.001f, socket);
            Assert.Less(top + 0.15f, Graph.RoomOf(socket).Size.y);
            Assert.IsTrue(Traversal.LastResult.Compatible, socket + " arrival is gravity-compatible");
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(0.010f, Motor.FeetPosition.y, 0.04f, socket + " landed on the floor");
            int before = Traversal.TraversalCount;
            Vector3 under = f.Center - f.Up * (f.Height * 0.5f) - f.Normal * 0.8f;
            under.y = 0f;
            yield return WalkTo(under, 0.4f, 6f);
            float maxFeet = Motor.FeetPosition.y;
            Press(m_Keyboard.wKey);
            try
            {
                float end = RobotTime + 3f;
                while (RobotTime < end)
                {
                    FaceToward(f.Center);
                    if (Motor.IsGrounded) yield return Tap(m_Keyboard.spaceKey);
                    maxFeet = Mathf.Max(maxFeet, Motor.FeetPosition.y);
                    Assert.LessOrEqual(Vector3.Dot(Motor.transform.position - f.Center, f.Normal), 0.01f,
                        socket + " capsule centre stays inside the door plane");
                    Assert.AreEqual(before, Traversal.TraversalCount, socket + " cannot depart even while jumping");
                    yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return WaitSeconds(0.5f);
            Assert.That(maxFeet, Is.InRange(0.8f, 1.2f), socket + " exercised full jumps (nominal apex about 1.11 m)");
            Assert.Less(maxFeet, f.Threshold);
            Assert.AreEqual(before, Traversal.TraversalCount);
            Assert.AreEqual(room, RoomName);
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            Assert.IsTrue(Motor.IsGrounded);
        }

        protected IEnumerator RunAutoplay(int traversals)
        {
            yield return LoadAndSettle();
            var lines = new List<string>();
            bool? verdict = null;
            string failure = "no verdict before timeout";
            void Capture(string message, string stack, LogType type)
            {
                if (message.StartsWith("[Playtest] ") && message.Contains("level=" + SceneName + " ")) lines.Add(message);
            }
            void Finished(AutoplayRunner runner)
            {
                if (runner.LevelId != SceneName) return;
                verdict = runner.Passed;
                failure = runner.FailReason;
            }
            Application.logMessageReceived += Capture;
            AutoplayRunner.Finished += Finished;
            try
            {
                AutoplayRunner runner = LevelAutoplays.Create(SceneName);
                Assert.IsNotNull(runner);
                yield return WaitUntil(() => verdict.HasValue, 150f);
                Assert.AreEqual(true, verdict, failure);
                var connects = lines.Where(l => l.StartsWith("[Playtest] connect ")).ToArray();
                var crossed = lines.Where(l => l.StartsWith("[Playtest] traverse ")).ToArray();
                Assert.AreEqual(3, connects.Length, string.Join("\n", connects));
                Assert.IsTrue(connects.All(l => l.Contains("result=ok")), "all three connects succeeded");
                Assert.AreEqual(traversals, crossed.Length, string.Join("\n", crossed));
                Assert.IsTrue(crossed.All(l => l.Contains("result=ok")));
                string[] expected = traversals == 4
                    ? new[] { "H_01 target=D_01", "D_01 target=B_01", "B_02 target=K_01", "K_01 target=X_01" }
                    : new[] { "S_01 target=W_01", "W_01 target=N_01", "N_02 target=K_01", "K_02 target=E_02", "E_01 target=X_01" };
                for (int i = 0; i < expected.Length; i++) StringAssert.Contains("source=" + expected[i], crossed[i]);
                StringAssert.Contains("source=" + expected[0], connects[0]);
                StringAssert.Contains("source=" + expected[1], connects[1]);
                StringAssert.Contains("source=" + expected[expected.Length - 1], connects[2]);
                Assert.IsFalse(lines.Any(l => l.StartsWith("[Playtest] reset ")), "main solution uses no reset");
                if (traversals == 5)
                {
                    Assert.IsFalse(G.Socket("Socket_K_02").IsReconfigurable);
                    Assert.IsFalse(G.Socket("Socket_E_02").IsReconfigurable);
                    Assert.AreEqual(1, crossed.Count(l => l.Contains("source=K_02 target=E_02")), "one Fixed chute crossing");
                }
                // Completion is saved only for levels in the chapter table; Level_C1_B2 left it in the ch1 + ch2 merge.
                GameProgress.Reload();
                Assert.AreEqual(LevelSequence.Contains(SceneName), GameProgress.Current.IsCompleted(SceneName));
            }
            finally
            {
                Application.logMessageReceived -= Capture;
                AutoplayRunner.Finished -= Finished;
            }
        }

        protected IEnumerator SightlineSweep()
        {
            yield return LoadAndSettle();
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            Assert.IsNotNull(gaze);
            RoomGraph.Snapshot initial = G.TakeSnapshot();
            string[] initiallyKnown = G.Sockets.Where(s => s.IsDiscovered).Select(s => s.SocketId).ToArray();
            var expected = Visible;
            Assert.AreEqual(6, States.Length);
            try
            {
                for (int state = 0; state < States.Length; state++)
                {
                    Graph.RestoreSnapshot(initial);
                    string[] pairs = States[state];
                    for (int p = 0; p < pairs.Length; p += 2) Link(pairs[p], pairs[p + 1]);
                    bool n02Visible = G.PartnerOf("Socket_W_01") == "Socket_N_01" && !pairs.Contains("Socket_N_02");
                    RoomGraph.Snapshot query = G.TakeSnapshot(); // live graph after Link(): player-made link ends are discovered, as in play
                    foreach (RoomShell room in Graph.Rooms)
                    {
                        Motor.Teleport(room.transform.position + new Vector3(room.Size.x * 0.25f, 0.01f, room.Size.z * 0.25f), Quaternion.identity);
                        Graph.RestoreSnapshot(query);
                        Physics.SyncTransforms();
                        Assert.AreSame(room, Graph.PlayerRoom);
                        var standing = new HashSet<string>();
                        var any = new HashSet<string>();
                        var eyes = Eyes(room);
                        foreach (RoomShell other in Graph.Rooms)
                        {
                            if (other == room) continue;
                            foreach (DoorOpening door in other.Doors)
                            {
                                Graph.RestoreSnapshot(query);
                                Physics.SyncTransforms();
                                if (initiallyKnown.Contains(door.socketId)) continue; // already known from spawn, not a gaze candidate
                                DoorFrame f = Graph.FrameOf(door.socketId);
                                foreach (var sample in eyes)
                                    for (int i = -2; i <= 2; i++)
                                        for (int j = -2; j <= 2; j++)
                                        {
                                            Vector3 target = f.Center + f.Right * (i * (f.Width * 0.5f + 0.1f) / 2f)
                                                + f.Up * (j * (f.Height * 0.5f + 0.1f) / 2f);
                                            string seen = gaze.FindGazedSocket(sample.eye, (target - sample.eye).normalized);
                                            if (seen == null) continue;
                                            bool allowed = expected[room.RoomId].Contains(seen)
                                                || (room.RoomId == "Room_W" && seen == "Socket_N_02" && n02Visible);
                                            Assert.IsTrue(allowed, $"FORBIDDEN {SceneName} state {state}: {room.RoomId} -> {seen}, eye {sample.eye}, target {target}");
                                            any.Add(seen);
                                            if (sample.standing) standing.Add(seen);
                                        }
                                yield return null;
                            }
                        }
                        foreach (string socket in expected[room.RoomId].Where(x => !pairs.Contains(x)))
                            Assert.IsTrue(standing.Contains(socket), $"MISSING {SceneName} state {state}: {room.RoomId} -> {socket} at standing height");
                        if (room.RoomId == "Room_W" && SceneName == LevelC1B2Autoplay.Id)
                            Assert.AreEqual(n02Visible, any.Contains("Socket_N_02"), $"state {state}: N_02 visible iff W_01 <-> N_01");
                        if (state == 0)
                        {
                            Graph.RestoreSnapshot(query);
                            AssertWitness(gaze, room.RoomId);
                        }
                    }
                }
            }
            finally { Graph.RestoreSnapshot(initial); }
        }

        static List<(Vector3 eye, bool standing)> Eyes(RoomShell room)
        {
            var eyes = new List<(Vector3, bool)>();
            Vector3 c = room.transform.position;
            float hx = room.Size.x * 0.5f - 0.36f, hz = room.Size.z * 0.5f - 0.36f;
            // Run both grids at standing height in every state, plus the raised-eye grid.
            foreach (float step in new[] { 0.3f, 0.45f })
                foreach (float h in step == 0.3f ? new[] { 1.65f } : new[] { 1.65f, 2.2f, 2.75f, 3.3f })
                    for (float x = -hx; x <= hx + 0.001f; x += step)
                        for (float z = -hz; z <= hz + 0.001f; z += step)
                            eyes.Add((c + new Vector3(x, h, z), step == 0.3f));
            // Open doorways are part of the forbidden-line sweep, including the top of an arrival fall.
            foreach (DoorOpening door in room.Doors)
            {
                DoorFrame f = Graph.FrameOf(door.socketId);
                if (Mathf.Abs(f.Normal.y) > 0.5f) continue;
                Vector3 sill = f.Center - f.Up * (f.Height * 0.5f);
                foreach (float h in new[] { 1.65f, 2.2f, 2.75f, 3.3f })
                    for (int k = -1; k <= 1; k++)
                    {
                        Vector3 eye = sill + f.Right * (k * 0.6f) - f.Normal * 0.1f;
                        eye.y = c.y + h; // Heights are above the floor, including at elevated doorways.
                        eyes.Add((eye, false));
                    }
            }
            return eyes;
        }

        void AssertWitness(SocketGazeDiscovery gaze, string room)
        {
            Vector3 feet;
            string socket;
            if (SceneName == LevelC1B1Autoplay.Id)
            {
                if (room == "Room_H") { feet = new Vector3(-1f, 0f, 0f); socket = "Socket_D_01"; }
                else if (room == "Room_D") { feet = new Vector3(7f, 0f, -1f); socket = "Socket_B_01"; }
                else if (room == "Room_K") { feet = new Vector3(-4f, 0f, 11f); socket = "Socket_X_01"; }
                else return;
            }
            else
            {
                if (room == "Room_S") { feet = new Vector3(1.5f, 0f, -2f); socket = "Socket_W_01"; }
                else if (room == "Room_W") { feet = new Vector3(-11.4f, 0f, 9f); socket = "Socket_N_01"; }
                else if (room == "Room_K") { feet = new Vector3(8f, 0f, 18f); socket = "Socket_X_01"; }
                else return;
            }
            Assert.IsTrue(GazePoint(gaze, feet + Vector3.up * 1.65f, socket).HasValue, room + " witness -> " + socket);
        }
    }
}
