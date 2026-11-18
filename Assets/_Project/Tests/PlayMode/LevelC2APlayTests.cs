using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    public abstract class LevelC2APlayTests : LevelRobotFixture
    {
        protected static MovableBody Box(string id) => MovableBody.All.Single(b => b.Id == id);
        protected static PressurePlate Plate(string id) => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == id);
        protected bool IsA1 => SceneName == LevelC2A1Autoplay.Id;
        protected LevelLayout Layout;
        readonly Dictionary<string, bool> m_InitialDiscovery = new Dictionary<string, bool>();
        readonly Dictionary<string, (Vector3 position, Quaternion rotation, string room, float size)> m_Boxes
            = new Dictionary<string, (Vector3, Quaternion, string, float)>();

        protected IEnumerator LoadRobot()
        {
            m_InitialDiscovery.Clear();
            void BeforeStart(Scene scene, LoadSceneMode mode)
            {
                if (scene.name == SceneName)
                    foreach (var socket in G.Sockets) m_InitialDiscovery.Add(socket.SocketId, socket.IsDiscovered);
            }
            SceneManager.sceneLoaded += BeforeStart;
            try { yield return LoadAndSettle(); }
            finally { SceneManager.sceneLoaded -= BeforeStart; }
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.ClearInput();
            Layout = LevelLayout.FromJson(Graph.LevelJson.text);
            m_Boxes.Clear();
            foreach (var box in MovableBody.All)
            {
                m_Boxes.Add(box.Id, (box.transform.position, box.transform.rotation, box.Room.RoomId, box.Size));
                Assert.IsTrue(box.Traversal.Enabled && box.IsGrounded, box.Id);
            }
            Assert.AreEqual(G.Sockets.Count(), m_InitialDiscovery.Count);
            Assert.IsTrue(Graph.ObjectTraversalEnabled);
        }

        protected IEnumerator Drive(Vector3 feet)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, 0.05f, Time.time + 12f);
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, 0.16f,
                $"walk to {feet}; actual {Motor.FeetPosition}");
        }

        protected IEnumerator See(Vector3 feet, string socket)
        {
            yield return Drive(feet);
            yield return WaitSeconds(0.2f);
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            for (int i = 0; i < 3 && !G.Socket(socket).IsDiscovered; i++)
            {
                Vector3? point = C3TAutoplay.GazePoint(gaze, Graph.FrameOf(socket), Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, socket + " needs a standing CLAIM ray through glass");
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " real gaze dwell");
            Camera.SetPitch(0f);
        }

        protected IEnumerator Link(string source, string target)
        {
            Assert.AreEqual(G.Socket(source).RoomId, RoomName, "CONNECT source must be local");
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Connect.Enter());
            yield return null;
            Assert.AreEqual(source, Connect.AimedSocket);
            Connect.Confirm();
            Assert.IsTrue(Connect.SelectTarget(target), "target offered only after discovery");
            Connect.Confirm();
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(target, G.PartnerOf(source));
            Camera.SetPitch(0f);
        }

        protected IEnumerator Push(MovableBody box, Vector3 target)
        {
            Assert.AreEqual(RoomName, box.Room.RoomId, "no remote pushes");
            Vector3 delta = Vector3.ProjectOnPlane(target - box.transform.position, Motor.Up);
            Vector3 axis = Mathf.Abs(delta.x) > Mathf.Abs(delta.z) ? Vector3.right * Mathf.Sign(delta.x) : Vector3.forward * Mathf.Sign(delta.z);
            yield return C2AAutoplay.PushTo(Motor, Camera, box, axis, target, (ok, why) => Assert.IsTrue(ok, why));
        }

        // Read in the synchronous Traversed event, before a gravity substep can move the arrival out of its box.
        static bool InsideExitBox(MovableBody box, DoorFrame door)
        {
            DoorTraversalSolver.GetExitBox(door, out Vector3 center, out Vector3 half, out Quaternion rotation);
            Vector3 local = Quaternion.Inverse(rotation) * (box.transform.position - center);
            for (int i = 0; i < 3; i++)
                if (Mathf.Abs(local[i]) + box.Size * 0.5f > half[i] + 0.011f) return false;
            return true;
        }

        protected IEnumerator Send(MovableBody box, string socket, string room, Vector3 local,
            bool ceilingRearms = false)
        {
            Assert.AreEqual(RoomName, box.Room.RoomId, "player stays in source room while delivering");
            string playerRoom = RoomName, target = G.PartnerOf(socket);
            int playerCount = Traversal.TraversalCount, count = box.Traversal.TraversalCount, events = 0;
            Vector3 arrival = Vector3.zero;
            bool inside = false, disarmed = false;
            void Arrived(MovableBody b, string from, string to)
            {
                if (b != box) return;
                events++;
                Assert.AreEqual(socket, from);
                Assert.AreEqual(target, to);
                arrival = b.Room.transform.InverseTransformPoint(b.transform.position);
                inside = InsideExitBox(b, Graph.FrameOf(to));
                disarmed = !b.Traversal.IsArmed(to);
            }
            ObjectTraversal.Traversed += Arrived;
            try
            {
                yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Graph.FrameOf(socket).Normal,
                    (ok, why) => Assert.IsTrue(ok, why));
                ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
                yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, socket, 15f, o => outcome = o);
                Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, box.Traversal.LastRejection.ToString());
                Assert.AreEqual(1, events);
                Assert.IsTrue(inside, "whole arrival fits the exit box (0.01 m skin allowed)");
                Assert.IsTrue(disarmed, "target disarms this box on the arrival event");
                Assert.AreEqual(room, box.Room.RoomId);
                Assert.AreEqual(playerRoom, RoomName);
                Assert.AreEqual(playerCount, Traversal.TraversalCount, "delivery never brings the player");
                float expectedArrivalY = target == "Socket_R_receive" ? 4f - box.Size * 0.5f - 0.01f
                    : 0.3f + box.Size * 0.5f;
                Assert.AreEqual(expectedArrivalY, arrival.y, 0.035f, "arrival precedes the gravity fall");
                yield return WaitUntil(() => box.IsGrounded, 5f);
                yield return WaitSeconds(0.4f);
                Assert.IsTrue(box.IsGrounded, "wait for a stable landing, not the threshold frame");
                Vector3 settled = box.Room.transform.InverseTransformPoint(box.transform.position);
                Assert.Less(Vector3.ProjectOnPlane(local - settled, Vector3.up).magnitude, 0.1f,
                    $"{box.Id} landed at local {settled}; expected {local}");
                float heightTolerance = local.y > box.Size * 0.5f + 0.1f ? 0.016f : 0.011f;
                Assert.AreEqual(local.y, settled.y, heightTolerance, "floor, 2 cm rim, or stacked support height");
                Assert.AreEqual(count + 1, box.Traversal.TraversalCount, "one delivery, no bounce back");
                if (ceilingRearms)
                {
                    Assert.IsTrue(box.Traversal.IsArmed(target), "ceiling re-arms after the whole box falls clear by 0.5 m");
                    Assert.Greater(DoorTraversalSolver.DistanceToOpening(Graph.FrameOf(target), box.transform.position,
                        box.transform.position) - box.Size * 0.5f, ObjectTraversal.RearmMargin);
                }
                else Assert.IsFalse(box.Traversal.IsArmed(target), "wall arrival stays within the re-arm margin");
            }
            finally { ObjectTraversal.Traversed -= Arrived; Motor.ClearInput(); }
        }

        protected IEnumerator RefuseBox(MovableBody box, string socket, ObjectTraversalRejection expected)
        {
            int count = box.Traversal.TraversalCount;
            string room = box.Room.RoomId;
            yield return C2AAutoplay.ApproachBox(Motor, Camera, box, Graph.FrameOf(socket).Normal,
                (ok, why) => Assert.IsTrue(ok, why));
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, socket, 15f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.Refused, outcome);
            Assert.AreEqual(expected, box.Traversal.LastRejection);
            Assert.AreEqual(count, box.Traversal.TraversalCount);
            Assert.AreEqual(room, box.Room.RoomId);
            Assert.IsFalse(box.Traversal.IsOpen(socket));
            StringAssert.Contains(expected == ObjectTraversalRejection.TooLarge ? "reason=toolarge" : "reason=type", Log.LastLine);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(box.IsGrounded);
        }

        protected IEnumerator Cross(string socket, string room)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            string target = G.PartnerOf(socket);
            yield return Drive(frame.Center - frame.Normal * 1.8f);
            int before = Traversal.TraversalCount;
            float end = RobotTime + 10f;
            try
            {
                while (Traversal.TraversalCount == before && RobotTime < end)
                {
                    FaceToward(frame.Center + frame.Normal);
                    Motor.MoveInput = Traversal.IsTransitioning ? Vector2.zero : Vector2.up;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitUntil(() => !Traversal.IsTransitioning && RoomName == room, 4f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount);
            Assert.AreEqual(room, RoomName);
            DoorFrame arrival = Graph.FrameOf(target);
            yield return Drive(arrival.Center - arrival.Normal * 1.8f);
            yield return WaitUntil(() => Motor.IsGrounded, 4f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.That(Vector3.Dot(Motor.FeetPosition - arrival.FloorPoint, -arrival.Gravity), Is.InRange(-0.02f, 0.1f));
        }

        protected IEnumerator Power(string plate, bool expected, params string[] sockets)
        {
            yield return WaitUntil(() => Plate(plate).IsPressed == expected && sockets.All(s => G.IsPowered(s) == expected), 3f);
            float end = RobotTime + 1.2f;
            while (RobotTime < end)
            {
                Assert.AreEqual(expected, Plate(plate).IsPressed, plate + " sustained beyond debounce");
                foreach (string s in sockets)
                {
                    Assert.AreEqual(expected, G.IsPowered(s), s + " power");
                    Assert.AreEqual(expected, Graph.IsTraversable(s), s + " linked pair power");
                    Assert.AreEqual(!expected, Graph.IsMembraneSolid(s), s + " actual player membrane");
                }
                yield return null;
            }
        }

        protected IEnumerator PlayerBlocked(string socket, bool jump)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            yield return Drive(frame.Center - frame.Normal * 1.5f);
            int before = Traversal.TraversalCount;
            float end = RobotTime + 2.2f, nextJump = 0f;
            try
            {
                while (RobotTime < end)
                {
                    FaceToward(frame.Center + frame.Normal);
                    Motor.MoveInput = Vector2.up;
                    if (jump && Motor.IsGrounded && RobotTime >= nextJump)
                    { Motor.RequestJump(); nextJump = RobotTime + 0.75f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            Assert.AreEqual(before, Traversal.TraversalCount, "blocked player really tried the door");
            Assert.AreEqual(G.Socket(socket).RoomId, Graph.FindRoomContaining(Motor.transform.position, 0.6f)?.RoomId);
            Assert.Greater(Vector3.Dot(Motor.FeetPosition - frame.InnerCenter, frame.Normal), -0.8f, "actually reached the membrane");
            if (Graph.PlayerPassBlock(socket) == PassBlock.TypeBlocked)
                Assert.AreEqual(socket, Traversal.LastPassRefused);
            yield return Drive(frame.Center - frame.Normal * 1.8f);
        }

        protected IEnumerator ResetInitial()
        {
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            bool enabled = gaze.enabled;
            gaze.enabled = false;
            Dictionary<string, bool> blackFrame = null;
            void Restored() { blackFrame = G.Sockets.ToDictionary(s => s.SocketId, s => s.IsDiscovered); }
            var puzzle = Puzzle;
            int resets = puzzle.ResetCount;
            puzzle.PuzzleReset += Restored;
            try
            {
                Motor.ClearInput();
                puzzle.RequestReset();
                yield return WaitUntil(() => puzzle.ResetCount > resets && puzzle.State == PuzzleState.Playing, 4f);
                Assert.AreEqual(resets + 1, puzzle.ResetCount);
                Assert.IsNotNull(blackFrame, "observed the actual black-frame snapshot restore");
                yield return WaitSeconds(0.3f);
                AssertAtSpawn(Layout.playerSpawn.position, Quaternion.Euler(0f, Layout.playerSpawn.yawDegrees, 0f) * Vector3.forward);
                Assert.AreEqual("Room_H", RoomName);
                foreach (var room in Layout.rooms)
                {
                    RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room.roomId);
                    Assert.AreEqual(shell.InitialPose, shell.Pose);
                    Assert.Less(Vector3.Distance(room.position, shell.transform.position), 0.001f);
                    foreach (var door in room.doors)
                    {
                        string id = door.socketId;
                        Assert.AreEqual(m_InitialDiscovery[id], blackFrame[id], id + " black-frame snapshot");
                        Assert.AreEqual(m_InitialDiscovery[id] || room.roomId == "Room_H", G.Socket(id).IsDiscovered,
                            id + " snapshot plus spawn-room discovery");
                        string partner = Layout.connections.Where(c => c.a == id || c.b == id)
                            .Select(c => c.a == id ? c.b : c.a).SingleOrDefault();
                        Assert.AreEqual(partner, G.PartnerOf(id), id + " initial partner");
                        Assert.AreEqual(door.powered, G.IsPowered(id), id + " initial power");
                    }
                }
                Assert.AreEqual(Layout.connections.Count, G.Connections.Count());
                foreach (var box in MovableBody.All)
                {
                    var initial = m_Boxes[box.Id];
                    Assert.AreEqual(initial.room, box.Room.RoomId, box.Id + " foreign-room reset");
                    Assert.AreEqual(initial.size, box.Size);
                    Assert.Less(Vector3.Distance(initial.position, box.transform.position), 0.021f, box.Id + " initial position");
                    Assert.Less(Quaternion.Angle(initial.rotation, box.transform.rotation), 0.01f);
                    Assert.IsTrue(box.IsGrounded && !box.InStasis && !box.IsBeingPushed && !box.Visuals.IsPhased);
                    Assert.IsEmpty(box.Traversal.Disarmed);
                    foreach (var socket in G.Sockets) Assert.IsFalse(box.Traversal.IsHeld(socket.SocketId));
                }
                Assert.IsTrue(Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).All(p => !p.IsPressed));
                Assert.AreEqual(0, puzzle.Connects + puzzle.Traversals + puzzle.Rotations + puzzle.Folds + puzzle.Cuts);
                Assert.IsFalse(Traversal.IsTransitioning);
                Assert.IsEmpty(Traversal.Arming.Disarmed);
                Assert.AreEqual(PuzzleState.Playing, puzzle.State);
            }
            finally { puzzle.PuzzleReset -= Restored; gaze.enabled = enabled; }
        }

        protected IEnumerator MainRun()
        {
            bool? verdict = null;
            string failure = "runner timed out in game time";
            bool goalReached = false, lostPower = false, completeLog = false;
            int connects = -1, playerCrossings = -1;
            var arrivals = new List<(string id, string from, string to, Vector3 local, bool inside, bool disarmed, string playerRoom)>();
            var powered = new HashSet<string>();
            var lines = new List<string>();
            PressurePlate[] plates = Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None);
            var puzzle = Puzzle;
            void Changed(PressurePlate plate, bool state)
            { if (state) powered.Add(plate.Id); else if (powered.Contains(plate.Id)) lostPower = true; }
            void Arrived(MovableBody box, string from, string to) => arrivals.Add((box.Id, from, to,
                box.Room.transform.InverseTransformPoint(box.transform.position), InsideExitBox(box, Graph.FrameOf(to)),
                !box.Traversal.IsArmed(to), RoomName));
            void Completed(GoalZone goal)
            {
                goalReached = RoomName == "Room_X" && goal.Contains(Motor.FeetPosition + Motor.Up * 0.05f);
                connects = puzzle.Connects; playerCrossings = puzzle.Traversals;
            }
            void Finished(AutoplayRunner run)
            { if (run.LevelId == SceneName) { verdict = run.Passed; failure = run.FailReason; } }
            void Capture(string line, string stack, LogType type)
            {
                if (line.StartsWith("[PuzzleDirector] PuzzleComplete ")) completeLog = true;
                if (line.StartsWith("[Playtest] ")) lines.Add(line);
            }
            foreach (var p in plates) p.Changed += Changed;
            ObjectTraversal.Traversed += Arrived;
            puzzle.Completed += Completed;
            AutoplayRunner.Finished += Finished;
            Application.logMessageReceived += Capture;
            var go = new GameObject("C2A test autoplay");
            try
            {
                if (IsA1) go.AddComponent<LevelC2A1Autoplay>();
                else go.AddComponent<LevelC2A2Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 300f);
                Assert.AreEqual(true, verdict, failure);
                Assert.IsTrue(goalReached && completeLog, "GoalZone and PuzzleComplete are both required");
                Assert.AreEqual(1, connects);
                Assert.AreEqual(IsA1 ? 1 : 6, playerCrossings);
                Assert.IsFalse(lostPower, "delivered boxes hold every pressed plate until completion");
                Assert.AreEqual(IsA1 ? 1 : 2, powered.Count);
                Assert.AreEqual(IsA1 ? 1 : 3, arrivals.Count);
                string[] route = IsA1 ? new[] { "Box_A:Socket_H_r:Socket_D1_r" } : new[]
                {
                    "Box_Big:Socket_H_far:Socket_R_receive",
                    "Box_Small:Socket_H_near:Socket_P1_receive",
                    "Box_Big:Socket_R_send:Socket_P2_receive"
                };
                CollectionAssert.AreEqual(route, arrivals.Select(a => a.id + ":" + a.from + ":" + a.to), "documented box allocation and delivery order");
                foreach (var a in arrivals)
                {
                    Assert.IsTrue(a.inside && a.disarmed, a.id + " exit box / immediate disarm");
                    Assert.AreEqual(a.from == "Socket_R_send" ? "Room_R" : "Room_H", a.playerRoom, "no remote pushing");
                    Vector3 expected = a.to == "Socket_D1_r" ? new Vector3(-3.49f, 0.8f, 0f)
                        : a.to == "Socket_R_receive" ? new Vector3(0f, 3.49f, -0.6f)
                        : a.to == "Socket_P1_receive" ? new Vector3(3.74f, 0.55f, -2.5f)
                        : new Vector3(0f, 0.8f, 3.49f);
                    Assert.Less(Vector3.Distance(expected, a.local), 0.14f, a.id + " arrival mapping at " + a.to);
                }
                Assert.AreEqual(arrivals.Count, lines.Count(l => l.StartsWith("[Playtest] object_traverse ") && l.Contains("result=ok")));
                Assert.IsFalse(lines.Any(l => l.Contains("result=rejected") || l.StartsWith("[Playtest] reset ")));
            }
            finally
            {
                foreach (var p in plates) if (p != null) p.Changed -= Changed;
                ObjectTraversal.Traversed -= Arrived;
                if (puzzle != null) puzzle.Completed -= Completed;
                AutoplayRunner.Finished -= Finished;
                Application.logMessageReceived -= Capture;
                if (go != null) Object.Destroy(go);
            }
        }

        protected static void GlazedPlate(Vector3 point)
        {
            Vector3 eye = Camera.transform.position, delta = point - eye;
            var hits = Physics.RaycastAll(eye, delta.normalized, delta.magnitude - 0.04f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
            Assert.IsTrue(hits.Any(h => WindowGlass.Is(h.collider)), "plate comparison uses a real window");
            Assert.IsFalse(hits.Any(h => !WindowGlass.Is(h.collider)), "plate sightline blocked by "
                + string.Join(", ", hits.Where(h => !WindowGlass.Is(h.collider)).Select(h => h.collider.name)));
        }

        protected IEnumerator SignsAndScanner(params string[] sockets)
        {
            // Greybox signs are TextMesh; Art_v2 builds a glyph mesh named like ArtLevelStyle.SignObjectName.
            foreach (var sign in Layout.signs)
            {
                string artName = "Sign_" + sign.text.Replace(' ', '_').Replace('/', '_').Replace('\n', '_');
                Assert.IsTrue(Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None).Any(t => t.text == sign.text)
                    || Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None).Any(m => m.name == artName && m.sharedMesh != null),
                    sign.text + " world sign");
            }
            Scanner.Open = true;
            yield return WaitSeconds(0.3f);
            foreach (string socket in sockets)
            {
                string label = ScannerView.PassLabel(G.Socket(socket));
                string row = Scanner.Text.Split('\n').Single(l => !l.Contains("<->")
                    && l.TrimStart(' ', '>').StartsWith(RoomGraphManager.ShortName(socket) + " ", StringComparison.Ordinal));
                StringAssert.Contains(label, row, socket + " scanner rule matches generated door");
            }
            Scanner.Open = false;
        }

        protected IEnumerator DiscoverA1()
        {
            yield return See(new Vector3(-4.64f, 0f, -2.64f), "Socket_D1_r");
            GlazedPlate(new Vector3(-17.1f, 0.03f, 0f));
            yield return See(new Vector3(-4.64f, 0f, -4.64f), "Socket_D2_r");
            GlazedPlate(new Vector3(12f, 0.03f, 0f));
        }

        protected IEnumerator LaunchA1()
        {
            yield return Push(Box("Box_A"), new Vector3(0f, 0.5f, 0f));
            yield return Push(Box("Box_A"), new Vector3(0f, 0.5f, 2f));
        }

        protected IEnumerator OpenFarRoute()
        {
            Assert.IsFalse(G.Socket("Socket_R_receive").IsDiscovered, "ceiling target starts unknown from H");
            yield return Cross("Socket_H_walk", "Room_R");
            Assert.IsTrue(G.Socket("Socket_R_receive").IsDiscovered, "entering R discovers the local ceiling target");
            yield return Drive(new Vector3(-16f, 0f, -2.5f));
            yield return Link("Socket_R_receive", "Socket_H_far");
            yield return Cross("Socket_R_walk", "Room_H");
        }

        protected IEnumerator BigToR()
        {
            yield return Push(Box("Box_Small"), new Vector3(-2.5f, 0.25f, 0f));
            yield return Push(Box("Box_Small"), new Vector3(-2.5f, 0.25f, -2.5f));
            yield return BigAlongBypass();
        }

        protected IEnumerator BigAlongBypass(Vector3? landing = null)
        {
            yield return Push(Box("Box_Big"), new Vector3(3f, 0.5f, 3f));
            yield return Push(Box("Box_Big"), new Vector3(-2.5f, 0.5f, 3f));
            yield return Send(Box("Box_Big"), "Socket_H_far", "Room_R", landing ?? new Vector3(0f, 0.5f, -0.6f), true);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2A1PlayTests : LevelC2APlayTests
    {
        protected override string SceneName => LevelC2A1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_BoxOnlyDelivery_SustainedPlate_GoalAndPuzzleComplete()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_D2Delivery_ReconnectCannotRetrieveBox_ResetThenMain()
        {
            yield return LoadRobot();
            yield return DiscoverA1();
            yield return SignsAndScanner("Socket_H_r", "Socket_D1_r", "Socket_D2_r");
            yield return Link("Socket_H_r", "Socket_D2_r");
            yield return LaunchA1();
            yield return Send(Box("Box_A"), "Socket_H_r", "Room_D2", new Vector3(3.49f, 0.5f, 0f));
            yield return Power("Plate_D2", false, "Socket_H_exit", "Socket_X_entry");
            Assert.IsFalse(Plate("Plate_D1").IsPressed);
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_H_r"));
            yield return PlayerBlocked("Socket_H_r", true);
            yield return Link("Socket_H_r", "Socket_D1_r");
            yield return WaitSeconds(1.2f);
            Assert.AreEqual("Room_D2", Box("Box_A").Room.RoomId, "reconnecting cannot retrieve the sole box");
            Assert.IsFalse(Plate("Plate_D1").IsPressed || Plate("Plate_D2").IsPressed);
            yield return PlayerBlocked("Socket_H_exit", false);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            yield return ResetInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator CorrectDelivery_ReconnectKeepsBoxAndPower_ResetRestoresForeignBox()
        {
            yield return LoadRobot();
            yield return DiscoverA1();
            yield return Link("Socket_H_r", "Socket_D1_r");
            yield return LaunchA1();
            var box = Box("Box_A");
            yield return Send(box, "Socket_H_r", "Room_D1", new Vector3(-3.49f, 0.52f, 0f));
            Vector3 landed = box.transform.position;
            int crossings = box.Traversal.TraversalCount;
            yield return Power("Plate_D1", true, "Socket_H_exit", "Socket_X_entry");
            yield return PlayerBlocked("Socket_H_r", true);
            yield return Link("Socket_H_r", "Socket_D2_r");
            yield return Power("Plate_D1", true, "Socket_H_exit", "Socket_X_entry");
            Assert.AreEqual("Room_D1", box.Room.RoomId);
            Assert.Less(Vector3.Distance(landed, box.transform.position), 0.011f);
            Assert.AreEqual(crossings, box.Traversal.TraversalCount, "no automatic return after reconnect");
            Assert.IsNull(G.PartnerOf("Socket_D1_r"));
            yield return ResetInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OffCentreDelivery_PressesTray_WallCornerReset()
        {
            yield return LoadRobot();
            yield return DiscoverA1();
            yield return Link("Socket_H_r", "Socket_D1_r");
            yield return Push(Box("Box_A"), new Vector3(0.45f, 0.5f, 0f));
            yield return Push(Box("Box_A"), new Vector3(0.45f, 0.5f, 2f));
            // North -> west reverses the source's horizontal offset into target -Z.
            yield return Send(Box("Box_A"), "Socket_H_r", "Room_D1", new Vector3(-3.49f, 0.52f, -0.45f));
            yield return Power("Plate_D1", true, "Socket_H_exit", "Socket_X_entry");
            yield return ResetInitial();
            yield return Push(Box("Box_A"), new Vector3(-4.49f, 0.5f, 0f));
            yield return Push(Box("Box_A"), new Vector3(-4.49f, 0.5f, -4.49f));
            Assert.AreEqual("Room_H", Box("Box_A").Room.RoomId, "deliberate wall/corner push remains in H");
            yield return ResetInitial();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2A2PlayTests : LevelC2APlayTests
    {
        protected override string SceneName => LevelC2A2Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_TwoSizes_CeilingRelay_TwoSustainedPlates_GoalAndPuzzleComplete()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_SmallSentToR_CannotReturnOrPowerP1_EvenAfterP2_ResetThenMain()
        {
            yield return LoadRobot();
            yield return OpenFarRoute();
            var small = Box("Box_Small");
            yield return Send(small, "Socket_H_far", "Room_R", new Vector3(0f, 0.25f, -0.85f), true);
            Assert.AreEqual("Room_H", Box("Box_Big").Room.RoomId);
            Assert.AreEqual(PassBlock.TooLarge, Box("Box_Big").Traversal.PassBlockAt("Socket_H_near"));
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_R_receive").Class);
            Assert.AreEqual(PassBlock.TypeBlocked, small.Traversal.PassBlockAt("Socket_R_walk"));
            yield return Power("Plate_P1", false, "Socket_H_gate", "Socket_G_entry");
            // R's only ground-level return is PlayerOnly; the head-height ceiling is the only other H connection.
            yield return Cross("Socket_H_walk", "Room_R");
            Assert.IsFalse(small.Traversal.IsOpen("Socket_R_walk"));
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_R_receive"),
                "the ceiling connection is ObjectOnly for the player, not a player return route");
            yield return Push(small, new Vector3(-16f, 0.25f, 1.5f));
            yield return Push(small, new Vector3(-14f, 0.25f, 1.5f));
            yield return Send(small, "Socket_R_send", "Room_P2", new Vector3(0f, 0.27f, 3.74f));
            yield return Power("Plate_P2", true, "Socket_G_exit", "Socket_X_entry");
            yield return Power("Plate_P1", false, "Socket_H_gate", "Socket_G_entry");
            yield return Cross("Socket_R_walk", "Room_H");
            yield return PlayerBlocked("Socket_H_gate", false);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "P2 alone cannot open the first serial gate");
            yield return ResetInitial();
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Limits_BigTooLarge_RemoteObjectOnlyBlocksPlayer_Reset()
        {
            yield return LoadRobot();
            yield return See(new Vector3(-5.64f, 0f, 2.86f), "Socket_P1_receive");
            yield return Drive(new Vector3(-5.64f, 0f, 4.36f));
            GlazedPlate(new Vector3(19.1f, 0.03f, -2.5f));
            yield return SignsAndScanner("Socket_H_near", "Socket_H_far", "Socket_H_walk", "Socket_P1_receive");
            Assert.AreEqual(DoorPasses.Both, G.Socket("Socket_H_near").Passes);
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_H_near"), "remote P1 ObjectOnly takes precedence for the player");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_H_near"));
            Assert.AreEqual(PassBlock.None, Box("Box_Small").Traversal.PassBlockAt("Socket_H_near"));
            Assert.AreEqual(PassBlock.TooLarge, Box("Box_Big").Traversal.PassBlockAt("Socket_H_near"));
            yield return RefuseBox(Box("Box_Big"), "Socket_H_near", ObjectTraversalRejection.TooLarge);
            yield return ResetInitial();
            yield return Drive(new Vector3(4.8f, 0f, 0f));
            yield return PlayerBlocked("Socket_H_near", true);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Small_AllHSidecarEdges_BothWays_ManTypeBlocked_Reset()
        { yield return AllHEdges(false); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Big_AllHSidecarEdges_BothWays_ManTypeBlocked_Reset()
        { yield return AllHEdges(true); }

        IEnumerator AllHEdges(bool big)
        {
            yield return LoadRobot();
            yield return OpenFarRoute();
            if (big)
                yield return Send(Box("Box_Small"), "Socket_H_far", "Room_R", new Vector3(0f, 0.25f, -0.85f), true);
            else
            {
                yield return BigToR();
                yield return Push(Box("Box_Small"), new Vector3(3f, 0.25f, -2.5f));
            }
            MovableBody box = Box(big ? "Box_Big" : "Box_Small");
            float h = box.Size * 0.5f;
            var route = new[]
            {
                new Vector3(-2.5f,h,-2.5f), new Vector3(-2.5f,h,0f), new Vector3(-4f,h,0f),
                new Vector3(-2.5f,h,0f), new Vector3(-2.5f,h,3f), new Vector3(3f,h,3f),
                new Vector3(3f,h,-2.5f), new Vector3(3f,h,3f), new Vector3(-2.5f,h,3f),
                new Vector3(-2.5f,h,0f), new Vector3(-2.5f,h,-2.5f), new Vector3(3f,h,-2.5f)
            };
            foreach (var target in route) yield return Push(box, target);
            // Via man is a distinct physical refusal, after the reversible edge cycle finishes.
            yield return Push(box, new Vector3(-2.5f, h, -2.5f));
            yield return Push(box, new Vector3(-2.5f, h, 0f));
            yield return Push(box, new Vector3(-4f, h, 0f));
            foreach (string door in new[] { "Socket_H_walk", "Socket_R_walk" })
                Assert.AreEqual(PassBlock.TypeBlocked, box.Traversal.PassBlockAt(door));
            yield return RefuseBox(box, "Socket_H_walk", ObjectTraversalRejection.TypeBlocked);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator RCeiling_BigFallsRearms_RouteReversible_P1OnlyGate2Offline_ResetThenMain()
        {
            yield return LoadRobot();
            yield return OpenFarRoute();
            yield return BigToR();
            var small = Box("Box_Small");
            yield return Push(small, new Vector3(3f, 0.25f, -2.5f));
            yield return Send(small, "Socket_H_near", "Room_P1", new Vector3(3.74f, 0.27f, -2.5f));
            yield return Power("Plate_P1", true, "Socket_H_gate", "Socket_G_entry");
            yield return Cross("Socket_H_gate", "Room_G");
            yield return Power("Plate_P2", false, "Socket_G_exit", "Socket_X_entry");
            yield return PlayerBlocked("Socket_G_exit", false);
            yield return Cross("Socket_G_entry", "Room_H");
            yield return Cross("Socket_H_walk", "Room_R");
            yield return See(new Vector3(-19.64f, 0f, -3.64f), "Socket_P2_receive");
            GlazedPlate(new Vector3(-16f, 0.03f, 17.1f));
            var box = Box("Box_Big");
            yield return Push(box, new Vector3(-16f, 0.5f, 1.5f));
            yield return Push(box, new Vector3(-14f, 0.5f, 1.5f));
            yield return Push(box, new Vector3(-16f, 0.5f, 1.5f));
            yield return Push(box, new Vector3(-16f, 0.5f, -0.6f));
            Assert.AreEqual(1, box.Traversal.TraversalCount, "ceiling never sends a landed box back");
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_R_receive").IsDiscovered);
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongDoubleDelivery_BigOnSmall_StackPushesOffAndFalls_Reset()
        { yield return Stack(false); }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongDoubleDelivery_SmallOnBig_StackPushesOffAndFalls_Reset()
        { yield return Stack(true); }

        IEnumerator Stack(bool smallOnTop)
        {
            yield return LoadRobot();
            yield return OpenFarRoute();
            MovableBody top;
            if (smallOnTop)
            {
                yield return BigToR();
                top = Box("Box_Small");
                yield return Push(top, new Vector3(-2.5f, 0.25f, 0f));
                yield return Push(top, new Vector3(-2.5f, 0.25f, 3f));
                yield return Send(top, "Socket_H_far", "Room_R", new Vector3(0f, 1.25f, -0.85f), true);
            }
            else
            {
                yield return Send(Box("Box_Small"), "Socket_H_far", "Room_R", new Vector3(0f, 0.25f, -0.85f), true);
                yield return BigAlongBypass(new Vector3(0f, 1f, -0.6f));
                top = Box("Box_Big");
            }
            Assert.IsFalse(Plate("Plate_P1").IsPressed || Plate("Plate_P2").IsPressed);
            Assert.IsFalse(G.IsPowered("Socket_H_gate") || G.IsPowered("Socket_G_exit"));
            yield return Cross("Socket_H_walk", "Room_R");
            MovableBody support = Box(smallOnTop ? "Box_Big" : "Box_Small");
            Vector3 supportStart = support.transform.position;
            Vector3 topStart = top.transform.position;
            if (smallOnTop)
            {
                // The south faces coincide. Jump onto the big box's exposed north shelf, then push south.
                yield return Drive(new Vector3(-14f, 0f, 1.5f));
                yield return Drive(new Vector3(-16f, 0f, 1.5f));
                Vector3 shelf = supportStart + Vector3.up * (support.Size * 0.5f)
                    + Vector3.forward * (support.Size * 0.5f - 0.1f);
                yield return Drive(new Vector3(shelf.x, 0f, supportStart.z + support.Size * 0.5f + 0.55f));
                FaceToward(shelf);
                Motor.RequestJump();
                yield return WaitUntil(() => !Motor.IsGrounded, 1f);
                Assert.IsFalse(Motor.IsGrounded, "leave the floor before approaching the movable support");
                // WalkTo eases its input for ground travel; use a full W press in air and let the top box stop us.
                float landingEnd = RobotTime + 3f;
                try
                {
                    while (!Motor.IsGrounded && RobotTime < landingEnd)
                    {
                        Motor.MoveInput = Vector2.up;
                        yield return null;
                    }
                }
                finally { Motor.ClearInput(); }
                Assert.IsTrue(Motor.IsGrounded, "land on the support before pushing; airborne contact cannot push");
                Assert.AreEqual(shelf.y, Motor.FeetPosition.y, 0.025f, "standing on the exposed north shelf");
            }
            else
            {
                // The big top box overhangs the support to the north. Contact that exposed west face from the floor.
                yield return Drive(new Vector3(-14f, 0f, 1.5f));
                yield return Drive(new Vector3(-17.2f, 0f, 1.5f));
                Vector3 stance = new Vector3(-17.05f, 0f, supportStart.z + support.Size * 0.5f + Motor.Tuning.radius + 0.08f);
                yield return Drive(new Vector3(-17.2f, 0f, stance.z));
                yield return ObjectPushRobot.WalkTo(Motor, Camera, stance, 0.005f, Time.time + 4f);
                Assert.Less(Vector3.ProjectOnPlane(stance - Motor.FeetPosition, Motor.Up).magnitude, 0.025f,
                    "contact the overhang without touching the small support");
            }

            // Stop when support is lost, so the player does not follow the small box off the shelf and land on it.
            Vector3 axis = smallOnTop ? Vector3.back : Vector3.right;
            bool pushed = false;
            Vector3 released;
            float end = RobotTime + 6f;
            try
            {
                while (top.IsGrounded && RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 5f ? Vector2.up : Vector2.zero;
                    pushed |= top.IsBeingPushed;
                    yield return null;
                }
                released = top.transform.position;
            }
            finally { Motor.ClearInput(); }
            Assert.IsTrue(pushed && !top.IsGrounded, "the grounded player pushed the upper box off its support");
            float clearance = (top.Size + support.Size) * 0.5f + Vector3.Dot(supportStart - topStart, axis);
            Assert.Greater(Vector3.Dot(released - topStart, axis), clearance - 0.021f, "move beyond the support edge, allowing box skin");
            yield return WaitUntil(() => top.IsGrounded, 5f);
            yield return WaitSeconds(0.4f);
            Assert.Less(Vector3.ProjectOnPlane(top.transform.position - released, Motor.Up).magnitude, 0.061f, "horizontal release drift during the fall");
            Assert.Less(Vector3.ProjectOnPlane(Vector3.ProjectOnPlane(top.transform.position - topStart, Motor.Up), axis).magnitude,
                0.011f, "only the chosen horizontal push axis moved");
            Assert.Less(Vector3.Distance(supportStart, support.transform.position), 0.011f, "push the upper box, leaving its support in place");
            Assert.AreEqual(top.Size * 0.5f, top.transform.position.y, 0.025f);
            Assert.IsTrue(top.IsGrounded);
            Assert.AreEqual(1, top.Traversal.TraversalCount, "pushing off a stack is gravity, not another door traversal");
            yield return ResetInitial();
        }
    }
}
