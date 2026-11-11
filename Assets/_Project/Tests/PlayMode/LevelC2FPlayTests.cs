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
    public abstract class LevelC2FPlayTests : LevelRobotFixture
    {
        protected static MovableBody Intro => MovableBody.All.Single(b => b.Id == "Box_Intro");
        protected static MovableBody Parcel => MovableBody.All.Single(b => b.Id == "Box_Parcel");
        protected static SocketGazeDiscovery Gaze => Object.FindAnyObjectByType<SocketGazeDiscovery>();
        protected static PlayerInputController Input => Motor.GetComponent<PlayerInputController>();
        protected static string RoomNear => Graph.FindRoomContaining(Motor.transform.position, 0.6f)?.RoomId;
        static string PlayerState => $"position={Motor.transform.position:F3}, feet={Motor.FeetPosition:F3}, "
            + $"PlayerRoom={RoomName}, TraversalCount={Traversal.TraversalCount}, IsTransitioning={Traversal.IsTransitioning}, "
            + $"grounded={Motor.IsGrounded}, speed={Motor.HorizontalSpeed:F3}, fade={Traversal.FadeAlpha:F3}";
        protected bool IsF1 => SceneName == LevelC2F1Autoplay.Id;
        LevelLayout m_Layout;
        readonly Dictionary<string, bool> m_Discovery = new Dictionary<string, bool>();
        readonly Dictionary<string, (Vector3 position, Quaternion rotation, string room)> m_Boxes =
            new Dictionary<string, (Vector3, Quaternion, string)>();

        protected static PressurePlate Plate(string id) => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == id);

        protected IEnumerator LoadRobot()
        {
            m_Discovery.Clear();
            void BeforeStart(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != SceneName) return;
                foreach (DoorSocketInfo socket in G.Sockets) m_Discovery.Add(socket.SocketId, socket.IsDiscovered);
            }
            SceneManager.sceneLoaded += BeforeStart;
            try { yield return LoadAndSettle(); }
            finally { SceneManager.sceneLoaded -= BeforeStart; }
            Assert.AreEqual(G.Sockets.Count(), m_Discovery.Count, "discovery captured before the Start snapshot");
            Input.enabled = false;
            Motor.ClearInput();
            m_Layout = LevelLayout.FromJson(Graph.LevelJson.text);
            m_Boxes.Clear();
            foreach (MovableBody box in MovableBody.All) m_Boxes.Add(box.Id, (box.transform.position, box.transform.rotation, box.Room.RoomId));
            Assert.AreEqual(2, m_Boxes.Count);
            Assert.IsTrue(Graph.ObjectTraversalEnabled);
        }

        protected IEnumerator Walk(Vector3 feet, float tolerance = 0.06f)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, tolerance, Time.time + 12f);
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, tolerance + 0.1f,
                $"walk to {feet}; {PlayerState}");
        }

        protected IEnumerator Drive(Vector3 axis, float seconds, bool jump = false)
        {
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + axis);
            float end = RobotTime + seconds, nextJump = 0f;
            try
            {
                while (RobotTime < end)
                {
                    Motor.MoveInput = Vector2.up;
                    if (jump && Motor.IsGrounded && RobotTime >= nextJump)
                    { Motor.RequestJump(); nextJump = RobotTime + 0.75f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.35f);
        }

        protected IEnumerator Cross(string socket, string room, Vector3 safe)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            string target = G.PartnerOf(socket);
            int before = Traversal.TraversalCount;
            if (frame.Category != DoorCategory.Floor) yield return Walk(frame.Center - frame.Normal * 1.8f);
            Camera.SetPitch(0f);
            float end = RobotTime + 10f;
            try
            {
                while (Traversal.TraversalCount == before && !Traversal.IsTransitioning && RobotTime < end)
                {
                    Vector3 axis = frame.Category == DoorCategory.Floor ? frame.Center - Motor.FeetPosition : frame.Normal;
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up * (frame.Category == DoorCategory.Floor ? 0.25f : 1f) : Vector2.zero;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitUntil(() => Traversal.TraversalCount == before + 1 && !Traversal.IsTransitioning, 5f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount, $"{socket} crossed exactly once into {room}; {PlayerState}");
            Assert.IsFalse(Traversal.IsTransitioning, $"{socket} transition ended; {PlayerState}");
            DoorFrame exit = Graph.FrameOf(target);
            // Match the autoplay: leave the wall tunnel before asking RoomGraphManager for the current room.
            // A longer straight walk from L_man would push the parcel under L_recv.
            if (exit.Category == DoorCategory.Wall)
                yield return Walk(exit.Center - exit.Normal * 0.8f);
            yield return WaitUntil(() => Motor.IsGrounded, 5f);
            Assert.IsTrue(Motor.IsGrounded, $"landed before walking away from {socket}; {PlayerState}");
            yield return Walk(safe);
            float stable = 0f;
            end = Time.time + 4f;
            while (stable < 0.2f && Time.time < end)
            {
                yield return null;
                stable = RoomName == room && Motor.IsGrounded && Motor.HorizontalSpeed < 0.05f && !Traversal.IsTransitioning
                    ? stable + Time.deltaTime : 0f;
            }
            Assert.GreaterOrEqual(stable, 0.2f, $"{socket} arrival stable in {room} for 0.2 game seconds; {PlayerState}");
            Assert.AreEqual(before + 1, Traversal.TraversalCount, $"{socket} did not cross again while settling; {PlayerState}");
            Assert.AreEqual(0.01f, Vector3.Dot(Motor.FeetPosition - Graph.RoomOf(target).FloorPoint, Motor.Up), 0.06f,
                $"safe spot uses actual posed floor, not the initial JSON origin; {PlayerState}");
            Assert.AreEqual(room, RoomName, $"{socket} settled at the safe spot; {PlayerState}");
        }

        protected IEnumerator Turn(int direction, Vector3 safe)
        {
            yield return Walk(safe);
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            Assert.IsTrue(Rotation.TryEnterPreview(), "ROTATE preview: " + Rotation.LastRejection);
            Assert.AreEqual(RotationAxis.X, Rotation.SelectedAxis);
            Rotation.SelectDirection(direction);
            int before = Rotation.CompletedRotations;
            Assert.IsTrue(Rotation.Confirm(), "ROTATE confirm: " + Rotation.LastRejection);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 5f);
            Assert.AreEqual(before + 1, Rotation.CompletedRotations);
            yield return WaitSeconds(0.3f);
        }

        protected IEnumerator Link(string source, string target, Vector3? aim = null)
        {
            Assert.AreEqual(G.Socket(source).RoomId, RoomName);
            yield return AimAt(aim ?? Graph.FrameOf(source).Center);
            Assert.IsTrue(Connect.Enter());
            yield return null;
            Assert.AreEqual(source, Connect.AimedSocket);
            Connect.Confirm();
            Assert.IsTrue(Connect.SelectTarget(target), target + " offered after actual discovery");
            Connect.Confirm();
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Camera.SetPitch(0f);
        }

        protected IEnumerator SeeX(Vector3 feet)
        {
            yield return Walk(feet);
            Assert.IsFalse(G.Socket("Socket_X_in").IsDiscovered, "this check must exercise fresh gaze discovery");
            Vector3? aim = C3TAutoplay.GazePoint(Gaze, Graph.FrameOf("Socket_X_in"), Camera.transform.position, "Socket_X_in");
            Assert.IsTrue(aim.HasValue, "real glazed sightline from " + Camera.transform.position);
            yield return AimAt(aim.Value);
            yield return WaitUntil(() => G.Socket("Socket_X_in").IsDiscovered, 3f);
            Assert.IsTrue(G.Socket("Socket_X_in").IsDiscovered);
            Camera.SetPitch(0f);
        }

        protected IEnumerator PushTo(MovableBody box, Vector3 axis, Vector3 center)
        {
            yield return Walk(ObjectPushRobot.PushStance(Motor, box, axis), 0.04f);
            Vector3 start = box.transform.position;
            int crossings = box.Traversal.TraversalCount;
            bool pushed = false;
            float end = RobotTime + 12f;
            try
            {
                while (Vector3.Dot(center - box.transform.position, axis) > 0.065f && RobotTime < end)
                {
                    float angle = ObjectPushRobot.TurnToward(Motor, Camera, axis);
                    Motor.MoveInput = Mathf.Abs(angle) < 10f ? Vector2.up : Vector2.zero;
                    pushed |= box.IsBeingPushed;
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            Vector3 released = box.transform.position;
            yield return WaitSeconds(0.35f);
            Assert.IsTrue(pushed, "the real motor collision hook moved " + box.Id);
            Assert.IsTrue(box.IsGrounded, "ordinary segment has settled support");
            Assert.LessOrEqual(Vector3.Distance(released, box.transform.position), 0.07f, "release sliding bound (one 60 fps frame at walking speed is 0.067 m)");
            Assert.Less(Vector3.Distance(center, box.transform.position), 0.15f, "named axis target, actual " + box.transform.position);
            Assert.Less(Vector3.ProjectOnPlane(box.transform.position - start, axis).magnitude, 0.06f, "no diagonal shortcut");
            Assert.AreEqual(crossings, box.Traversal.TraversalCount);
        }

        protected IEnumerator Send(MovableBody box, string socket, ObjectPushRobot.Outcome expected = ObjectPushRobot.Outcome.Traversed)
        {
            int before = box.Traversal.TraversalCount;
            int playerBefore = Traversal.TraversalCount;
            string room = RoomNear;
            ObjectPushRobot.Outcome result = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, socket, 12f, o => result = o);
            Assert.AreEqual(expected, result, $"{box.Id} -> {socket}, rejection={box.Traversal.LastRejection}");
            Assert.AreEqual(before + (expected == ObjectPushRobot.Outcome.Traversed ? 1 : 0), box.Traversal.TraversalCount);
            Assert.AreEqual(playerBefore, Traversal.TraversalCount, "only the box crosses");
            Assert.AreEqual(room, RoomNear, "player remains at the source, including same-room loops");
        }

        protected IEnumerator Land(MovableBody box, string room, Vector3 center, float horizontalTolerance = 0.15f)
        {
            yield return WaitUntil(() => box.Room?.RoomId == room && box.IsGrounded, 8f);
            yield return WaitSeconds(0.35f);
            Assert.AreEqual(room, box.Room?.RoomId);
            Assert.IsTrue(box.IsGrounded, "box settles after lip / hatch, actual " + box.transform.position);
            Assert.AreEqual(center.y, box.transform.position.y, 0.035f, "actual floor / shallow tray height");
            Assert.Less(Vector3.ProjectOnPlane(center - box.transform.position, Vector3.up).magnitude, horizontalTolerance);
        }

        protected IEnumerator Power(string id, bool expected = true, float seconds = 0.6f)
        {
            PressurePlate plate = Plate(id);
            yield return WaitUntil(() => plate.IsPressed == expected && plate.Powers.All(s => G.IsPowered(s) == expected), 3f);
            float end = RobotTime + seconds;
            while (RobotTime < end)
            {
                Assert.AreEqual(expected, plate.IsPressed, id + " stable beyond debounce");
                foreach (string socket in plate.Powers) Assert.AreEqual(expected, G.IsPowered(socket), socket);
                yield return null;
            }
        }

        protected IEnumerator CannotCross(string socket, bool jump = false)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            if (frame.Category != DoorCategory.Floor) yield return Walk(frame.Center - frame.Normal * 1.8f);
            else yield return Walk(frame.Center);
            int count = Traversal.TraversalCount;
            string room = RoomNear;
            Vector3 axis = frame.Category == DoorCategory.Floor ? Vector3.forward : frame.Normal;
            yield return Drive(axis, 2f, jump);
            Assert.AreEqual(count, Traversal.TraversalCount, socket + " physically blocks departure");
            Assert.AreEqual(room, RoomNear);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        // Focused collision setups only. Main solutions and documented recovery routes never place a body.
        protected static void PlaceBox(MovableBody box, Vector3 center)
        {
            box.EnterStasis();
            box.transform.position = center;
            box.ExitStasis();
            Physics.SyncTransforms();
        }

        protected static IEnumerator PlacePlayer(Vector3 feet)
        {
            Motor.ClearInput();
            Motor.Teleport(feet, Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.25f);
            Assert.IsTrue(Motor.IsGrounded);
        }

        protected IEnumerator ResetInitial()
        {
            Dictionary<string, bool> restored = null;
            void OnReset() { restored = G.Sockets.ToDictionary(s => s.SocketId, s => s.IsDiscovered); }
            var gaze = Gaze;
            bool gazeEnabled = gaze.enabled;
            gaze.enabled = false;
            Puzzle.PuzzleReset += OnReset;
            try
            {
                Input.enabled = true;
                yield return ResetByKey(); // reset itself goes through the input action
            }
            finally { Puzzle.PuzzleReset -= OnReset; gaze.enabled = gazeEnabled; Input.enabled = false; }
            Assert.IsNotNull(restored, "observed the snapshot on the black frame");
            foreach (RoomLayout room in m_Layout.rooms)
            {
                RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room.roomId);
                Assert.AreEqual(shell.InitialPose, shell.Pose, room.roomId);
                Assert.Less(Vector3.Distance(room.position, shell.transform.position), 0.001f);
                Assert.Less(Quaternion.Angle(Quaternion.identity, shell.transform.rotation), 0.01f);
                foreach (DoorLayout door in room.doors)
                {
                    string id = door.socketId;
                    Assert.AreEqual(m_Discovery[id], restored[id], id + " restored Start discovery");
                    Assert.AreEqual(m_Discovery[id] || room.roomId == (IsF1 ? "Room_A" : "Room_I"), G.Socket(id).IsDiscovered,
                        id + " snapshot plus rediscovered spawn room");
                    string partner = m_Layout.connections.Where(c => c.a == id || c.b == id).Select(c => c.a == id ? c.b : c.a).SingleOrDefault();
                    Assert.AreEqual(partner, G.PartnerOf(id), id + " restored connection");
                    Assert.AreEqual(door.powered, G.IsPowered(id), id + " restored power");
                    Assert.AreEqual(!G.IsTraversable(id) || Graph.PlayerPassBlock(id) != PassBlock.None, Graph.IsMembraneSolid(id), id + " membrane");
                    Assert.IsFalse(Graph.IsHeldClosed(id));
                }
            }
            foreach (MovableBody box in MovableBody.All)
            {
                var initial = m_Boxes[box.Id];
                Assert.AreEqual(initial.room, box.Room.RoomId, box.Id + " returned from foreign room");
                Assert.Less(Vector3.Distance(initial.position, box.transform.position), 0.02f);
                Assert.Less(Quaternion.Angle(initial.rotation, box.transform.rotation), 0.01f);
                Assert.IsTrue(box.IsGrounded && !box.InStasis && !box.IsBeingPushed);
                Assert.IsEmpty(box.Traversal.Disarmed);
                Assert.IsTrue(G.Sockets.All(s => !box.Traversal.IsHeld(s.SocketId)));
            }
            Assert.IsTrue(Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).All(p => !p.IsPressed));
            AssertAtSpawn(m_Layout.playerSpawn.position, Vector3.forward);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput);
            Assert.Less(Motor.Velocity.magnitude, 0.05f);
            Assert.IsFalse(Traversal.IsTransitioning);
            Assert.AreEqual(0f, Traversal.FadeAlpha);
            Assert.IsEmpty(Traversal.Arming.Disarmed);
            Assert.AreEqual(0, Puzzle.Rotations + Puzzle.Connects + Puzzle.Traversals + Puzzle.Folds + Puzzle.Cuts);
        }

        protected IEnumerator MainRun()
        {
            bool? verdict = null;
            string failure = "runner timed out in game time";
            bool goalInside = false, complete = false, logged = false;
            int[] counts = null;
            var arrivals = new Dictionary<string, (string target, string room, Vector3 center)>();
            var puzzle = Puzzle;
            void Arrival(MovableBody box, string source, string target)
            {
                Assert.IsFalse(arrivals.ContainsKey(source), "no repeated box loop at " + source);
                DoorFrame exit = Graph.FrameOf(target);
                Vector3 d = box.transform.position - exit.InnerCenter;
                Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(d, exit.Right)) + box.Size / 2f, exit.Width / 2f + 0.01f);
                Assert.LessOrEqual(Mathf.Abs(Vector3.Dot(d, exit.Up)) + box.Size / 2f, exit.Height / 2f + 0.01f);
                Assert.AreEqual(0.51f, Vector3.Dot(d, -exit.Normal), 0.015f, "whole one-metre box inside exit depth");
                Assert.IsFalse(box.Traversal.IsArmed(target), "arrival disarms the target for this box");
                arrivals.Add(source, (target, box.Room.RoomId, box.transform.position));
            }
            void Finished(AutoplayRunner run)
            {
                if (run.LevelId != SceneName) return;
                verdict = run.Passed; failure = run.FailReason;
                complete = puzzle.State == PuzzleState.Completing || puzzle.IsComplete;
            }
            void Completed(GoalZone goal)
            {
                goalInside = goal.Contains(Motor.FeetPosition + Motor.Up * 0.05f);
                counts = new[] { puzzle.Rotations, puzzle.Connects, puzzle.Traversals };
            }
            void Capture(string line, string stack, LogType type) { logged |= line.StartsWith("[PuzzleDirector] PuzzleComplete "); }
            ObjectTraversal.Traversed += Arrival;
            AutoplayRunner.Finished += Finished;
            puzzle.Completed += Completed;
            Application.logMessageReceived += Capture;
            var go = new GameObject("C2F test autoplay");
            try
            {
                if (IsF1) go.AddComponent<LevelC2F1Autoplay>();
                else go.AddComponent<LevelC2F2Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 300f);
                Assert.AreEqual(true, verdict, $"{failure}; {PlayerState}");
                Assert.IsTrue(goalInside && complete && logged, "GoalZone, Completed event and PuzzleComplete log all required");
                CollectionAssert.AreEqual(IsF1 ? new[] { 3, 1, 3 } : new[] { 2, 2, 8 }, counts);
                if (IsF1)
                {
                    AssertArrival("Socket_A_box", "Socket_PA_in", "Room_PA", new Vector3(12f, 3.49f, -0.6f));
                    AssertArrival("Socket_B_drop", "Socket_R_recv", "Room_R", new Vector3(10f, 7.49f, 12.8f));
                    AssertArrival("Socket_R_box", "Socket_P_in", "Room_P", new Vector3(24f, 3.49f, 12f));
                }
                else
                {
                    AssertArrival("Socket_I_E", "Socket_I_W", "Room_I", new Vector3(-3.49f, 0.8f, 0f));
                    AssertArrival("Socket_R_drop", "Socket_S_recv", "Room_S", new Vector3(12f, 3.49f, 25.5f));
                    AssertArrival("Socket_S_box", "Socket_L_recv", "Room_L", new Vector3(26f, 3.49f, 10.2f));
                    AssertArrival("Socket_L_E", "Socket_L_W", "Room_L", new Vector3(20.51f, 0.8f, 12f));
                }
                Assert.AreEqual(IsF1 ? 3 : 4, arrivals.Count);
            }
            finally
            {
                ObjectTraversal.Traversed -= Arrival;
                AutoplayRunner.Finished -= Finished;
                if (puzzle != null) puzzle.Completed -= Completed;
                Application.logMessageReceived -= Capture;
                if (go != null) Object.Destroy(go);
            }

            void AssertArrival(string source, string target, string room, Vector3 center)
            {
                Assert.IsTrue(arrivals.ContainsKey(source), source + " observed at mapping time");
                var actual = arrivals[source];
                Assert.AreEqual(target, actual.target);
                Assert.AreEqual(room, actual.room);
                Assert.Less(Vector3.Distance(center, actual.center), 0.15f, source + " actual arrival " + actual.center);
            }
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2F1PlayTests : LevelC2FPlayTests
    {
        protected override string SceneName => LevelC2F1Autoplay.Id;
        static readonly Vector3 SafeB = new Vector3(1.5f, 0f, 10.5f);
        static readonly Vector3 SafeR = new Vector3(13.5f, 0f, 10.5f);

        IEnumerator IntroAndB()
        {
            yield return Send(Intro, "Socket_A_box");
            yield return Land(Intro, "Room_PA", new Vector3(12f, 0.505f, -0.6f));
            yield return Power("Plate_A");
            yield return Cross("Socket_A_next", "Room_B", SafeB);
        }

        IEnumerator EnterR()
        {
            yield return IntroAndB();
            yield return Turn(+1, SafeB);
            yield return Land(Parcel, "Room_R", new Vector3(10f, 0.505f, 12.8f));
            Assert.IsTrue(Parcel.Traversal.IsArmed("Socket_R_recv"), "ceiling target rearms after the long fall");
            yield return Cross("Socket_B_drop", "Room_R", SafeR);
        }

        IEnumerator Align()
        {
            yield return Walk(new Vector3(8.95f, 0f, 10.5f));
            yield return PushTo(Parcel, Vector3.right, new Vector3(12f, 0.505f, 12.8f));
            yield return Walk(new Vector3(10.8f, 0f, 14.3f));
            yield return Walk(new Vector3(12f, 0f, 14.3f));
            yield return PushTo(Parcel, Vector3.back, new Vector3(12f, 0.505f, 12f));
            yield return Walk(new Vector3(13.5f, 0f, 13.1f));
            yield return Walk(SafeR);
        }

        IEnumerator Deliver()
        {
            yield return Align();
            yield return Link("Socket_R_box", "Socket_P_in");
            yield return Turn(+1, SafeR);
            yield return Land(Parcel, "Room_P", new Vector3(24f, 0.505f, 12f));
            yield return Power("Plate_P");
        }

        IEnumerator Finish()
        {
            yield return Turn(-1, SafeR);
            yield return Cross("Socket_R_exit", "Room_X", new Vector3(13.5f, 0f, 22.5f));
            Input.enabled = true;
            yield return WalkOntoGoal();
            Assert.AreEqual(1, Puzzle.CompletionCount);
        }

        // The detailed design has no fatal routes; the following errors must be recoverable.
        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_ExitBoxLandingsAndSustainedPlates_Completes()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Intro_GlassPlate_ObjectOnlyPlayerBlocked_ResetFromPA()
        {
            yield return LoadRobot();
            yield return Walk(new Vector3(3.36f, 0f, 0f));
            Vector3 eye = Camera.transform.position, target = new Vector3(12f, 0.025f, -0.6f);
            RaycastHit[] hits = Physics.RaycastAll(eye, (target - eye).normalized, Vector3.Distance(eye, target) - 0.04f,
                ~0, QueryTriggerInteraction.Ignore).Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
            Assert.IsTrue(hits.Any(h => WindowGlass.Is(h.collider)));
            Assert.IsTrue(hits.All(h => WindowGlass.Is(h.collider)), "PA plate visible only through real glass");
            yield return Walk(new Vector3(1.5f, 0f, 0f));
            yield return Send(Intro, "Socket_A_box");
            yield return Land(Intro, "Room_PA", new Vector3(12f, 0.505f, -0.6f));
            yield return Power("Plate_A", true, 2f);
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_A_box"));
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_PA_in"));
            yield return CannotCross("Socket_A_box");
            Assert.AreEqual("Socket_A_box", Traversal.LastPassRefused);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongBTurn_AndUnalignedRTurn_RecoverWithoutReset()
        {
            yield return LoadRobot();
            yield return IntroAndB();
            yield return Turn(-1, SafeB);
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_B_drop").Class);
            Assert.AreEqual("Room_B", Parcel.Room.RoomId);
            yield return Turn(+1, SafeB);
            yield return Turn(+1, SafeB);
            yield return Land(Parcel, "Room_R", new Vector3(10f, 0.505f, 12.8f));
            yield return Cross("Socket_B_drop", "Room_R", SafeR);
            yield return Turn(+1, SafeR);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId, "unaligned parcel misses the hatch");
            Assert.AreEqual(2.1f, Graph.FrameOf("Socket_R_recv").Threshold, 0.01f);
            Assert.AreEqual(2.9f, Graph.FrameOf("Socket_R_exit").Threshold, 0.01f);
            yield return Turn(-1, SafeR);
            yield return Deliver();
            yield return Finish();
            Assert.AreEqual(0, Puzzle.ResetCount);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator AxisEdges_BothDirections_Q2ReceiverMissesOriginalBox_HighWallCannotPassBox()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Turn(+1, SafeR);
            yield return Turn(+1, SafeR);
            DoorFrame receiver = Graph.FrameOf("Socket_R_recv");
            Assert.AreEqual(DoorClass.FloorHatch, receiver.Class);
            Assert.AreEqual(11.2f, receiver.Center.z, 0.01f);
            Assert.IsFalse(ObjectTraversal.Fits(receiver, Parcel.transform.position, Parcel.Size));
            yield return WaitSeconds(1f);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId);
            Assert.IsTrue(Parcel.IsGrounded);
            yield return Cross("Socket_R_recv", "Room_B", new Vector3(2.5f, 0f, 9.5f));
            yield return WaitUntil(() => Traversal.Arming.IsArmed("Socket_B_drop"), 2f);
            Assert.IsTrue(Traversal.Arming.IsArmed("Socket_B_drop"), "leave the arrival hatch before returning");
            yield return Cross("Socket_B_drop", "Room_R", SafeR);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId, "q2 detour is recoverable without carrying the box");
            yield return Turn(-1, SafeR);
            yield return Turn(-1, SafeR);
            yield return Align();
            yield return Walk(new Vector3(13.5f, 0f, 10.5f));
            yield return Walk(new Vector3(12f, 0f, 10.5f));
            yield return PushTo(Parcel, Vector3.forward, new Vector3(12f, 0.505f, 12.8f));
            yield return Walk(new Vector3(13.5f, 0f, 11f));
            yield return Walk(new Vector3(13.5f, 0f, 12.8f));
            yield return PushTo(Parcel, Vector3.left, new Vector3(10f, 0.505f, 12.8f));
            yield return Walk(new Vector3(10.8f, 0f, 10.5f));
            yield return Walk(new Vector3(8.95f, 0f, 10.5f));
            yield return PushTo(Parcel, Vector3.right, new Vector3(12f, 0.505f, 12.8f));
            yield return Walk(new Vector3(12f, 0f, 10.5f));
            yield return Link("Socket_R_box", "Socket_P_in");
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_R_box").Class);
            Assert.AreEqual(2.9f, Graph.FrameOf("Socket_R_box").Threshold, 0.01f);
            int before = Parcel.Traversal.TraversalCount;
            yield return Walk(ObjectPushRobot.PushStance(Motor, Parcel, Vector3.forward));
            yield return Drive(Vector3.forward, 2.5f);
            Assert.AreEqual(before, Parcel.Traversal.TraversalCount);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId);
            Assert.That(Parcel.transform.position.z, Is.InRange(15.4f, 15.51f), "high wall has no ground-level box exit");
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator UnconnectedFloorHoldsBox_ConnectDropsIt_HighExitRequiresRestore()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Align();
            yield return Turn(+1, SafeR);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_R_box").Class);
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_R_box"));
            yield return WaitSeconds(1f);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId);
            Assert.IsTrue(Parcel.IsGrounded);
            // The parcel covers the sealed hatch's centre; aim at its exposed near corner.
            DoorFrame hatch = Graph.FrameOf("Socket_R_box");
            yield return Link("Socket_R_box", "Socket_P_in", hatch.Center + (hatch.Right - hatch.Up) * 0.85f);
            yield return Land(Parcel, "Room_P", new Vector3(24f, 0.505f, 12f));
            yield return Power("Plate_P");
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_R_box"));
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_P_in"));
            yield return CannotCross("Socket_R_box");
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_R_exit").Class);
            yield return CannotCross("Socket_R_exit", true);
            yield return Finish();
            Assert.AreEqual(0, Puzzle.ResetCount);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_FromPA_R_P_RestoresForeignBoxesPosePowerAndDiscovery()
        {
            yield return LoadRobot();
            yield return Send(Intro, "Socket_A_box");
            yield return Land(Intro, "Room_PA", new Vector3(12f, 0.505f, -0.6f));
            yield return ResetInitial();
            yield return EnterR();
            yield return ResetInitial();
            yield return EnterR();
            yield return Deliver();
            Input.enabled = true;
            Press(m_Keyboard.wKey);
            yield return null;
            GamePause.Pause();
            yield return WaitSeconds(0.15f);
            Assert.AreEqual(Vector2.zero, Motor.MoveInput, "pause clears old movement intent");
            Release(m_Keyboard.wKey);
            yield return null;
            GamePause.Resume();
            Input.enabled = false;
            yield return ResetInitial();
            Assert.IsTrue(G.Socket("Socket_P_in").IsDiscovered, "author-registered P survives every Reset");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OccupiedPAExit_RefusesThenRetriesAfterOneSecond()
        {
            yield return LoadRobot();
            Vector3 original = Parcel.transform.position;
            Parcel.EnterStasis();
            DoorTraversalSolver.GetExitBox(Graph.FrameOf("Socket_PA_in"), out Vector3 blocked, out _, out _);
            Parcel.transform.position = blocked;
            Physics.SyncTransforms();
            try
            {
                yield return Send(Intro, "Socket_A_box", ObjectPushRobot.Outcome.Refused);
                Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, Intro.Traversal.LastRejection);
                Assert.AreEqual("Room_A", Intro.Room.RoomId);
                float refused = Time.time;
                Parcel.transform.position = original;
                Parcel.ExitStasis();
                Physics.SyncTransforms();
                yield return Drive(Vector3.forward, 0.5f);
                Assert.AreEqual("Room_A", Intro.Room.RoomId, "no early retry");
                yield return Send(Intro, "Socket_A_box");
                Assert.GreaterOrEqual(Time.time - refused, 1f - 0.01f);
                yield return Land(Intro, "Room_PA", new Vector3(12f, 0.505f, -0.6f));
                yield return Power("Plate_A");
            }
            finally { if (Parcel.InStasis) { Parcel.transform.position = original; Parcel.ExitStasis(); } }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OccupiedRMarkAndPExit_BlockPushAndFall_ThenRecover()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Walk(new Vector3(8.95f, 0f, 10.5f));
            yield return PushTo(Parcel, Vector3.right, new Vector3(12f, 0.505f, 12.8f));
            Vector3 parked = Intro.transform.position;
            PlaceBox(Intro, new Vector3(12f, 0.505f, 11.4f));
            yield return Walk(new Vector3(10.8f, 0f, 14.3f));
            yield return Walk(new Vector3(12f, 0f, 14.3f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Parcel, Vector3.back));
            yield return Drive(Vector3.back, 1.5f);
            Assert.Greater(Parcel.transform.position.z, 12.35f, "occupied R_mark stops alignment");
            PlaceBox(Intro, parked);
            yield return PushTo(Parcel, Vector3.back, new Vector3(12f, 0.505f, 12f));
            yield return Walk(new Vector3(13.5f, 0f, 13.1f));
            yield return Walk(SafeR);
            yield return Link("Socket_R_box", "Socket_P_in");
            Intro.EnterStasis();
            DoorTraversalSolver.GetExitBox(Graph.FrameOf("Socket_P_in"), out Vector3 blocked, out _, out _);
            Intro.transform.position = blocked;
            Physics.SyncTransforms();
            yield return Turn(+1, SafeR);
            yield return WaitUntil(() => Parcel.Traversal.LastRejection == ObjectTraversalRejection.ExitBlocked, 5f);
            Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, Parcel.Traversal.LastRejection);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId);
            Assert.IsTrue(Parcel.Traversal.IsHeld("Socket_R_box"));
            Assert.IsFalse(G.IsPowered("Socket_R_exit"));
            Intro.transform.position = parked;
            Intro.ExitStasis();
            Physics.SyncTransforms();
            yield return Land(Parcel, "Room_P", new Vector3(24f, 0.505f, 12f));
            yield return Power("Plate_P");
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Alternative_TurnBeforeSouthPush_ReportsActualTrayOffset()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Link("Socket_R_box", "Socket_P_in");
            yield return Turn(+1, SafeR);
            yield return Walk(new Vector3(8.95f, 0f, 10.5f));
            yield return PushTo(Parcel, Vector3.right, new Vector3(12f, 0.505f, 12.8f));
            yield return Walk(new Vector3(10.8f, 0f, 14.3f));
            yield return Walk(new Vector3(12f, 0f, 14.3f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Parcel, Vector3.back));
            FaceToward(Motor.FeetPosition + Vector3.back);
            try
            {
                Motor.MoveInput = Vector2.up;
                yield return WaitUntil(() => Parcel.Room?.RoomId == "Room_P", 8f);
            }
            finally { Motor.ClearInput(); }
            yield return Land(Parcel, "Room_P", new Vector3(24f, 0.505f, 12f), 0.65f);
            yield return Power("Plate_P", true, 2f);
            Vector3 offset = Parcel.transform.position - new Vector3(24f, 0.505f, 12f);
            float innerHalf = LevelLayout.FromJson(Graph.LevelJson.text).rooms.Single(r => r.roomId == "Room_P")
                .fixtures.Single(f => f.id == "Tray_P").inner * 0.5f;
            Assert.Greater(Mathf.Abs(offset.z), 0.3f, "exercise the continuous off-centre fall, without spot snapping");
            Assert.AreEqual(0.505f, Parcel.transform.position.y, 0.01f, "box rests on the floor inside the tray, not its 0.02 m rim");
            Assert.LessOrEqual(Mathf.Abs(offset.x) + Parcel.Size * 0.5f, innerHalf + 0.01f, "whole box inside the actual tray inner");
            Assert.LessOrEqual(Mathf.Abs(offset.z) + Parcel.Size * 0.5f, innerHalf + 0.01f,
                "turn-before-push is unverified if the box rests on the tray rim; actual " + Parcel.transform.position);
            yield return ResetInitial();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2F2PlayTests : LevelC2FPlayTests
    {
        protected override string SceneName => LevelC2F2Autoplay.Id;
        static readonly Vector3 SafeR = new Vector3(1.5f, 0f, 22.5f);
        static readonly Vector3 SafeL = new Vector3(25f, 0f, 9.25f);

        IEnumerator IntroAndE()
        {
            yield return Walk(new Vector3(1f, 0f, -1.5f));
            yield return Send(Intro, "Socket_I_E");
            yield return Land(Intro, "Room_I", new Vector3(-3.49f, 0.525f, 0f));
            yield return Power("Plate_I");
            yield return Cross("Socket_I_next", "Room_E", new Vector3(1.5f, 0f, 10.5f));
        }

        IEnumerator EnterR()
        {
            yield return IntroAndE();
            yield return Cross("Socket_E_R", "Room_R", SafeR);
        }

        IEnumerator AlignR()
        {
            yield return Walk(new Vector3(3.15f, 0f, 22.5f));
            yield return PushTo(Parcel, Vector3.left, new Vector3(0f, 0.505f, 24f));
        }

        IEnumerator RToS()
        {
            yield return Turn(-1, SafeR);
            Assert.AreEqual(DoorClass.LowWall, Graph.FrameOf("Socket_R_in").Class);
            yield return Cross("Socket_R_in", "Room_E", new Vector3(1.5f, 0f, 10.5f));
            yield return Cross("Socket_E_V", "Room_V", new Vector3(13.5f, 0f, 10.5f));
            yield return Cross("Socket_V_S", "Room_S", new Vector3(13.5f, 0f, 22f));
        }

        IEnumerator EnterS()
        {
            yield return EnterR();
            yield return AlignR();
            yield return Turn(+1, SafeR);
            yield return Land(Parcel, "Room_S", new Vector3(12f, 0.505f, 25.5f));
            Assert.AreEqual("Room_R", RoomName, "BOX floor hatch moves only the parcel");
            Assert.IsTrue(Parcel.Traversal.IsArmed("Socket_S_recv"), "ceiling arrival rearms after falling");
            yield return RToS();
        }

        IEnumerator AlignS()
        {
            yield return Walk(new Vector3(14f, 0f, 26.6f));
            yield return PushTo(Parcel, Vector3.back, new Vector3(12f, 0.505f, 24f));
        }

        IEnumerator SToL()
        {
            yield return Walk(new Vector3(10.5f, 0f, 25.5f));
            yield return Send(Parcel, "Socket_S_box");
            yield return Land(Parcel, "Room_L", new Vector3(26f, 0.505f, 10.2f));
            Assert.IsTrue(Parcel.Traversal.IsArmed("Socket_L_recv"));
            yield return Power("Plate_L", false);
            Vector3 parked = Parcel.transform.position;
            yield return Cross("Socket_S_man", "Room_V", new Vector3(13.5f, 0f, 10.5f));
            yield return Cross("Socket_V_L", "Room_L", SafeL);
            Assert.LessOrEqual(Vector3.Distance(parked, Parcel.transform.position), 0.06f,
                "MAN arrival leaves the parcel's landing unchanged, actual " + Parcel.transform.position);
            Assert.Less(Motor.FeetPosition.z, 9.5f, "MAN arrival leaves the northward ceiling drop clear");
        }

        IEnumerator EnterL()
        {
            yield return EnterS();
            yield return AlignS();
            yield return SToL();
        }

        IEnumerator EmptyL()
        {
            yield return IntroAndE();
            yield return Cross("Socket_E_V", "Room_V", new Vector3(13.5f, 0f, 10.5f));
            yield return Cross("Socket_V_L", "Room_L", SafeL);
        }

        IEnumerator AlignL()
        {
            yield return Walk(new Vector3(26f, 0f, 8.8f));
            yield return PushTo(Parcel, Vector3.forward, new Vector3(26f, 0.505f, 12f));
        }

        IEnumerator LoopL()
        {
            yield return Link("Socket_L_E", "Socket_L_W");
            yield return AlignL();
            yield return Walk(new Vector3(25f, 0f, 10.5f));
            yield return Send(Parcel, "Socket_L_E");
            yield return Land(Parcel, "Room_L", new Vector3(20.51f, 0.525f, 12f));
            yield return Power("Plate_L", true, 2f);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_ThreeStations_ExitBoxLandingsAndGoalComplete()
        { yield return LoadRobot(); yield return MainRun(); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Intro_ShallowTraySustainsPower_LoopDisarmsOnlyThisBox_PlayerCannotFollow()
        {
            yield return LoadRobot();
            yield return Walk(new Vector3(1f, 0f, -1.5f));
            yield return Send(Intro, "Socket_I_E");
            yield return Land(Intro, "Room_I", new Vector3(-3.49f, 0.525f, 0f));
            yield return Power("Plate_I", true, 2f);
            int count = Intro.Traversal.TraversalCount;
            Assert.IsFalse(Intro.Traversal.IsArmed("Socket_I_W"));
            Assert.IsTrue(Parcel.Traversal.IsArmed("Socket_I_W"));
            yield return CannotCross("Socket_I_E");
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_I_E"));
            yield return Walk(new Vector3(1.5f, 0f, -2f));
            yield return Walk(new Vector3(-1.5f, 0f, -2f));
            yield return Walk(new Vector3(-2f, 0f, -1.5f));
            yield return CannotCross("Socket_I_W");
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_I_W"));
            Assert.AreEqual(count, Intro.Traversal.TraversalCount, "no repeated self-loop while on the tray");
            Assert.IsFalse(Intro.Traversal.IsArmed("Socket_I_W"));
            yield return Walk(new Vector3(-2f, 0f, -1.5f));
            yield return Walk(new Vector3(-3.49f, 0f, -1.5f));
            yield return PushTo(Intro, Vector3.forward, new Vector3(-3.49f, 0.505f, 2.2f));
            Assert.Greater(DoorTraversalSolver.DistanceToOpening(Graph.FrameOf("Socket_I_W"), Intro.transform.position,
                Intro.transform.position) - Intro.Size / 2f, ObjectTraversal.RearmMargin);
            Assert.IsTrue(Intro.Traversal.IsArmed("Socket_I_W"), "real lateral push beyond 0.5 m rearms the target");
            Assert.AreEqual(count, Intro.Traversal.TraversalCount);
            yield return Power("Plate_I", false);
            yield return ResetInitial();
        }

        // No fatal routes are documented. Wrong turns, early connections and type errors remain recoverable.
        [UnityTest, Timeout(900000)]
        public IEnumerator WrongRAlignment_AndBoxOnlyFollowing_BlockedThenServiceRouteRecovers()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Turn(+1, SafeR);
            yield return WaitSeconds(1f);
            Assert.AreEqual("Room_R", Parcel.Room.RoomId);
            Assert.AreEqual(2f, Parcel.transform.position.x, 0.02f, "off-axis turn does not move the parcel");
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_R_in").Class);
            yield return Turn(-1, SafeR);
            yield return AlignR();
            yield return Turn(+1, SafeR);
            yield return Land(Parcel, "Room_S", new Vector3(12f, 0.505f, 25.5f));
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_R_drop"));
            yield return CannotCross("Socket_R_drop");
            Assert.AreEqual("Room_R", RoomName);
            yield return RToS();
            yield return AlignS();
            yield return Walk(new Vector3(10.5f, 0f, 25.5f));
            yield return Send(Parcel, "Socket_S_box");
            yield return Land(Parcel, "Room_L", new Vector3(26f, 0.505f, 10.2f));
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_S_box"));
            yield return CannotCross("Socket_S_box");
            Assert.AreEqual("Socket_S_box", Traversal.LastPassRefused);
            yield return Cross("Socket_S_man", "Room_V", new Vector3(13.5f, 0f, 10.5f));
            yield return Cross("Socket_V_L", "Room_L", SafeL);
            yield return SeeX(new Vector3(25.5f, 0f, 8.7f));
            yield return LoopL();
            yield return Link("Socket_L_E", "Socket_X_in");
            yield return Cross("Socket_L_E", "Room_X", new Vector3(25.5f, 0f, 22.5f));
            Input.enabled = true;
            yield return WalkOntoGoal();
            Assert.AreEqual(0, Puzzle.ResetCount);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OrdinaryPushEdges_R2m_S1p5m_L1p8m_WorkBothDirections()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return AlignR();
            yield return Walk(new Vector3(1.5f, 0f, 22.5f));
            yield return Walk(new Vector3(-1.05f, 0f, 22.5f));
            yield return PushTo(Parcel, Vector3.right, new Vector3(2f, 0.505f, 24f));
            yield return Walk(new Vector3(0.9f, 0f, 22.5f));
            yield return Walk(new Vector3(3.15f, 0f, 22.5f));
            yield return AlignR();
            yield return Turn(+1, SafeR);
            yield return Land(Parcel, "Room_S", new Vector3(12f, 0.505f, 25.5f));
            yield return RToS();
            yield return AlignS();
            yield return Walk(new Vector3(14f, 0f, 25.5f));
            yield return Walk(new Vector3(14f, 0f, 22.95f));
            yield return PushTo(Parcel, Vector3.forward, new Vector3(12f, 0.505f, 25.5f));
            yield return Walk(new Vector3(14f, 0f, 24.4f));
            yield return Walk(new Vector3(14f, 0f, 26.6f));
            yield return AlignS();
            yield return SToL();
            yield return AlignL();
            yield return Walk(new Vector3(25f, 0f, 10.5f));
            yield return Walk(new Vector3(25f, 0f, 13.1f));
            yield return PushTo(Parcel, Vector3.back, new Vector3(26f, 0.505f, 10.2f));
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerOnlyServiceDoors_AllFourEndsPhysicallyRefuseBox()
        {
            yield return LoadRobot();
            foreach (string socket in new[] { "Socket_S_man", "Socket_V_S", "Socket_V_L", "Socket_L_man" })
            {
                DoorFrame frame = Graph.FrameOf(socket);
                Vector3 center = frame.InnerCenter - frame.Normal * 1.4f;
                center.y = frame.FloorPoint.y + 0.505f;
                PlaceBox(Parcel, center);
                Vector3 stance = ObjectPushRobot.PushStance(Motor, Parcel, frame.Normal);
                stance.y = frame.FloorPoint.y;
                yield return PlacePlayer(stance);
                yield return WaitUntil(() => Parcel.IsGrounded, 2f);
                Assert.AreEqual(PassBlock.TypeBlocked, Parcel.Traversal.PassBlockAt(socket));
                yield return Send(Parcel, socket, ObjectPushRobot.Outcome.Refused);
                Assert.AreEqual(ObjectTraversalRejection.TypeBlocked, Parcel.Traversal.LastRejection);
                Assert.AreEqual(Graph.RoomOf(socket).RoomId, Parcel.Room.RoomId);
                Assert.Less(Vector3.Dot(Parcel.transform.position - frame.InnerCenter, frame.Normal), -0.48f);
            }
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FullDepthRidges_IAndL_BlockBoxAtCentreAndBothEnds_PlayerStepsBothWays()
        {
            yield return LoadRobot();
            foreach (Vector3 origin in new[] { Vector3.zero, new Vector3(24f, 0f, 12f) })
            {
                MovableBody box = origin == Vector3.zero ? Intro : Parcel;
                foreach (float z in new[] { 0f, -3.35f, 3.35f })
                foreach (float side in new[] { -1f, 1f })
                {
                    PlaceBox(box, origin + new Vector3(side * 1.5f, 0.505f, z));
                    yield return PlacePlayer(origin + new Vector3(side * 2.55f, 0f, z));
                    yield return Drive(Vector3.left * side, 2f);
                    float x = side * (box.transform.position.x - origin.x);
                    Assert.That(x, Is.InRange(0.62f, 0.72f), "0.25 m full-depth ridge stops one-metre box at both ends");
                    Assert.AreEqual(0.505f, box.transform.position.y, 0.025f, "continuous force never lifts box onto ridge");
                    Assert.IsTrue(box.IsGrounded);
                    Assert.AreEqual(z + origin.z, box.transform.position.z, 0.02f);
                }
                yield return PlacePlayer(origin + new Vector3(1.5f, 0f, -2f));
                yield return Walk(origin + new Vector3(-1.5f, 0f, -2f));
                Assert.IsTrue(Motor.IsGrounded);
                Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f);
                yield return Walk(origin + new Vector3(1.5f, 0f, -2f));
                Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.05f, "step back without a jump");
                yield return ResetInitial();
            }
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator EarlyExitIsOffline_ReplaceBackToLoop_ShallowTrayAndPerBoxArming_SurviveReplacement()
        {
            yield return LoadRobot();
            yield return EnterL();
            Vector3 beforeEarlyExit = Parcel.transform.position;
            yield return SeeX(new Vector3(25.5f, 0f, 8.7f));
            yield return Link("Socket_L_E", "Socket_X_in");
            yield return Power("Plate_L", false);
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_L_E"));
            // Approach and leave the east door around the parcel's north-west side.
            yield return Walk(SafeL);
            yield return Walk(new Vector3(24.75f, 0f, 11.5f));
            yield return CannotCross("Socket_L_E");
            yield return Walk(new Vector3(24.75f, 0f, 12f));
            yield return Walk(SafeL);
            Assert.LessOrEqual(Vector3.Distance(beforeEarlyExit, Parcel.transform.position), 0.06f,
                "offline exit attempt leaves the parcel ready for the full 1.8 m alignment, actual " + Parcel.transform.position);
            yield return LoopL();
            Assert.IsFalse(Parcel.Traversal.IsArmed("Socket_L_W"));
            Assert.IsTrue(Intro.Traversal.IsArmed("Socket_L_W"));
            int count = Parcel.Traversal.TraversalCount;
            Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_L_W"));
            yield return Walk(new Vector3(25f, 0f, 9f));
            yield return Walk(new Vector3(22f, 0f, 9f));
            yield return CannotCross("Socket_L_W");
            Assert.AreEqual(count, Parcel.Traversal.TraversalCount, "west arrival does not bounce back through the loop");
            Assert.IsFalse(Parcel.Traversal.IsArmed("Socket_L_W"));
            yield return Walk(new Vector3(22f, 0f, 9f));
            yield return Walk(SafeL);
            Vector3 parked = Parcel.transform.position;
            yield return Link("Socket_L_E", "Socket_X_in");
            Assert.IsNull(G.PartnerOf("Socket_L_W"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_L_W"), "old BOX end cannot become the player's X exit");
            Assert.AreEqual(PassBlock.None, Graph.PlayerPassBlock("Socket_L_E"));
            yield return Power("Plate_L", true, 2f);
            Assert.Less(Vector3.Distance(parked, Parcel.transform.position), 0.01f);
            Assert.AreEqual("Room_L", Parcel.Room.RoomId);
            Assert.AreEqual(count, Parcel.Traversal.TraversalCount);
            yield return Cross("Socket_L_E", "Room_X", new Vector3(25.5f, 0f, 22.5f));
            Input.enabled = true;
            yield return WalkOntoGoal();
            Assert.AreEqual(0, Puzzle.ResetCount);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OffAxisEastPush_HitsFrameInsteadOfTeleporting_ResetRestores()
        {
            yield return LoadRobot();
            yield return EnterL();
            yield return Link("Socket_L_E", "Socket_L_W");
            Assert.IsFalse(ObjectTraversal.Fits(Graph.FrameOf("Socket_L_E"), Parcel.transform.position, Parcel.Size));
            yield return Walk(new Vector3(25f, 0f, 9f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Parcel, Vector3.right));
            int count = Parcel.Traversal.TraversalCount;
            yield return Drive(Vector3.right, 2f);
            Assert.AreEqual(count, Parcel.Traversal.TraversalCount);
            Assert.AreEqual("Room_L", Parcel.Room.RoomId);
            Assert.AreEqual(10.2f, Parcel.transform.position.z, 0.12f);
            Assert.That(Parcel.transform.position.x, Is.InRange(27.4f, 27.51f), "off-axis box meets the east wall / frame");
            yield return Power("Plate_L", false);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OffCentreLoop_WithinFitAllowance_LandsOnShallowTrayAndSustainsPower()
        {
            yield return LoadRobot();
            yield return EnterL();
            yield return Link("Socket_L_E", "Socket_L_W");
            yield return Walk(new Vector3(26f, 0f, 8.8f));
            yield return PushTo(Parcel, Vector3.forward, new Vector3(26f, 0.505f, 12.45f));
            Assert.IsTrue(ObjectTraversal.Fits(Graph.FrameOf("Socket_L_E"), Parcel.transform.position, Parcel.Size));
            yield return Walk(new Vector3(25f, 0f, 10.5f));
            yield return Send(Parcel, "Socket_L_E");
            yield return Land(Parcel, "Room_L", new Vector3(20.51f, 0.525f, 12.45f));
            yield return Power("Plate_L", true, 2f);
            Assert.IsFalse(Parcel.Traversal.IsArmed("Socket_L_W"));
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator NorthWindow_ClaimAndEastEyes_DiscoveryMustBeRepeatedAfterReset()
        {
            yield return LoadRobot();
            yield return EmptyL();
            foreach (string s in new[] { "Socket_L_E", "Socket_L_W", "Socket_X_in" }) Assert.IsTrue(Graph.IsMembraneSolid(s));
            yield return Walk(new Vector3(25f, 0f, 8.36f));
            yield return SeeX(new Vector3(20.36f, 0f, 8.36f));
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_in").IsDiscovered);
            yield return EmptyL();
            yield return SeeX(new Vector3(25.5f, 0f, 8.7f));
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_WithParcelInRAndS_RestoresTwoBoxesAndRotation()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Turn(+1, SafeR); // off-axis box stays in R while the shell changes
            Assert.AreEqual("Room_R", Parcel.Room.RoomId);
            yield return ResetInitial();
            yield return EnterS();
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_WithParcelInL_BeforeLoopAndAfterLoop_RestoresFixedIntroAndRedDoors()
        {
            yield return LoadRobot();
            yield return EnterL();
            yield return ResetInitial();
            yield return EnterL();
            yield return LoopL();
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Reset_AfterExitReplacement_ReturnsWestPlateBoxToR_AndForgetsX()
        {
            yield return LoadRobot();
            yield return EnterL();
            yield return SeeX(new Vector3(25.5f, 0f, 8.7f));
            yield return LoopL();
            yield return Link("Socket_L_E", "Socket_X_in");
            yield return ResetInitial();
            Assert.IsFalse(G.Socket("Socket_X_in").IsDiscovered);
            Assert.IsFalse(G.IsPowered("Socket_X_in"));
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator PlayerOnlyPlatePower_CannotRaceAcrossIOrLToOfflineExit()
        {
            yield return LoadRobot();
            foreach (var entry in new[]
            {
                (origin: Vector3.zero, plate: "Plate_I", exit: "Socket_I_next"),
                (origin: new Vector3(24f, 0f, 12f), plate: "Plate_L", exit: "Socket_L_E")
            })
            {
                if (entry.plate == "Plate_L")
                {
                    yield return PlacePlayer(SafeL);
                    yield return SeeX(new Vector3(25.5f, 0f, 8.7f));
                    yield return Link("Socket_L_E", "Socket_X_in");
                }
                yield return PlacePlayer(entry.origin + new Vector3(-3.49f, 0.02f, 0f));
                yield return Power(entry.plate);
                yield return Walk(entry.origin + new Vector3(-2f, 0f, -1.5f));
                yield return Power(entry.plate, false);
                yield return Walk(entry.origin + new Vector3(1.5f, 0f, -1.5f));
                if (entry.plate == "Plate_I")
                {
                    yield return Walk(new Vector3(3f, 0f, -1.5f));
                    yield return Walk(new Vector3(3f, 0f, 2f));
                }
                yield return CannotCross(entry.exit);
            }
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Alternative_RTurnBeforeWestPush_RecordsOffCentreFallWithoutSnapping()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Turn(+1, SafeR);
            yield return Walk(new Vector3(3.15f, 0f, 22.5f));
            yield return Walk(ObjectPushRobot.PushStance(Motor, Parcel, Vector3.left));
            FaceToward(Motor.FeetPosition + Vector3.left);
            Vector3? arrival = null;
            void Observe(MovableBody box, string source, string target)
            { if (box == Parcel && source == "Socket_R_drop") arrival = box.transform.position; }
            ObjectTraversal.Traversed += Observe;
            try
            {
                Motor.MoveInput = Vector2.up;
                yield return WaitUntil(() => Parcel.Room?.RoomId == "Room_S", 8f);
            }
            finally { Motor.ClearInput(); ObjectTraversal.Traversed -= Observe; }
            Assert.IsTrue(arrival.HasValue);
            yield return Land(Parcel, "Room_S", new Vector3(12f, 0.505f, 25.5f), 0.65f);
            Assert.Greater(Mathf.Abs(arrival.Value.x - 12f), 0.3f, "continuous push falls at the first fully fitting position");
            Assert.AreEqual(arrival.Value.x, Parcel.transform.position.x, 0.02f, "fall has no spot snapping");
            Assert.AreEqual("Room_R", RoomName);
            yield return ResetInitial();
        }
    }
}
