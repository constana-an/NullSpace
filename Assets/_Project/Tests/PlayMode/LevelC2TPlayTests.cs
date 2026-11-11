using System.Collections;
using System.Collections.Generic;
using System.Linq;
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
    /// <summary>The T draft has no fatal frontier. Recovery tests must reach Goal without Reset.</summary>
    public abstract class LevelC2TPlayTests : LevelRobotFixture
    {
        protected static MovableBody Box => MovableBody.All.Single(b => b.Id == "Box_01");
        protected static PressurePlate Plate => Object.FindAnyObjectByType<PressurePlate>();
        protected static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
        LevelLayout m_Layout;
        Dictionary<string, bool> m_InitialDiscovery;
        Vector3 m_InitialBox;
        string m_InitialBoxRoom;

        protected IEnumerator LoadRobot()
        {
            void Capture(Scene scene, LoadSceneMode mode)
            {
                if (scene.name == SceneName) m_InitialDiscovery = G.Sockets.ToDictionary(s => s.SocketId, s => s.IsDiscovered);
            }
            SceneManager.sceneLoaded += Capture;
            try { yield return LoadAndSettle(); }
            finally { SceneManager.sceneLoaded -= Capture; }
            Input.enabled = false;
            Motor.ClearInput();
            m_Layout = LevelLayout.FromJson(Graph.LevelJson.text);
            m_InitialBox = Box.transform.position;
            m_InitialBoxRoom = Box.Room.RoomId;
            Assert.IsNotNull(m_InitialDiscovery);
            Assert.IsTrue(Graph.ObjectTraversalEnabled && Box.Traversal.Enabled);
            Assert.AreEqual(1, MovableBody.All.Count);
            Assert.IsFalse(Plate.IsPressed);
        }

        protected IEnumerator Go(Vector3 feet)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, 0.08f, Time.time + 12f);
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, 0.22f,
                $"walk to {feet}; actual {Motor.FeetPosition}");
        }

        protected IEnumerator See(Vector3 feet, string socket)
        {
            yield return Go(feet);
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            for (int i = 0; i < 3 && !G.Socket(socket).IsDiscovered; i++)
            {
                Vector3? point = C3TAutoplay.GazePoint(gaze, Graph.FrameOf(socket), Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, $"standing gaze {socket}; eye={Camera.transform.position}");
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Camera.SetPitch(0f);
            Assert.IsTrue(G.Socket(socket).IsDiscovered, "real glass / gaze dwell: " + socket);
        }

        protected IEnumerator MakeConnect(string source, string target)
        {
            Assert.AreEqual(G.Socket(source).RoomId, RoomName);
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Connect.Enter());
            yield return null;
            Assert.AreEqual(source, Connect.AimedSocket);
            Connect.Confirm();
            Assert.IsTrue(Connect.SelectTarget(target), target + " offered after genuine discovery");
            Connect.Confirm();
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(target, G.PartnerOf(source));
            Camera.SetPitch(0f);
        }

        protected IEnumerator Cross(string socket, string room, bool jump = false, bool settle = true)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            yield return Go(frame.Center - frame.Normal * 1.8f);
            int before = Traversal.TraversalCount;
            float end = RobotTime + 8f, nextJump = 0f;
            Camera.SetPitch(0f);
            try
            {
                while (Traversal.TraversalCount == before && RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, frame.Normal);
                    Motor.MoveInput = !Traversal.IsTransitioning && Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    if (jump && !Traversal.IsTransitioning && Motor.IsGrounded && Mathf.Abs(angle) < 10f
                        && RobotTime >= nextJump && Vector3.Dot(frame.Center - Motor.FeetPosition, frame.Normal) < 1f)
                    { Motor.RequestJump(); nextJump = RobotTime + 0.75f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitUntil(() => RoomName == room && !Traversal.IsTransitioning, 4f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount, socket + " crossed once");
            Assert.AreEqual(room, RoomName);
            if (settle)
            {
                yield return WaitUntil(() => Motor.IsGrounded, 4f);
                Assert.IsTrue(Motor.IsGrounded, $"arrival floor/sill; feet={Motor.FeetPosition}");
            }
        }

        protected IEnumerator PushTo(Vector3 axis, Vector3 target)
        {
            yield return Go(ObjectPushRobot.PushStance(Motor, Box, axis));
            Vector3 start = Box.transform.position;
            bool pushed = false;
            float end = RobotTime + 12f;
            try
            {
                while (Vector3.Dot(target - Box.transform.position, axis) > 0.065f && RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    pushed |= Box.IsBeingPushed;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            Vector3 released = Box.transform.position;
            yield return WaitSeconds(0.4f);
            yield return WaitUntil(() => Box.IsGrounded, 2f);
            Assert.IsTrue(pushed, "real motor collision pushed the box");
            Assert.IsTrue(Box.IsGrounded, "grounded after settling, not on every sill-crossing frame");
            Assert.LessOrEqual(Vector3.Distance(released, Box.transform.position), 0.06f + 0.01f, "release drift plus skin");
            Assert.Less(Mathf.Abs(Vector3.Dot(target - Box.transform.position, axis)), 0.15f, "axis push target: " + Box.transform.position);
            Assert.Less(Vector3.ProjectOnPlane(Box.transform.position - start, axis).magnitude, 0.05f, "no perpendicular drift");
        }

        protected static void AssertExitBox(string socket, Vector3 center)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            DoorTraversalSolver.GetExitBox(frame, out Vector3 c, out Vector3 half, out Quaternion rotation);
            Vector3 local = Quaternion.Inverse(rotation) * (center - c);
            for (int i = 0; i < 3; i++)
                Assert.LessOrEqual(Mathf.Abs(local[i]) + Box.Size * 0.5f, half[i] + 0.011f,
                    $"whole arrival box in {socket}'s exit volume (+ one skin); center={center}");
        }

        protected IEnumerator Send(string socket, string target, string room, bool hatch = false)
        {
            int before = Box.Traversal.TraversalCount, playerBefore = Traversal.TraversalCount;
            string playerRoom = RoomName;
            Vector3 arrival = default;
            int events = 0;
            var lines = new List<string>();
            void OnBox(MovableBody body, string a, string b)
            {
                if (body != Box) return;
                events++;
                Assert.AreEqual(socket, a);
                Assert.AreEqual(target, b);
                Assert.AreEqual(room, body.Room.RoomId);
                arrival = body.transform.position;
                AssertExitBox(b, arrival);
                Assert.IsFalse(body.Traversal.IsArmed(b), "target disarmed at the mapping itself");
            }
            void Capture(string line, string stack, LogType type) { if (line.Contains("object_traverse")) lines.Add(line); }
            ObjectTraversal.Traversed += OnBox;
            Application.logMessageReceived += Capture;
            try
            {
                if (!hatch)
                {
                    ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
                    yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, Box, socket, 15f, o => outcome = o);
                    Assert.AreEqual(ObjectPushRobot.Outcome.Traversed, outcome, "box traversal: " + Box.Traversal.LastRejection);
                }
                else
                {
                    yield return Go(ObjectPushRobot.PushStance(Motor, Box, Vector3.forward));
                    float end = RobotTime + 12f;
                    try
                    {
                        while (Box.Traversal.TraversalCount == before && RobotTime < end)
                        {
                            float angle = ObjectPushRobot.TurnToward(Motor, Camera, Vector3.forward);
                            Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                            yield return null;
                        }
                    }
                    finally { Motor.ClearInput(); }
                }
                Assert.AreEqual(before + 1, Box.Traversal.TraversalCount);
                Assert.AreEqual(1, events);
                Assert.AreEqual(playerBefore, Traversal.TraversalCount, "box crossed independently of player");
                Assert.AreEqual(playerRoom, RoomName);
                Assert.AreEqual(socket, Box.Traversal.LastSource);
                Assert.AreEqual(target, Box.Traversal.LastTarget);
                Assert.IsTrue(lines.Any(l => l.Contains("id=Box_01") && l.Contains("from=" + socket.Replace("Socket_", ""))
                    && l.Contains("to=" + target.Replace("Socket_", "")) && l.Contains("result=ok")), string.Join("\n", lines));
                DoorFrame exit = Graph.FrameOf(target);
                if (exit.Category == DoorCategory.Wall)
                {
                    Assert.AreEqual(0.51f, Vector3.Dot(exit.InnerCenter - arrival, exit.Normal), 0.02f);
                    Assert.Less(Mathf.Abs(Vector3.Dot(arrival - exit.Center, exit.Right)), 0.12f, "wall arrival stays on authored centreline");
                    Assert.AreEqual(exit.FloorPoint.y + 0.5f, arrival.y, 0.02f, "low-wall arrival at floor box height");
                    Assert.IsFalse(Box.Traversal.IsArmed(target), "box still in wall exit before following");
                }
                else
                {
                    Assert.AreEqual(2.99f, arrival.y, 0.02f, "ceiling exit, before the gravity fall");
                    Assert.AreEqual(exit.Center.x, arrival.x, 0.02f, "hatch push stays on the X centreline");
                    Assert.AreEqual(exit.Center.z - 0.6f, arrival.z, 0.02f,
                        "box loses floor support at the south fit limit; the compatible map preserves Z");
                }
                yield return WaitUntil(() => Box.IsGrounded, 4f);
                Assert.IsTrue(Box.IsGrounded, "box settles after crossing");
                Assert.AreEqual(room, Box.Room.RoomId);
                if (hatch) Assert.AreEqual(exit.FloorPoint.y + 0.5f, Box.transform.position.y, 0.02f);
            }
            finally
            {
                ObjectTraversal.Traversed -= OnBox;
                Application.logMessageReceived -= Capture;
            }
        }

        protected IEnumerator Follow(string source, string target, string room)
        {
            int before = Box.NudgeCount;
            Vector3 position = Box.transform.position;
            yield return Cross(source, room);
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(before + 1, Box.NudgeCount, "player follow nudges the blocking box once");
            Assert.Less(Vector3.Distance(Box.LastNudge, -Graph.FrameOf(target).Normal), 0.011f, "one-metre inward nudge");
            Assert.Less(Vector3.Distance(position + Box.LastNudge, Box.transform.position), 0.08f, "nudge plus contact drift");
            Assert.IsTrue(Box.Traversal.IsArmed(target), "whole box cleared opening by 0.5 m before reversing");
            Assert.IsTrue(Box.IsGrounded);
        }

        protected IEnumerator DropPlayer(string socket, string room)
        {
            DoorFrame frame = Graph.FrameOf(socket), exit = Graph.FrameOf(G.PartnerOf(socket));
            yield return Go(new Vector3(frame.Center.x - 1.8f, frame.FloorPoint.y, Motor.FeetPosition.z));
            // z=2 clears the box's north edge (1.4) by more than the capsule radius (0.35).
            yield return Go(frame.Center + Vector3.forward * 0.5f - Vector3.right * 1.8f);
            // Half-speed entry keeps the capsule centre inside the hatch when it crosses the slab plane.
            int before = Traversal.TraversalCount;
            float end = RobotTime + 8f;
            try
            {
                while (Traversal.TraversalCount == before && RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, Vector3.right);
                    Motor.MoveInput = !Traversal.IsTransitioning && Mathf.Abs(angle) < 10f ? Vector2.up * 0.5f : Vector2.zero;
                    yield return null;
                }
                Motor.ClearInput();
                // RoomGraphManager runs before traversal; wait through the slab gap before reading its room cache.
                yield return WaitUntil(() => RoomName == room && !Traversal.IsTransitioning, 4f);
                Assert.AreEqual(before + 1, Traversal.TraversalCount);
                Assert.AreEqual(room, RoomName, $"hatch arrival; feet={Motor.FeetPosition}");
                end = RobotTime + 4f;
                // Neither a box-top contact nor reaching X in mid-air finishes the floor approach.
                while (RobotTime < end && (Motor.FeetPosition.x < exit.Center.x + 1.5f
                    || !Motor.IsGrounded || Mathf.Abs(Motor.FeetPosition.y - exit.FloorPoint.y - 0.01f) >= 0.05f))
                { FaceToward(Motor.FeetPosition + Vector3.right); Motor.MoveInput = Vector2.up; yield return null; }
            }
            finally { Motor.ClearInput(); }
            Assert.AreEqual(before + 1, Traversal.TraversalCount);
            Assert.AreEqual(room, RoomName);
            yield return WaitUntil(() => Motor.IsGrounded && Motor.Velocity.magnitude < 0.05f, 4f);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(exit.FloorPoint.y + 0.01f, Motor.FeetPosition.y, 0.05f,
                "lateral arrival reaches FLOOR, without relying on a landing on the box");
            Assert.Less(Motor.Velocity.magnitude, 0.05f, "stop on the floor before walking to the arrival anchor");
            yield return Go(new Vector3(exit.Center.x + 1.5f, exit.FloorPoint.y, exit.Center.z));
            Assert.AreEqual(exit.FloorPoint.y + 0.01f, Motor.FeetPosition.y, 0.05f);
            Assert.Less(Vector3.ProjectOnPlane(Motor.FeetPosition - new Vector3(exit.Center.x + 1.5f, exit.FloorPoint.y, exit.Center.z), Motor.Up).magnitude, 0.22f);
        }

        protected IEnumerator Power(bool expected, params string[] sockets)
        {
            yield return WaitUntil(() => Plate.IsPressed == expected && sockets.All(s => G.IsPowered(s) == expected), 3f);
            float end = RobotTime + 0.4f;
            while (RobotTime < end)
            {
                Assert.AreEqual(expected, Plate.IsPressed);
                foreach (string s in sockets) Assert.AreEqual(expected, G.IsPowered(s), s + " beyond debounce");
                yield return null;
            }
        }

        protected static void BoxOnPlate(Vector3 center)
        {
            Assert.IsTrue(Box.IsGrounded);
            Assert.AreEqual(center.y, Box.transform.position.y, 0.02f);
            Assert.LessOrEqual(Mathf.Abs(Box.transform.position.x - center.x) + Box.Size * 0.5f, 0.81f, "whole box in tray X (+ skin)");
            Assert.LessOrEqual(Mathf.Abs(Box.transform.position.z - center.z) + Box.Size * 0.5f, 0.81f, "whole box in tray Z (+ skin)");
        }

        protected IEnumerator Drive(Vector3 direction, float seconds)
        {
            Camera.SetPitch(0f);
            float end = RobotTime + seconds;
            try
            {
                while (RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, direction);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.3f);
        }

        protected IEnumerator OfflineDoor(string socket)
        {
            Assert.IsFalse(Graph.IsTraversable(socket));
            DoorFrame frame = Graph.FrameOf(socket);
            yield return Go(frame.Center - frame.Normal * 1.2f);
            int before = Traversal.TraversalCount;
            yield return Drive(frame.Normal, 1f);
            Assert.AreEqual(before, Traversal.TraversalCount, "offline membrane actually stopped the player");
            Assert.IsTrue(Graph.IsMembraneSolid(socket));
        }

        protected IEnumerator ResetInitial()
        {
            var gaze = Object.FindAnyObjectByType<SocketGazeDiscovery>();
            bool gazeEnabled = gaze.enabled;
            gaze.enabled = false;
            Dictionary<string, bool> snapshot = null;
            void OnReset() { snapshot = G.Sockets.ToDictionary(s => s.SocketId, s => s.IsDiscovered); }
            var puzzle = Puzzle;
            puzzle.PuzzleReset += OnReset;
            int before = puzzle.ResetCount;
            try
            {
                puzzle.RequestReset();
                yield return WaitUntil(() => puzzle.ResetCount > before && puzzle.State == PuzzleState.Playing, 4f);
                yield return WaitSeconds(0.4f);
                Assert.AreEqual(before + 1, puzzle.ResetCount);
                Assert.IsNotNull(snapshot, "observed the actual black-frame restore");
                string spawnRoom = RoomName;
                foreach (RoomLayout room in m_Layout.rooms)
                {
                    RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room.roomId);
                    Assert.AreEqual(shell.InitialPose, shell.Pose);
                    foreach (DoorLayout door in room.doors)
                    {
                        string id = door.socketId;
                        Assert.AreEqual(m_InitialDiscovery[id], snapshot[id], id + " Start snapshot");
                        Assert.AreEqual(m_InitialDiscovery[id] || room.roomId == spawnRoom, G.Socket(id).IsDiscovered, id + " snapshot + spawn discovery");
                        string partner = m_Layout.connections.Where(c => c.a == id || c.b == id)
                            .Select(c => c.a == id ? c.b : c.a).SingleOrDefault();
                        Assert.AreEqual(partner, G.PartnerOf(id), id + " initial connection");
                        Assert.AreEqual(door.powered, G.IsPowered(id), id + " initial power after debounce");
                        Assert.IsFalse(Box.Traversal.IsHeld(id));
                        Assert.IsTrue(Box.Traversal.IsArmed(id));
                    }
                }
                Assert.AreEqual(m_Layout.connections.Count, G.Connections.Count());
                Assert.Less(Vector3.Distance(m_InitialBox, Box.transform.position), 0.02f);
                Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
                Assert.AreEqual(m_InitialBoxRoom, Box.Room.RoomId, "foreign-room box returned home");
                Assert.IsTrue(Box.IsGrounded && !Box.InStasis && !Box.IsBeingPushed);
                Assert.IsEmpty(Box.Traversal.Disarmed);
                Assert.IsFalse(Plate.IsPressed);
                Assert.IsFalse(Traversal.IsTransitioning);
                Assert.IsEmpty(Traversal.Arming.Disarmed);
                Assert.AreEqual(0, puzzle.Connects + puzzle.Traversals + puzzle.Rotations + puzzle.Cuts + puzzle.Folds);
                AssertAtSpawn(m_Layout.playerSpawn.position, Quaternion.Euler(0f, m_Layout.playerSpawn.yawDegrees, 0f) * Vector3.forward);
            }
            finally { puzzle.PuzzleReset -= OnReset; gaze.enabled = gazeEnabled; }
        }

        protected IEnumerator MainRun()
        {
            bool? verdict = null;
            string failure = "autoplay timeout in game time";
            bool goalReached = false;
            var lines = new List<string>();
            var puzzle = Puzzle;
            int beforeTraversals = puzzle.Traversals, beforeConnects = puzzle.Connects, resets = puzzle.ResetCount;
            void Done(AutoplayRunner runner) { if (runner.LevelId == SceneName) { verdict = runner.Passed; failure = runner.FailReason; } }
            void Complete(GoalZone goal) { goalReached = goal.Contains(Motor.FeetPosition); }
            void Capture(string line, string stack, LogType type) { lines.Add(line); }
            AutoplayRunner.Finished += Done;
            puzzle.Completed += Complete;
            Application.logMessageReceived += Capture;
            var go = new GameObject("C2T test autoplay");
            try
            {
                if (SceneName == LevelC2T1Autoplay.Id) go.AddComponent<LevelC2T1Autoplay>();
                else if (SceneName == LevelC2T2Autoplay.Id) go.AddComponent<LevelC2T2Autoplay>();
                else go.AddComponent<LevelC2T3Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 240f);
                Assert.AreEqual(true, verdict, failure);
                Assert.IsTrue(goalReached, "actual GoalZone containment at PuzzleDirector completion");
                Assert.IsTrue(puzzle.State == PuzzleState.Completing || puzzle.IsComplete);
                Assert.IsTrue(lines.Any(l => l.StartsWith("[PuzzleDirector] PuzzleComplete ")));
                Assert.AreEqual(SceneName == LevelC2T2Autoplay.Id ? 4 : 3, puzzle.Traversals - beforeTraversals);
                Assert.AreEqual(SceneName == LevelC2T3Autoplay.Id ? 2 : 0, puzzle.Connects - beforeConnects);
                Assert.AreEqual(resets, puzzle.ResetCount, "autoplay never resets");
                Assert.AreEqual(1, lines.Count(l => l.StartsWith("[Playtest] object_traverse ") && l.Contains("result=ok")));
            }
            finally
            {
                AutoplayRunner.Finished -= Done;
                if (puzzle != null) puzzle.Completed -= Complete;
                Application.logMessageReceived -= Capture;
                if (go != null) Object.Destroy(go);
            }
        }

        protected IEnumerator FinishWithoutReset()
        {
            Assert.AreEqual(0, Puzzle.ResetCount, "recovery must not borrow Reset");
            bool complete = false, logged = false;
            var puzzle = Puzzle;
            void OnComplete(GoalZone goal) { complete = goal.Contains(Motor.FeetPosition); }
            void Capture(string line, string stack, LogType type) { logged |= line.StartsWith("[PuzzleDirector] PuzzleComplete "); }
            puzzle.Completed += OnComplete;
            Application.logMessageReceived += Capture;
            try
            {
                Input.enabled = true;
                yield return WalkOntoGoal();
                Assert.IsTrue(complete && logged, "GoalZone + PuzzleComplete, not just Room_X membership");
                Assert.AreEqual(1, puzzle.CompletionCount);
            }
            finally { puzzle.Completed -= OnComplete; Application.logMessageReceived -= Capture; }
        }

        protected static void GlassRay(Vector3 eye, Vector3 target)
        {
            Vector3 d = target - eye;
            RaycastHit[] hits = Physics.RaycastAll(eye, d.normalized, d.magnitude - 0.04f, ~0, QueryTriggerInteraction.Ignore)
                .Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
            Assert.IsTrue(hits.Any(h => WindowGlass.Is(h.collider)));
            Assert.IsFalse(hits.Any(h => !WindowGlass.Is(h.collider)), "plate sightline through real sealed-window geometry");
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2T1PlayTests : LevelC2TPlayTests
    {
        protected override string SceneName => LevelC2T1Autoplay.Id;

        IEnumerator TakeBox()
        {
            yield return Cross("Socket_H_store", "Room_S");
            yield return Go(new Vector3(1.5f, 0f, 12f));
            yield return Go(new Vector3(1.5f, 0f, 15.1f));
            yield return Go(new Vector3(0f, 0f, 15.1f));
            yield return Send("Socket_S_store", "Socket_H_store", "Room_H");
        }

        IEnumerator PlateBox()
        {
            yield return PushTo(Vector3.back, new Vector3(0f, 0.5f, 0f));
            yield return Go(new Vector3(-1.1f, 0f, 1.5f));
            yield return Go(new Vector3(-1.1f, 0f, 0f));
            yield return PushTo(Vector3.right, new Vector3(2f, 0.5f, 0f));
            BoxOnPlate(new Vector3(2f, 0.5f, 0f));
            yield return Go(new Vector3(0f, 0f, -2f));
            yield return Power(true, "Socket_H_exit", "Socket_X_entry");
        }

        IEnumerator Exit()
        {
            yield return Cross("Socket_H_exit", "Room_X");
            yield return Power(true, "Socket_H_exit", "Socket_X_entry");
            yield return FinishWithoutReset();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_BoxThroughWall_Nudge_TrayPower_GoalCompletes()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator OfflineExit_LeaveBoxInStore_ReturnAndCompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return OfflineDoor("Socket_H_exit");
            Assert.AreEqual("Room_S", Box.Room.RoomId);
            yield return Cross("Socket_H_store", "Room_S");
            yield return Cross("Socket_S_store", "Room_H");
            Assert.AreEqual("Room_S", Box.Room.RoomId, "player returned without taking box");
            yield return TakeBox();
            yield return Follow("Socket_S_store", "Socket_H_store", "Room_H");
            yield return PlateBox();
            yield return Exit();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WallRoundTrip_ClearRearmsBox_ResendAndCompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return TakeBox();
            yield return Follow("Socket_S_store", "Socket_H_store", "Room_H");
            yield return Go(new Vector3(1.5f, 0f, 3.5f));
            yield return Go(new Vector3(1.5f, 0f, 1f));
            yield return Go(new Vector3(0f, 0f, 1f));
            yield return Send("Socket_H_store", "Socket_S_store", "Room_S");
            yield return Follow("Socket_H_store", "Socket_S_store", "Room_S");
            yield return Go(new Vector3(1.5f, 0f, 11f));
            yield return Go(new Vector3(1.5f, 0f, 13.7f));
            yield return Go(new Vector3(0f, 0f, 13.7f));
            yield return Send("Socket_S_store", "Socket_H_store", "Room_H");
            yield return Follow("Socket_S_store", "Socket_H_store", "Room_H");
            yield return PlateBox();
            Assert.AreEqual(3, Box.Traversal.TraversalCount);
            yield return Exit();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlateReleased_BoxCanBePushedBack_CompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Power(true, "Socket_H_exit", "Socket_X_entry");
            yield return Go(new Vector3(2f, 0f, -2f));
            yield return Power(false, "Socket_H_exit", "Socket_X_entry");
            yield return OfflineDoor("Socket_H_exit");
            yield return TakeBox();
            yield return Follow("Socket_S_store", "Socket_H_store", "Room_H");
            yield return PlateBox();
            // Approach the east face around the tray, then move the actual box off it.
            yield return Go(new Vector3(3.1f, 0f, -1.5f));
            yield return Go(new Vector3(3.1f, 0f, 0f));
            yield return PushTo(Vector3.left, new Vector3(0f, 0.5f, 0f));
            yield return Go(new Vector3(1.1f, 0f, -1.5f));
            yield return Go(new Vector3(-1.1f, 0f, -1.5f));
            yield return Power(false, "Socket_H_exit", "Socket_X_entry");
            yield return Go(new Vector3(-1.1f, 0f, 0f));
            yield return PushTo(Vector3.right, new Vector3(2f, 0.5f, 0f));
            yield return Go(new Vector3(0f, 0f, -2f));
            yield return Power(true, "Socket_H_exit", "Socket_X_entry");
            yield return Exit();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_FromStore_WallArrival_AndPoweredPlate_RestoresDiscovery()
        {
            yield return LoadRobot();
            yield return ResetInitial();
            yield return TakeBox();
            Assert.AreEqual("Room_H", Box.Room.RoomId);
            Assert.IsFalse(Box.Traversal.IsArmed("Socket_H_store"));
            yield return ResetInitial();
            yield return TakeBox();
            yield return Follow("Socket_S_store", "Socket_H_store", "Room_H");
            yield return PlateBox();
            yield return Cross("Socket_H_exit", "Room_X");
            Assert.IsTrue(G.Socket("Socket_X_entry").IsDiscovered);
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_entry").IsDiscovered, "previous visit to X is not retained");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OccupiedExit_RejectsBox_Flashes_HoldsOneSecond_ThenRetries()
        {
            yield return LoadRobot();
            yield return Cross("Socket_H_store", "Room_S");
            // Focused occupancy fixture, explicitly requested by T1 §1.10: the player cannot ordinarily
            // stand in H while also pushing from S. Drive the real body's push API without moving its transform.
            Motor.Teleport(new Vector3(0f, 0f, 3.5f), Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            float refused = -1f;
            void Reject(MovableBody body, string source, string target, ObjectTraversalRejection why)
            {
                if (body != Box) return;
                Assert.AreEqual("Socket_S_store", source);
                Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, why);
                refused = Time.time;
            }
            ObjectTraversal.Rejected += Reject;
            int before = Box.Traversal.TraversalCount;
            try
            {
                float end = RobotTime + 8f;
                while (refused < 0f && RobotTime < end) { Box.TryPush(Vector3.back, Time.deltaTime); yield return null; }
                Assert.GreaterOrEqual(refused, 0f);
                Assert.AreEqual(before, Box.Traversal.TraversalCount);
                Assert.AreEqual("Room_S", Box.Room.RoomId);
                Assert.IsTrue(Box.Traversal.IsHeld("Socket_S_store") && Box.Visuals.IsFlashing);
                Motor.Teleport(new Vector3(2f, 0f, -2f), Quaternion.identity);
                Traversal.ResetState();
                float deadline = RobotTime + 5f;
                while (Box.Traversal.TraversalCount == before && RobotTime < deadline)
                {
                    if (Time.time < refused + 0.95f) Assert.AreEqual(before, Box.Traversal.TraversalCount);
                    Box.TryPush(Vector3.back, Time.deltaTime);
                    if (Box.Traversal.TraversalCount > before) Assert.GreaterOrEqual(Time.time - refused, ObjectTraversal.RetryInterval - 0.001f);
                    yield return null;
                }
                Assert.AreEqual(before + 1, Box.Traversal.TraversalCount);
                Assert.AreEqual("Room_H", Box.Room.RoomId);
            }
            finally { ObjectTraversal.Rejected -= Reject; }
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OffAxisWallPush_BlocksOutsideDoor_ResetRestoresBox()
        {
            yield return LoadRobot();
            yield return Cross("Socket_H_store", "Room_S");
            yield return Go(new Vector3(-1.1f, 0f, 12f));
            yield return Go(new Vector3(-1.1f, 0f, 14f));
            yield return PushTo(Vector3.right, new Vector3(1.4f, 0.5f, 14f));
            yield return Go(new Vector3(0f, 0f, 15.1f));
            yield return Go(new Vector3(1.4f, 0f, 15.1f));
            yield return Drive(Vector3.back, 3f);
            Assert.AreEqual("Room_S", Box.Room.RoomId);
            Assert.AreEqual(0, Box.Traversal.TraversalCount, "offset box hits wall, not door plane");
            Assert.That(Box.transform.position.z, Is.InRange(10.49f, 10.6f));
            // Deliberate continuous state outside the named proof graph; this verifies Reset, not zero-dead-state recovery.
            yield return ResetInitial();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2T2PlayTests : LevelC2TPlayTests
    {
        protected override string SceneName => LevelC2T2Autoplay.Id;

        IEnumerator DirectDrop()
        {
            yield return Go(new Vector3(2f, 4f, -2.6f));
            yield return Go(new Vector3(0f, 4f, -2.6f));
            yield return Send("Socket_U_h1", "Socket_L_c", "Room_L", hatch: true);
            BoxOnPlate(new Vector3(0f, 0.5f, 0.9f));
            yield return Power(true, "Socket_L_exit", "Socket_X_entry");
        }

        IEnumerator WrongDrop()
        {
            yield return Go(new Vector3(2f, 4f, -0.4f));
            yield return Go(new Vector3(0f, 4f, -0.4f));
            yield return PushTo(Vector3.back, new Vector3(0f, 4.5f, -2.3f));
            yield return Go(new Vector3(-1.1f, 4f, -0.8f));
            yield return Go(new Vector3(-1.1f, 4f, -2.3f));
            yield return PushTo(Vector3.right, new Vector3(2.49f, 4.5f, -2.3f));
            yield return Send("Socket_U_side", "Socket_V_side", "Room_V");
            yield return Follow("Socket_U_side", "Socket_V_side", "Room_V");
            yield return PushTo(Vector3.right, new Vector3(14f, 4.5f, -2.3f));
            yield return Go(new Vector3(12.5f, 4f, -3.4f));
            yield return Go(new Vector3(14f, 4f, -3.4f));
            yield return Send("Socket_V_h2", "Socket_P_c", "Room_P", hatch: true);
            Assert.AreEqual(14f, Box.transform.position.x, 0.12f);
            Assert.AreEqual(0.9f, Box.transform.position.z, 0.02f, "empty-room landing preserves the south-edge hatch entry");
            yield return Power(false, "Socket_L_exit", "Socket_X_entry");
        }

        IEnumerator RecoverFromP(bool fromDrop)
        {
            if (fromDrop)
            {
                yield return Go(new Vector3(15.5f, 0f, 2.7f));
                yield return Go(new Vector3(14f, 0f, 2.7f));
                yield return PushTo(Vector3.back, new Vector3(14f, 0.5f, -2.3f));
            }
            yield return Go(new Vector3(Motor.FeetPosition.x, 0f, -1.1f));
            yield return Go(new Vector3(15.1f, 0f, -1.1f));
            yield return Go(new Vector3(15.1f, 0f, -2.3f));
            yield return PushTo(Vector3.left, new Vector3(11.51f, 0.5f, -2.3f));
            yield return Send("Socket_P_side", "Socket_L_side", "Room_L");
            yield return Follow("Socket_P_side", "Socket_L_side", "Room_L");
            yield return PushTo(Vector3.left, new Vector3(0f, 0.5f, -2.3f));
            yield return Go(new Vector3(1.5f, 0f, -3.4f));
            yield return Go(new Vector3(0f, 0f, -3.4f));
            yield return PushTo(Vector3.forward, new Vector3(0f, 0.5f, 0.9f));
            BoxOnPlate(new Vector3(0f, 0.5f, 0.9f));
            yield return Go(new Vector3(1.5f, 0f, 0f));
            yield return Power(true, "Socket_L_exit", "Socket_X_entry");
        }

        IEnumerator Exit()
        {
            yield return Go(new Vector3(1.5f, 0f, 2.7f));
            yield return Go(new Vector3(-2f, 0f, 2.7f));
            yield return Cross("Socket_L_exit", "Room_X");
            yield return Power(true, "Socket_L_exit", "Socket_X_entry");
            yield return FinishWithoutReset();
        }

        IEnumerator ReturnU(bool leaveSill = true)
        {
            yield return Go(new Vector3(1.5f, 0f, -2.3f));
            float arrivalY = -1f;
            void Arrive(string source, string target, TraversalResult result)
            {
                if (target == "Socket_U_return") arrivalY = Motor.FeetPosition.y;
            }
            Traversal.Traversed += Arrive;
            try { yield return Cross("Socket_L_return", "Room_U", jump: true, settle: false); }
            finally { Traversal.Traversed -= Arrive; }
            Assert.GreaterOrEqual(arrivalY, 5.59f, "arrived above the 1.6 m upper sill");
            if (!leaveSill) Assert.GreaterOrEqual(Motor.FeetPosition.y, 5.59f, "Reset begins at the high arrival sill");
            if (leaveSill)
            {
                // The initial box occupies x=[-0.5,0.5], z=[-2,-1]. Leave its side before stopping.
                float end = RobotTime + 4f;
                try
                {
                    while (RobotTime < end && (Motor.FeetPosition.x < 1.5f || !Motor.IsGrounded
                        || Mathf.Abs(Motor.FeetPosition.y - 4.01f) >= 0.05f))
                    {
                        float angle = ObjectPushRobot.TurnToward(Motor, Camera, Vector3.right);
                        Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                        yield return null;
                    }
                }
                finally { Motor.ClearInput(); }
                yield return WaitUntil(() => Motor.IsGrounded && Motor.Velocity.magnitude < 0.05f, 4f);
                Assert.IsTrue(Motor.IsGrounded);
                Assert.AreEqual(4.01f, Motor.FeetPosition.y, 0.05f, "actually left high sill and landed on U floor");
                Assert.Less(Motor.Velocity.magnitude, 0.05f, "stopped beside the initial box");
                yield return Go(new Vector3(1.5f, 4f, -2.6f));
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_Observe_DropBoxThenPlayer_SustainedPower_GoalCompletes()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongChute_ToEmptyP_WallRecoveryCompletesWithoutReset()
        {
            yield return LoadRobot();
            yield return WrongDrop();
            yield return DropPlayer("Socket_V_h2", "Room_P");
            yield return RecoverFromP(true);
            Assert.AreEqual(3, Box.Traversal.TraversalCount, "U-V, V-P, P-L deliveries");
            yield return Exit();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerFirstH1_EmptyLanding_JumpReturn_ThenCompleteWithoutReset()
        { yield return PlayerFirst(false); }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerFirstH2_LowWallToL_JumpReturn_ThenCompleteWithoutReset()
        { yield return PlayerFirst(true); }

        IEnumerator PlayerFirst(bool secondChute)
        {
            yield return LoadRobot();
            if (secondChute)
            {
                yield return Cross("Socket_U_side", "Room_V");
                yield return DropPlayer("Socket_V_h2", "Room_P");
                yield return Cross("Socket_P_side", "Room_L");
            }
            else yield return DropPlayer("Socket_U_h1", "Room_L");
            Assert.AreEqual("Room_U", Box.Room.RoomId, "player left the only box upstairs");
            Assert.AreEqual(0, Box.Traversal.TraversalCount);
            yield return Power(false, "Socket_L_exit", "Socket_X_entry");
            yield return Go(new Vector3(1.5f, 0f, 2.7f));
            yield return Go(new Vector3(-2f, 0f, 2.7f));
            yield return OfflineDoor("Socket_L_exit");
            yield return Go(new Vector3(-2f, 0f, 2.7f));
            yield return Go(new Vector3(1.5f, 0f, 2.7f));
            yield return ReturnU();
            Assert.AreEqual(0, Puzzle.ResetCount);
            yield return MainRun();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlateBoxSentToP_ExitLosesPower_ResendAndCompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return DirectDrop();
            yield return DropPlayer("Socket_U_h1", "Room_L");
            yield return Go(new Vector3(1.5f, 0f, 2.7f));
            yield return Go(new Vector3(0f, 0f, 2.7f));
            yield return PushTo(Vector3.back, new Vector3(0f, 0.5f, -2.3f));
            yield return Go(new Vector3(-1.1f, 0f, -1.1f));
            yield return Go(new Vector3(-1.1f, 0f, -2.3f));
            yield return Power(false, "Socket_L_exit", "Socket_X_entry");
            yield return PushTo(Vector3.right, new Vector3(2.49f, 0.5f, -2.3f));
            yield return Send("Socket_L_side", "Socket_P_side", "Room_P");
            yield return Follow("Socket_L_side", "Socket_P_side", "Room_P");
            yield return PushTo(Vector3.right, new Vector3(14f, 0.5f, -2.3f));
            yield return RecoverFromP(false);
            yield return Exit();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_FromL_FromP_AndHighReturnSill_RestoresUpperBoxAndOfflineExit()
        {
            yield return LoadRobot();
            yield return DirectDrop();
            yield return ResetInitial();
            yield return WrongDrop();
            yield return ResetInitial();
            yield return DropPlayer("Socket_U_h1", "Room_L");
            yield return ReturnU(false);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator ReturnSills_BlockGroundedBoxAtBothEnds_ResetRestores()
        {
            yield return LoadRobot();
            // Focused sill probes, not a substitute for the real recovery routes above.
            foreach (string socket in new[] { "Socket_U_return", "Socket_L_return" })
            {
                DoorFrame frame = Graph.FrameOf(socket);
                RoomShell room = Graph.RoomOf(socket);
                Box.EnterStasis();
                Vector3 center = frame.Center - frame.Normal * 1.6f;
                center.y = frame.FloorPoint.y + 0.51f;
                Box.transform.position = center;
                Box.ExitStasis();
                Physics.SyncTransforms();
                // Keep the fixture player out of the push path / destination exit.
                Motor.Teleport(room.transform.position + new Vector3(2f, 0f, 0f), Quaternion.identity);
                Traversal.ResetState();
                yield return WaitSeconds(0.3f);
                int count = Box.Traversal.TraversalCount;
                float end = RobotTime + 1.5f;
                while (RobotTime < end) { Box.TryPush(frame.Normal, Time.deltaTime); yield return null; }
                Assert.AreEqual(count, Box.Traversal.TraversalCount, "box cannot climb " + frame.Threshold + " m sill");
                Assert.AreEqual(room.RoomId, Box.Room.RoomId);
                Assert.IsTrue(Box.IsGrounded);
                Assert.GreaterOrEqual(Vector3.Dot(frame.InnerCenter - Box.transform.position, frame.Normal), 0.49f);
                Assert.AreEqual(frame.FloorPoint.y + 0.5f, Box.transform.position.y, 0.02f);
                yield return ResetInitial();
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Windows_ShowEmptyPAndPlateL_ThroughSealedGlass()
        {
            yield return LoadRobot();
            yield return Go(new Vector3(3.36f, 4f, 1.5f));
            GlassRay(Camera.transform.position, new Vector3(14f, 0.025f, 0.9f));
            yield return Cross("Socket_U_side", "Room_V");
            yield return Go(new Vector3(10.36f, 4f, 1.5f));
            GlassRay(Camera.transform.position, new Vector3(0f, 0.025f, 0.9f));
            Assert.IsFalse(Plate.IsPressed);
            yield return ResetInitial();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2T3PlayTests : LevelC2TPlayTests
    {
        protected override string SceneName => LevelC2T3Autoplay.Id;

        IEnumerator DiscoverBoth()
        {
            Assert.AreEqual("Room_H", RoomName);
            yield return See(new Vector3(-3.64f, 0f, -1.64f), "Socket_K_r");
            yield return See(new Vector3(-3.14f, 0f, -3.64f), "Socket_X_r");
            Scanner.Open = true;
            yield return WaitSeconds(0.2f);
            StringAssert.Contains("K-1", Scanner.Text);
            StringAssert.Contains("X-1", Scanner.Text);
            yield return Go(new Vector3(2f, 0f, 2f));
        }

        IEnumerator DeliverK()
        {
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Go(new Vector3(0f, 0f, 0f));
            yield return Send("Socket_H_r", "Socket_K_r", "Room_K");
            yield return Follow("Socket_H_r", "Socket_K_r", "Room_K");
        }

        IEnumerator PlateBox()
        {
            yield return PushTo(Vector3.back, new Vector3(-12f, 0.5f, 0.5f));
            BoxOnPlate(new Vector3(-12f, 0.5f, 0.5f));
            yield return Go(new Vector3(-10f, 0f, 2f));
            yield return Power(true, "Socket_X_r");
        }

        IEnumerator ExitFromK()
        {
            Assert.IsNull(G.PartnerOf("Socket_H_r"), "old H-K delivery link replaced");
            Assert.AreEqual("Socket_X_r", G.PartnerOf("Socket_K_r"));
            Vector3 position = Box.transform.position;
            yield return Power(true, "Socket_X_r");
            yield return Cross("Socket_K_r", "Room_X");
            Assert.AreEqual("Room_K", Box.Room.RoomId);
            Assert.Less(Vector3.Distance(position, Box.transform.position), 0.02f, "power box stays in K through replacement / traversal");
            yield return Power(true, "Socket_X_r");
            yield return FinishWithoutReset();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Main_ReturnH_ReplaceConnection_BoxRemainsInK_GoalCompletes()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Alternative_ConnectKToXBeforePlate_PowerThenCompleteWithoutReset()
        { yield return Alternative(true); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Alternative_PlateBeforeConnectKToX_CompleteWithoutReset()
        { yield return Alternative(false); }

        IEnumerator Alternative(bool connectFirst)
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return DeliverK();
            if (connectFirst)
            {
                // Stand beside the source, not behind the box: keep the box out of the CONNECT aim ray.
                yield return Go(new Vector3(-10f, 0f, 3.1f));
                yield return MakeConnect("Socket_K_r", "Socket_X_r");
                Assert.IsFalse(G.IsPowered("Socket_X_r"), "CONNECT does not require power");
                Assert.IsFalse(Graph.IsTraversable("Socket_K_r"));
                yield return Go(new Vector3(-12f, 0f, 3.5f));
            }
            yield return PlateBox();
            if (!connectFirst) yield return MakeConnect("Socket_K_r", "Socket_X_r");
            yield return ExitFromK();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OfflineFirstConnection_BlocksPlayerAndBox_ReconnectKAndCompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_X_r");
            yield return Go(new Vector3(2f, 0f, 3.1f));
            yield return Go(new Vector3(0f, 0f, 3.1f));
            int playerBefore = Traversal.TraversalCount;
            yield return Drive(Vector3.forward, 1f);
            Assert.AreEqual(playerBefore, Traversal.TraversalCount);
            yield return Go(new Vector3(2f, 0f, 3.1f));
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Go(new Vector3(0f, 0f, 0f));
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.Traversed;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, Box, "Socket_H_r", 3f, o => outcome = o);
            Assert.AreEqual(ObjectPushRobot.Outcome.TimedOut, outcome, "offline door gives no box crossing");
            Assert.AreEqual(0, Box.Traversal.TraversalCount);
            Assert.AreEqual("Room_H", Box.Room.RoomId);
            Assert.IsFalse(G.IsPowered("Socket_X_r"));
            yield return Go(new Vector3(2f, 0f, 2f));
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return Send("Socket_H_r", "Socket_K_r", "Room_K");
            yield return Follow("Socket_H_r", "Socket_K_r", "Room_K");
            yield return PlateBox();
            yield return MakeConnect("Socket_K_r", "Socket_X_r");
            yield return ExitFromK();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerFirst_BoxLeftInH_ReturnForBox_CompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            // Walk around the untouched box to reach the north door.
            yield return Go(new Vector3(2f, 0f, 3f));
            yield return Go(new Vector3(0f, 0f, 3f));
            // Cross()'s normal approach would brush the north face of the stored box at z=1.5.
            int count = Traversal.TraversalCount;
            float end = RobotTime + 8f;
            try
            {
                while (Traversal.TraversalCount == count && RobotTime < end)
                {
                    FaceToward(Motor.FeetPosition + Vector3.forward);
                    Motor.MoveInput = Traversal.IsTransitioning ? Vector2.zero : Vector2.up;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitUntil(() => RoomName == "Room_K" && !Traversal.IsTransitioning, 4f);
            Assert.AreEqual(count + 1, Traversal.TraversalCount);
            Assert.AreEqual("Room_K", RoomName);
            Assert.AreEqual("Room_H", Box.Room.RoomId);
            Assert.AreEqual(0, Box.Traversal.TraversalCount);
            yield return Go(new Vector3(-10f, 0f, 2f));
            yield return Power(false, "Socket_X_r");
            yield return Cross("Socket_K_r", "Room_H");
            // Return has nudged the H box only if it was actually in the exit volume; at z=1.5 it is not.
            yield return Go(new Vector3(2f, 0f, 3f));
            yield return DeliverK();
            yield return PlateBox();
            yield return MakeConnect("Socket_K_r", "Socket_X_r");
            yield return ExitFromK();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator DisconnectAfterBoxArrival_DoesNotRecallBox_ReconnectAndCompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Go(new Vector3(0f, 0f, 0f));
            yield return Send("Socket_H_r", "Socket_K_r", "Room_K");
            Vector3 position = Box.transform.position;
            yield return Go(new Vector3(2f, 0f, 2f));
            yield return MakeConnect("Socket_H_r", "Socket_X_r");
            Assert.IsNull(G.PartnerOf("Socket_K_r"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_K_r"));
            yield return Power(false, "Socket_X_r");
            Assert.AreEqual("Room_K", Box.Room.RoomId);
            Assert.Less(Vector3.Distance(position, Box.transform.position), 0.02f);
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return Follow("Socket_H_r", "Socket_K_r", "Room_K");
            yield return PlateBox();
            yield return MakeConnect("Socket_K_r", "Socket_X_r");
            yield return ExitFromK();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator BoxReturnedToH_RearmsAndDeliversAgain_CompleteWithoutReset()
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return DeliverK();
            yield return Go(new Vector3(-10f, 0f, 3.5f));
            yield return Go(new Vector3(-10f, 0f, 1f));
            yield return Go(new Vector3(-12f, 0f, 1f));
            yield return Send("Socket_K_r", "Socket_H_r", "Room_H");
            yield return Follow("Socket_K_r", "Socket_H_r", "Room_H");
            yield return Go(new Vector3(2f, 0f, 3f));
            yield return DeliverK();
            yield return PlateBox();
            yield return MakeConnect("Socket_K_r", "Socket_X_r");
            Assert.AreEqual(3, Box.Traversal.TraversalCount);
            yield return ExitFromK();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlateRemoval_CannotSendBoxIntoX_ReconnectDeliveryRecoversWithoutReset()
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return DeliverK();
            yield return PlateBox();
            yield return MakeConnect("Socket_K_r", "Socket_X_r");
            yield return Go(new Vector3(-10f, 0f, -1f));
            yield return Go(new Vector3(-12f, 0f, -1f));
            yield return Go(ObjectPushRobot.PushStance(Motor, Box, Vector3.forward));
            int count = Box.Traversal.TraversalCount;
            float firstOffAt = -1f;
            Vector3 firstOffPosition = default;
            float end = RobotTime + 4f;
            try
            {
                while (RobotTime < end)
                {
                    FaceToward(Motor.FeetPosition + Vector3.forward);
                    Motor.MoveInput = Vector2.up;
                    if (!G.IsPowered("Socket_X_r") && firstOffAt < 0f)
                    { firstOffAt = RobotTime; firstOffPosition = Box.transform.position; }
                    Assert.AreEqual(count, Box.Traversal.TraversalCount, "continuous pushing must not carry the power box into X");
                    Assert.AreEqual("Room_K", Box.Room.RoomId);
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            Assert.GreaterOrEqual(firstOffAt, 0f, "power actually fell while moving away from plate");
            Assert.Less(firstOffPosition.z, Graph.FrameOf("Socket_K_r").Center.z - 0.3f, "power lost before door plane, not one frame after crossing");
            yield return Go(new Vector3(-10f, 0f, 2f));
            yield return Power(false, "Socket_X_r");
            Assert.IsFalse(Box.Traversal.IsOpen("Socket_K_r"));
            // The box is now against the offline north wall. Use the still-powered K/H pair to retrieve it.
            yield return MakeConnect("Socket_K_r", "Socket_H_r");
            yield return Send("Socket_K_r", "Socket_H_r", "Room_H");
            yield return Follow("Socket_K_r", "Socket_H_r", "Room_H");
            yield return Go(new Vector3(2f, 0f, 3f));
            yield return DeliverK();
            yield return PlateBox();
            yield return MakeConnect("Socket_K_r", "Socket_X_r");
            yield return ExitFromK();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_Unconnected_Arrival_AndRewiredPlate_RestoresThenRediscovers()
        {
            yield return LoadRobot();
            yield return DiscoverBoth();
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_K_r").IsDiscovered || G.Socket("Socket_X_r").IsDiscovered);
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return Go(new Vector3(2f, 0f, 0f));
            yield return Go(new Vector3(0f, 0f, 0f));
            yield return Send("Socket_H_r", "Socket_K_r", "Room_K");
            yield return ResetInitial();
            yield return DiscoverBoth();
            yield return MakeConnect("Socket_H_r", "Socket_K_r");
            yield return DeliverK();
            yield return PlateBox();
            yield return Cross("Socket_K_r", "Room_H");
            yield return Go(new Vector3(0f, 0f, 2f));
            yield return MakeConnect("Socket_H_r", "Socket_X_r");
            Assert.IsNull(G.PartnerOf("Socket_K_r"));
            Assert.AreEqual("Room_K", Box.Room.RoomId);
            yield return Go(new Vector3(-3.36f, 0f, 0.5f));
            GlassRay(Camera.transform.position, new Vector3(-11.49f, 0.5f, 0.5f));
            yield return Power(true, "Socket_X_r");
            BoxOnPlate(new Vector3(-12f, 0.5f, 0.5f));
            yield return ResetInitial();
            yield return DiscoverBoth();
        }
    }
}
