using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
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
    /// <summary>Shared B1/B2 routes. Every fatal route uses the real motor, box and verb controllers.</summary>
    public abstract class LevelC2BPlayTests : LevelRobotFixture
    {
        protected bool TwoTurns => SceneName == LevelC2B2Autoplay.Id;
        protected static MovableBody Box => MovableBody.All.Single(b => b.Id == "Box_R");
        protected static RoomShell R => Graph.RoomOf("Socket_R_01");
        protected static PressurePlate Plate => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_P");
        protected static SocketGazeDiscovery Gaze => Object.FindAnyObjectByType<SocketGazeDiscovery>();
        protected static Vector3 Store => new Vector3(-2f, 0.5f, 0f);
        LevelLayout m_Layout;
        readonly Dictionary<string, bool> m_InitialDiscovery = new Dictionary<string, bool>();

        protected IEnumerator LoadRobot()
        {
            m_InitialDiscovery.Clear();
            void Snapshot(Scene scene, LoadSceneMode mode)
            {
                if (scene.name != SceneName) return;
                foreach (DoorSocketInfo socket in G.Sockets) m_InitialDiscovery.Add(socket.SocketId, socket.IsDiscovered);
            }
            SceneManager.sceneLoaded += Snapshot;
            try { yield return LoadAndSettle(); }
            finally { SceneManager.sceneLoaded -= Snapshot; }
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.ClearInput();
            m_Layout = LevelLayout.FromJson(Graph.LevelJson.text); // invokes the actual LevelLayout.Validate
            Assert.DoesNotThrow(() => m_Layout.Validate());
            Assert.AreEqual(SceneName, m_Layout.levelId);
            Assert.IsTrue(Graph.ObjectTraversalEnabled && Box.Traversal.Enabled);
            Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
            Assert.AreEqual("Room_R", Box.Room.RoomId);
            Assert.AreEqual(G.Sockets.Count(), m_InitialDiscovery.Count);
            Assert.IsFalse(Plate.IsPressed || G.IsPowered("Socket_X_01"));
        }

        protected static Vector3 Floor(Vector3 point, string socket = "Socket_R_01")
            => C2BAutoplay.OnFloor(Graph.FrameOf(socket), point);

        protected IEnumerator Walk(Vector3 feet, float tolerance = 0.05f)
        {
            Camera.SetPitch(0f);
            yield return ObjectPushRobot.WalkTo(Motor, Camera, feet, tolerance, Time.time + 12f);
            Motor.ClearInput();
            Assert.Less(Vector3.ProjectOnPlane(feet - Motor.FeetPosition, Motor.Up).magnitude, tolerance + 0.12f,
                $"walk to {feet}; actual feet={Motor.FeetPosition}, velocity={Motor.Velocity}");
        }

        protected IEnumerator SeeFrom(Vector3 feet, string socket)
        {
            yield return Walk(feet, 0.035f);
            Assert.IsTrue(Motor.IsGrounded, "CLAIM witness stands on real floor");
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.04f);
            for (int attempt = 0; attempt < 3 && !G.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = C3TAutoplay.GazePoint(Gaze, Graph.FrameOf(socket), Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, $"standing CLAIM {socket}: eye={Camera.transform.position}");
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " discovered by gaze through glass");
            Camera.SetPitch(0f);
        }

        protected IEnumerator SeeX()
        {
            yield return SeeFrom(new Vector3(4.86f, 0f, -12.14f), "Socket_X_01");
        }

        IEnumerator CaptureWarehouse(string name, Vector3 target)
        {
            yield return AimAt(target);
            yield return WaitSeconds(0.15f);
            if (SystemInfo.graphicsDeviceType != UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                string path = Path.Combine(Application.temporaryCachePath, SceneName + "-" + name + ".png");
                ScreenCapture.CaptureScreenshot(path);
                Debug.Log("[C2B robot] warehouse screenshot: " + path);
                yield return WaitSeconds(0.2f);
            }
            Camera.SetPitch(0f);
        }

        protected IEnumerator Cross(string socket, string room)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            string target = G.PartnerOf(socket);
            float speed = Graph.FrameOf(target).Class == DoorClass.HighWall ? 0.25f : 1f;
            int count = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            if (frame.Category == DoorCategory.Wall)
                yield return Walk(C2BAutoplay.OnFloor(frame, frame.Center - frame.Normal * 1.8f));
            float end = RobotTime + 10f;
            try
            {
                while (Traversal.TraversalCount == count && RobotTime < end)
                {
                    if (Traversal.IsTransitioning) Motor.ClearInput();
                    else if (frame.Category == DoorCategory.Floor)
                    {
                        Vector3 to = Vector3.ProjectOnPlane(frame.Center - Motor.FeetPosition, Motor.Up);
                        FaceToward(frame.Center);
                        // Slow approach: air steering does not brake horizontal momentum after the fall.
                        Motor.MoveInput = to.magnitude < 0.04f ? Vector2.zero : Vector2.up * Mathf.Clamp(to.magnitude, 0.2f, 0.4f);
                    }
                    else
                    {
                        FaceToward(frame.Center + frame.Normal * 2f);
                        Motor.MoveInput = Vector2.up * speed;
                    }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitUntil(() => Traversal.TraversalCount == count + 1 && !Traversal.IsTransitioning && RoomName == room, 4f);
            Assert.AreEqual(count + 1, Traversal.TraversalCount, $"{socket} -> {room}; actual feet={Motor.FeetPosition}");
            Assert.AreEqual(room, RoomName);
            DoorFrame exit = Graph.FrameOf(target);
            if (exit.Category == DoorCategory.Wall)
            {
                if (exit.Class == DoorClass.HighWall)
                {
                    float landing = RobotTime + 5f;
                    try
                    {
                        while ((!Motor.IsGrounded || Vector3.Dot(Motor.FeetPosition - exit.FloorPoint, -exit.Gravity) > 0.05f)
                            && RobotTime < landing)
                        {
                            FaceToward(Motor.FeetPosition - exit.Normal);
                            Motor.MoveInput = Vector2.up * 0.25f;
                            yield return null;
                        }
                    }
                    finally { Motor.ClearInput(); }
                    yield return WaitUntil(() => Motor.HorizontalSpeed < 0.05f, 1f);
                    Assert.AreEqual(room, RoomName, "slow sill step-off must not fall into R's central hatch");
                    Assert.AreEqual(0.01f, Vector3.Dot(Motor.FeetPosition - exit.FloorPoint, -exit.Gravity), 0.05f);
                }
                float inward = exit.Class == DoorClass.HighWall ? 1.8f : 0.65f;
                yield return Walk(C2BAutoplay.OnFloor(exit, exit.Center - exit.Normal * inward));
            }
            yield return WaitUntil(() => Motor.IsGrounded && Motor.HorizontalSpeed < 0.05f, 4f);
            Assert.IsTrue(Motor.IsGrounded, $"landed in {room}: feet={Motor.FeetPosition}");
            Assert.Less(Motor.HorizontalSpeed, 0.05f);
            if (exit.Category == DoorCategory.Wall)
                Assert.AreEqual(0.01f, Vector3.Dot(Motor.FeetPosition - exit.FloorPoint, -exit.Gravity), 0.05f,
                    "walk off the arrival sill before treating the player as on the room floor");
        }

        protected IEnumerator Work()
        {
            // Also works after R_04's high arrival: first south, then west, clear of store and aim.
            yield return Walk(Floor(new Vector3(Motor.FeetPosition.x, 0f, C2BAutoplay.Work.z)));
            yield return Walk(Floor(C2BAutoplay.Work));
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(RotationRejection.None,
                RoomRotationTransaction.Check(R, RotationAxis.X, +1, new[] { Rotation.PlayerOccupant() }),
                $"R_work must clear doorway, hatch and safety band; feet={Motor.FeetPosition}, box={Box.transform.position}");
        }

        protected IEnumerator EnterR(bool discoverX = false)
        {
            if (discoverX) yield return SeeX();
            yield return Cross("Socket_E_01", "Room_R");
            Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f, "entering R must not push store");
            yield return Walk(Floor(new Vector3(-3.15f, 0f, Motor.FeetPosition.z)));
            yield return Work();
        }

        protected IEnumerator AimBox(bool fallsIntoD = false)
        {
            yield return Walk(Floor(new Vector3(-3.1f, 0f, C2BAutoplay.Work.z)));
            yield return Walk(Floor(ObjectPushRobot.PushStance(Motor, Box, Vector3.right)), 0.035f);
            Vector3 start = Box.transform.position;
            int count = Box.Traversal.TraversalCount;
            bool pushed = false;
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + Vector3.right);
            float end = RobotTime + 12f;
            try
            {
                while (Box.Traversal.TraversalCount == count && Box.transform.position.x < -0.065f && RobotTime < end)
                {
                    Motor.MoveInput = Vector2.up;
                    pushed |= Box.IsBeingPushed;
                    Assert.AreEqual(start.z, Box.transform.position.z, 0.02f, "store -> aim is a world-X push");
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            Vector3 released = Box.transform.position;
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(pushed, "motor's collision hook pushed Box_R");
            if (!fallsIntoD)
            {
                Assert.LessOrEqual(Vector3.Distance(released, Box.transform.position), 0.07f, "release drift <= 0.07 m");
                Assert.Less(Vector3.Distance(new Vector3(0f, 0.5f, 0f), Box.transform.position), 0.12f);
                Assert.IsTrue(Box.IsGrounded, "check stable grounding after the push, not at a lip-crossing frame");
                Assert.AreEqual(count, Box.Traversal.TraversalCount);
            }
            else
            {
                yield return WaitUntil(() => Box.Room.RoomId == "Room_D", 5f);
                Assert.AreEqual("Room_D", Box.Room.RoomId, "push into pose11's floor hatch loses the box");
            }
            yield return Work();
        }

        protected IEnumerator Turn(int direction)
        {
            Vector3 before = Box.transform.position;
            string room = Box.Room.RoomId;
            int boxes = Box.Traversal.TraversalCount, rotations = Rotation.CompletedRotations;
            bool committed = false;
            int countAtCommit = -1;
            Vector3 positionAtCommit = default;
            void OnCommit(RoomShell shell)
            {
                if (shell != R) return;
                committed = true;
                countAtCommit = Box.Traversal.TraversalCount;
                positionAtCommit = Box.transform.position;
            }
            Rotation.RotationCompleted += OnCommit;
            try
            {
                bool accepted = Rotation.RotateNow(direction);
                if (!accepted && Rotation.LastRejection == RotationRejection.ObjectBlocked)
                {
                    // The same counter-rotation query as the transaction, for actionable failure logs only.
                    Quaternion inverse = Quaternion.Inverse(RoomRotationMath.QuarterTurn(RotationAxis.X, direction));
                    Vector3 center = R.PivotWorld + inverse * (Box.transform.position - R.PivotWorld);
                    var blockers = Physics.OverlapBox(center, Vector3.one * (Box.Size / 2f - RoomRotationTransaction.OverlapTolerance),
                        inverse * Box.transform.rotation, ~0, QueryTriggerInteraction.Ignore).Where(c => R.OwnsCollider(c));
                    Debug.Log($"[C2B robot] ObjectBlocked box={Box.transform.position} targetPose={R.Pose.Turn(RotationAxis.X, direction).Index} "
                        + "colliders=" + string.Join(", ", blockers.Select(c => c.name)));
                }
                Assert.IsTrue(accepted,
                    $"X{direction}: {Rotation.LastRejection}; box={Box.transform.position}; feet={Motor.FeetPosition}");
                float end = RobotTime + 5f;
                while (Rotation.Mode != RotateMode.Idle && RobotTime < end)
                {
                    if (R.ActiveTransaction != null && R.ActiveTransaction.IsOpen)
                    {
                        Assert.Less(Vector3.Distance(before, Box.transform.position), 0.01f, "shell turns around world-stationary box");
                        Assert.AreEqual(boxes, Box.Traversal.TraversalCount, "no object crossing before rotation commit");
                        if (room == "Room_R") Assert.IsTrue(Box.InStasis);
                    }
                    if (room == "Room_P") AssertPower(true);
                    yield return null;
                }
            }
            finally { Rotation.RotationCompleted -= OnCommit; }
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.IsTrue(committed, "controller emitted committed rotation");
            Assert.AreEqual(rotations + 1, Rotation.CompletedRotations);
            Assert.AreEqual(boxes, countAtCommit, "commit event itself cannot traverse the box");
            Assert.Less(Vector3.Distance(before, positionAtCommit), 0.01f, "commit preserves box world pose");
            yield return WaitUntil(() => Motor.IsGrounded, 2f);
            Assert.IsTrue(Motor.IsGrounded);
        }

        protected void AssertPower(bool powered)
        {
            Assert.AreEqual(powered, Plate.IsPressed, "Plate_P");
            Assert.AreEqual(powered, G.IsPowered("Socket_X_01"), "X_01");
            if (!TwoTurns) Assert.AreEqual(powered, G.IsPowered("Socket_E_02"), "E_02");
        }

        protected IEnumerator LandBox(string room)
        {
            yield return WaitUntil(() => Box.Room.RoomId == room && Box.IsGrounded, 6f);
            Assert.AreEqual(room, Box.Room.RoomId, $"box landing: {Box.transform.position}");
            Assert.IsTrue(Box.IsGrounded);
            Assert.AreEqual(0.5f, Box.transform.position.y, 0.04f);
            Assert.AreEqual(room == "Room_P" ? "Socket_R_02" : "Socket_R_03", Box.Traversal.LastSource);
            Assert.AreEqual(room == "Room_P" ? "Socket_P_01" : "Socket_D_01", Box.Traversal.LastTarget);
            if (room == "Room_P")
            {
                Assert.LessOrEqual(Mathf.Abs(Box.transform.position.x - 8.5f) + Box.Size / 2f, 0.81f, "whole box inside plate along X");
                Assert.LessOrEqual(Mathf.Abs(Box.transform.position.z) + Box.Size / 2f, 0.81f, "whole box inside plate along Z");
                yield return WaitUntil(() => Plate.IsPressed && G.IsPowered("Socket_X_01"), 3f);
            }
            yield return WaitSeconds(0.3f);
            AssertPower(room == "Room_P");
        }

        protected IEnumerator Deliver()
        {
            yield return AimBox();
            yield return Turn(+1);
            yield return LandBox("Room_P");
        }

        protected IEnumerator MakeConnect(string source, string target)
        {
            Assert.AreEqual(G.Socket(source).RoomId, RoomName);
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Connect.Enter());
            yield return null;
            Assert.AreEqual(source, Connect.AimedSocket);
            Connect.Confirm();
            Assert.IsTrue(Connect.SelectTarget(target), "target was really discovered");
            Connect.Confirm();
            Assert.AreEqual(ConnectMode.Idle, Connect.Mode);
            Assert.AreEqual(target, G.PartnerOf(source));
            Camera.SetPitch(0f);
        }

        protected IEnumerator Goal()
        {
            bool completed = false;
            var puzzle = Puzzle;
            void OnComplete(GoalZone goal) { completed = goal.Contains(Motor.FeetPosition + Motor.Up * 0.05f); }
            puzzle.Completed += OnComplete;
            try
            {
                yield return ObjectPushRobot.WalkTo(Motor, Camera, puzzle.Goals[0].transform.position, 0.3f, Time.time + 10f);
                yield return WaitUntil(() => puzzle.State != PuzzleState.Playing, 3f);
                Assert.IsTrue(completed, "real GoalZone emitted PuzzleComplete");
                Assert.AreEqual(1, puzzle.CompletionCount);
                Assert.IsTrue(puzzle.State == PuzzleState.Completing || puzzle.IsComplete);
            }
            finally { puzzle.Completed -= OnComplete; Motor.ClearInput(); }
        }

        protected IEnumerator FinishDelivered()
        {
            if (TwoTurns)
            {
                yield return Turn(-1);
                yield return MakeConnect("Socket_R_01", "Socket_X_01");
                yield return Cross("Socket_R_01", "Room_X");
            }
            else
            {
                yield return Cross("Socket_R_01", "Room_E");
                yield return Cross("Socket_E_02", "Room_X");
            }
            AssertPower(true);
            yield return Goal();
        }

        protected IEnumerator PushFor(Vector3 toward, float seconds, bool jump = false)
        {
            int count = Traversal.TraversalCount;
            Camera.SetPitch(0f);
            FaceToward(toward);
            float end = RobotTime + seconds, nextJump = RobotTime;
            try
            {
                while (RobotTime < end)
                {
                    Motor.MoveInput = Vector2.up;
                    if (jump && Motor.IsGrounded && RobotTime >= nextJump)
                    { Motor.RequestJump(); nextJump = RobotTime + 0.85f; }
                    yield return null;
                }
            }
            finally { Motor.ClearInput(); }
            yield return WaitSeconds(0.4f);
            Assert.AreEqual(count, Traversal.TraversalCount, "blocked push cannot cross a door");
        }

        protected void FixedPartners()
        {
            foreach (string id in new[] { "Socket_R_02", "Socket_P_01", "Socket_R_03", "Socket_D_01", "Socket_D_02", "Socket_R_04" })
            {
                string partner = G.PartnerOf(id);
                Assert.AreEqual(SocketKind.Fixed, G.Socket(id).Kind);
                Assert.AreEqual(ConnectRejection.NotReconfigurable, Graph.TryConnect(id, "Socket_X_01").Rejection);
                Assert.AreEqual(partner, G.PartnerOf(id), id + " cannot be rewired to rescue cargo");
            }
        }

        protected IEnumerator ResetInitial()
        {
            var puzzle = Puzzle;
            var gaze = Gaze;
            bool enabled = gaze.enabled;
            gaze.enabled = false;
            bool restored = false;
            void OnReset()
            {
                restored = true;
                Assert.AreEqual(R.InitialPose, R.Pose, "shell is reset before box room is re-probed");
                Assert.AreEqual("Room_R", Box.Room.RoomId);
                Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
                foreach (var entry in m_InitialDiscovery)
                    Assert.AreEqual(entry.Value, G.Socket(entry.Key).IsDiscovered, entry.Key + " exact Start snapshot at black frame");
                Assert.IsEmpty(Box.Traversal.Disarmed);
            }
            int count = puzzle.ResetCount;
            puzzle.PuzzleReset += OnReset;
            try
            {
                puzzle.RequestReset();
                yield return WaitUntil(() => puzzle.ResetCount == count + 1 && puzzle.State == PuzzleState.Playing, 4f);
                Assert.IsTrue(restored);
                Assert.AreEqual(count + 1, puzzle.ResetCount);
                yield return WaitSeconds(0.3f);
                foreach (RoomLayout room in m_Layout.rooms)
                {
                    RoomShell shell = Graph.Rooms.Single(r => r.RoomId == room.roomId);
                    Assert.AreEqual(shell.InitialPose, shell.Pose);
                    Assert.Less(Vector3.Distance(room.position, shell.transform.position), 0.001f);
                    Assert.Less(Quaternion.Angle(Quaternion.identity, shell.transform.rotation), 0.01f);
                    foreach (DoorLayout door in room.doors)
                    {
                        string id = door.socketId;
                        Assert.AreEqual(m_InitialDiscovery[id] || room.roomId == "Room_E", G.Socket(id).IsDiscovered,
                            id + " spawn room is rediscovered after Reset");
                        string partner = m_Layout.connections.Where(c => c.a == id || c.b == id)
                            .Select(c => c.a == id ? c.b : c.a).SingleOrDefault();
                        Assert.AreEqual(partner, G.PartnerOf(id));
                        Assert.AreEqual(door.powered, G.IsPowered(id));
                        Assert.IsTrue(Box.Traversal.IsArmed(id));
                        Assert.IsFalse(Box.Traversal.IsHeld(id));
                    }
                }
                Assert.AreEqual(m_Layout.connections.Count, G.Connections.Count());
                Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
                Assert.Less(Quaternion.Angle(Quaternion.identity, Box.transform.rotation), 0.01f);
                Assert.IsTrue(Box.IsGrounded && !Box.InStasis && !Box.IsBeingPushed && !Box.Visuals.IsPhased);
                AssertPower(false);
                Assert.AreEqual(0, puzzle.Rotations + puzzle.Connects + puzzle.Traversals);
                Assert.AreEqual("Room_E", RoomName);
                AssertAtSpawn(m_Layout.playerSpawn.position, Vector3.forward);
                Assert.IsFalse(Traversal.IsTransitioning);
                Assert.IsEmpty(Traversal.Arming.Disarmed);
            }
            finally { puzzle.PuzzleReset -= OnReset; gaze.enabled = enabled; }
        }

        IEnumerator PTrap(bool delivered)
        {
            yield return LoadRobot();
            yield return EnterR();
            if (delivered) yield return Deliver();
            else yield return Turn(+1);
            yield return Cross("Socket_R_02", "Room_P");
            Assert.AreEqual(delivered ? "Room_P" : "Room_R", Box.Room.RoomId);
            yield return Walk(new Vector3(10.7f, 0f, 1.8f));
            yield return WaitSeconds(0.3f);
            AssertPower(delivered);
            Assert.AreEqual(1, Graph.PlayerRoom.Doors.Count);
            DoorFrame ceiling = Graph.FrameOf("Socket_P_01");
            Assert.AreEqual(DoorClass.CeilingHatch, ceiling.Class);
            Assert.Greater(ceiling.Threshold, 3.9f, "P's only opening is above any floor/box jump");
            int count = Traversal.TraversalCount;
            float highest = Motor.FeetPosition.y, end = RobotTime + 2.6f, nextJump = RobotTime;
            while (RobotTime < end)
            {
                if (Motor.IsGrounded && RobotTime >= nextJump) { Motor.RequestJump(); nextJump = RobotTime + 0.85f; }
                highest = Mathf.Max(highest, Motor.FeetPosition.y);
                yield return null;
            }
            Assert.Greater(highest, 0.8f, "actually jumped from P's floor");
            Assert.Less(highest + Box.Size, ceiling.Threshold, "even a one-metre box cannot bridge the remaining height");
            Assert.AreEqual(count, Traversal.TraversalCount);
            Assert.AreEqual("Room_P", RoomName, "no local exit or rotatable shell");
            Assert.IsFalse(Graph.PlayerRoom.IsRotatable);
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            FixedPartners();
            yield return ResetInitial();
        }

        protected IEnumerator ReturnFromD()
        {
            yield return Walk(new Vector3(10.7f, 0f, -19f));
            yield return Walk(new Vector3(10.7f, 0f, -14.3f)); // 0.25 m ridge: a real motor step, no jump
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual(0.01f, Motor.FeetPosition.y, 0.04f, "player crossed the full-width ridge");
            yield return Cross("Socket_D_02", "Room_R");
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_R_04").Class);
            Assert.AreEqual(2.9f, Graph.FrameOf("Socket_R_04").Threshold, 0.01f);
            Assert.AreEqual(0.01f, Vector3.Dot(Motor.FeetPosition - Graph.FrameOf("Socket_R_04").FloorPoint, Motor.Up), 0.05f,
                "R_04 arrival has walked down from the high sill");
            yield return Walk(Floor(new Vector3(3.49f, 0f, 0f)));
            yield return Work();
        }

        IEnumerator DTrap(int frontier)
        {
            yield return LoadRobot();
            yield return EnterR();
            if (frontier == 0)
            {
                yield return Turn(-1); // store is outside the hatch's fit rectangle
                Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
                yield return AimBox(true);
            }
            else if (frontier == 1)
            {
                yield return AimBox();
                yield return Turn(-1); // pose0 -> pose11
            }
            else
            {
                yield return Turn(+1);
                yield return Turn(+1); // enter pose4 with cargo still at store
                Assert.AreEqual(2, R.QuarterTurns);
                yield return AimBox();
                yield return Turn(+1); // pose4 -> pose11
            }
            Assert.AreEqual(3, R.QuarterTurns);
            yield return LandBox("Room_D");
            int boxes = Box.Traversal.TraversalCount;
            Assert.AreEqual(1, boxes);
            yield return Cross("Socket_R_03", "Room_D");
            yield return Walk(new Vector3(10.7f, 0f, -19f));
            yield return Walk(new Vector3(Box.transform.position.x, 0f, -18.2f));
            yield return PushFor(Motor.FeetPosition + Vector3.forward * 5f, 2.4f);
            Vector3 blocked = Box.transform.position;
            yield return PushFor(Motor.FeetPosition + Vector3.forward * 5f, 0.7f);
            Assert.That(blocked.z, Is.InRange(-16.6f, -16.53f), "ridge south edge -16.05 minus half box; box really reached the ridge");
            Assert.Less(Vector3.Distance(blocked, Box.transform.position), 0.015f, "held push cannot climb the 0.25 m ridge");
            Assert.AreEqual("Room_D", Box.Room.RoomId);
            Assert.AreEqual(boxes, Box.Traversal.TraversalCount);
            yield return ReturnFromD();
            Assert.AreEqual("Room_D", Box.Room.RoomId, "person returned; cargo remains irretrievably south of D_02");
            yield return Turn(+1); // R back to pose0: even correcting the shell cannot retrieve the cargo
            AssertPower(false);
            Assert.AreEqual(boxes, Box.Traversal.TraversalCount);
            FixedPartners();
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
            yield return ResetInitial();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator MainSolution_AutoplayReachesGoalAndPuzzleComplete()
        {
            yield return LoadRobot();
            bool? verdict = null;
            string failure = null;
            bool goalReached = false;
            var puzzle = Puzzle;
            int[] counts = null;
            void OnComplete(GoalZone goal)
            {
                goalReached = goal.Contains(Motor.FeetPosition + Motor.Up * 0.05f);
                counts = new[] { puzzle.Rotations, puzzle.Connects, puzzle.Traversals };
            }
            void Finished(AutoplayRunner runner) { if (runner.LevelId == SceneName) { verdict = runner.Passed; failure = runner.FailReason; } }
            puzzle.Completed += OnComplete;
            AutoplayRunner.Finished += Finished;
            GameObject go = new GameObject("C2B test autoplay");
            try
            {
                if (TwoTurns) go.AddComponent<LevelC2B2Autoplay>();
                else go.AddComponent<LevelC2B1Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 180f);
                Assert.AreEqual(true, verdict, failure ?? "autoplay timed out in game time");
                Assert.IsTrue(goalReached, "PASS requires the actual GoalZone and PuzzleComplete event");
                CollectionAssert.AreEqual(TwoTurns ? new[] { 2, 1, 2 } : new[] { 1, 0, 3 }, counts);
                AssertPower(true);
                Assert.AreEqual("Room_P", Box.Room.RoomId);
            }
            finally
            {
                puzzle.Completed -= OnComplete;
                AutoplayRunner.Finished -= Finished;
                if (go != null) Object.Destroy(go);
            }
        }

        [UnityTest, Timeout(900000), AllowStuck("P: only a ceiling door; its plate powers doors elsewhere")]
        public IEnumerator Fatal_PlayerDropsPWithBoxStillR_CannotReturn_Reset() { yield return PTrap(false); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_PlayerFollowsDeliveredBoxIntoP_CannotReturn_Reset() { yield return PTrap(true); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_PushAtMinus90_LosesBoxInD_Reset() { yield return DTrap(0); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_MinusTurnFromZero_LosesBoxInD_Reset() { yield return DTrap(1); }

        [UnityTest, Timeout(900000)]
        public IEnumerator Fatal_PlusTurnFrom180_LosesBoxInD_Reset() { yield return DTrap(2); }

        [UnityTest, Timeout(900000)]
        public IEnumerator EmptyD_PlayerReturnsFromHighSill_BoxStaysInR_ThenCompletes()
        {
            yield return LoadRobot();
            yield return EnterR(TwoTurns);
            yield return Turn(-1);
            yield return Cross("Socket_R_03", "Room_D");
            yield return ReturnFromD();
            Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
            Assert.AreEqual(0, Box.Traversal.TraversalCount);
            yield return Turn(+1);
            yield return Deliver();
            yield return FinishDelivered();
            Assert.AreEqual(0, Puzzle.ResetCount, "empty-handed D entry is recoverable without Reset");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Delivery_CommitExitBoxTrayAndRearming_ResetFromP_ThenRedelivers()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return AimBox();
            int arrivals = 0;
            Vector3 initialArrival = default;
            bool disarmedOnArrival = false;
            void OnArrival(MovableBody body, string source, string target)
            {
                if (body != Box) return;
                arrivals++;
                Assert.AreEqual("Socket_R_02", source);
                Assert.AreEqual("Socket_P_01", target);
                initialArrival = body.transform.position;
                disarmedOnArrival = !body.Traversal.IsArmed(target);
                DoorTraversalSolver.GetExitBox(Graph.FrameOf(target), out Vector3 center, out Vector3 half, out Quaternion rotation);
                // Test all eight corners, allowing the runtime's 0.01 m exit skin.
                for (int x = -1; x <= 1; x += 2)
                for (int y = -1; y <= 1; y += 2)
                for (int z = -1; z <= 1; z += 2)
                {
                    Vector3 corner = body.transform.position + body.transform.rotation * (new Vector3(x, y, z) * body.Size / 2f);
                    Vector3 local = Quaternion.Inverse(rotation) * (corner - center);
                    for (int axis = 0; axis < 3; axis++) Assert.LessOrEqual(Mathf.Abs(local[axis]), half[axis] + 0.011f, "whole arrival box in exit volume");
                }
            }
            ObjectTraversal.Traversed += OnArrival;
            try
            {
                yield return Turn(+1);
                float end = RobotTime + 6f;
                while ((!Box.IsGrounded || Box.Room.RoomId != "Room_P") && RobotTime < end)
                {
                    if (Box.Room.RoomId == "Room_P")
                    {
                        float clearance = DoorTraversalSolver.DistanceToOpening(Graph.FrameOf("Socket_P_01"), Box.transform.position, Box.transform.position) - Box.Size / 2f;
                        if (clearance < ObjectTraversal.RearmMargin - 0.01f) Assert.IsFalse(Box.Traversal.IsArmed("Socket_P_01"));
                        if (clearance > ObjectTraversal.RearmMargin + 0.01f) Assert.IsTrue(Box.Traversal.IsArmed("Socket_P_01"));
                    }
                    yield return null;
                }
                yield return LandBox("Room_P");
                Assert.AreEqual(1, arrivals);
                Assert.IsTrue(disarmedOnArrival);
                Assert.AreEqual(3.49f, initialArrival.y, 0.02f, "initial ceiling arrival differs from floor landing");
                Assert.IsTrue(Box.Traversal.IsArmed("Socket_P_01"), "fall naturally clears the opening plus 0.5 m margin");
                int crossings = Box.Traversal.TraversalCount;
                Vector3 landing = Box.transform.position;
                float stable = RobotTime + 1.2f;
                while (RobotTime < stable)
                {
                    AssertPower(true);
                    Assert.AreEqual(crossings, Box.Traversal.TraversalCount, "rearming cannot cause a spurious return");
                    Assert.Less(Vector3.Distance(landing, Box.transform.position), 0.01f);
                    yield return null;
                }
            }
            finally { ObjectTraversal.Traversed -= OnArrival; }
            int previous = Box.Traversal.TraversalCount;
            yield return ResetInitial();
            yield return EnterR(TwoTurns); // X must be found again after Reset, never injected into the graph
            yield return Deliver();
            Assert.AreEqual(previous + 1, Box.Traversal.TraversalCount, "Reset clears arming and permits one new delivery");
            yield return FinishDelivered();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Sightlines_StandingClaimsAndWarehouseComparison()
        {
            yield return LoadRobot();
            yield return SeeFrom(new Vector3(4.86f, 0f, -12.14f), "Socket_P_01");
            yield return SeeFrom(new Vector3(4.86f, 0f, -11.14f), "Socket_D_01");
            yield return SeeFrom(new Vector3(4.86f, 0f, -11.14f), "Socket_D_02");
            if (TwoTurns) yield return SeeX();
            yield return Walk(new Vector3(8.5f, 0f, -8.5f));
            foreach (Vector3 target in new[] { new Vector3(8.5f, 0.01f, 0f), new Vector3(8.5f, 0.5f, -17f) })
            {
                Vector3 delta = target - Camera.transform.position;
                var hits = Physics.RaycastAll(Camera.transform.position, delta.normalized, delta.magnitude - 0.04f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => h.collider.GetComponentInParent<PlayerMotor>() == null).ToArray();
                Assert.IsTrue(hits.Any(h => WindowGlass.Is(h.collider)), "warehouse comparison crosses actual window glass");
                Assert.IsFalse(hits.Any(h => !WindowGlass.Is(h.collider)), "warehouse cue obstructed by " + string.Join(", ", hits.Where(h => !WindowGlass.Is(h.collider)).Select(h => h.collider.name)));
            }
            yield return CaptureWarehouse("north-P", new Vector3(8.5f, 0.01f, 0f));
            yield return CaptureWarehouse("south-D", new Vector3(9.5f, 1f, -17f));
            yield return ResetInitial();
            Assert.AreEqual(TwoTurns, G.Socket("Socket_R_01").IsDiscovered, "B2 preserves only its authored remote entry");
            yield return SeeFrom(new Vector3(4.86f, 0f, -12.14f), "Socket_P_01");
            yield return SeeFrom(new Vector3(4.86f, 0f, -11.14f), "Socket_D_01");
            yield return SeeFrom(new Vector3(4.86f, 0f, -11.14f), "Socket_D_02");
            if (TwoTurns) yield return SeeX();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2B1PlayTests : LevelC2BPlayTests
    {
        protected override string SceneName => LevelC2B1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator PoseOne_PointTwoMetreSill_GravityFirstReturnAndPoweredExit()
        {
            yield return LoadRobot();
            yield return EnterR();
            yield return Deliver();
            DoorFrame frame = Graph.FrameOf("Socket_R_01");
            Assert.AreEqual(DoorClass.LowWall, frame.Class);
            Assert.AreEqual(0.2f, frame.Threshold, 0.01f);
            Assert.IsFalse(DoorTraversalSolver.IsCompatible(frame, Graph.FrameOf("Socket_E_01")));
            yield return Cross("Socket_R_01", "Room_E");
            Assert.IsFalse(Traversal.LastResult.Compatible);
            Assert.AreEqual(DoorCategory.Wall, Traversal.LastResult.ExitCategory);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.Less(Motor.Velocity.magnitude, 0.05f, "stopped on E floor after gravity-first arrival");
            AssertPower(true);
            yield return Cross("Socket_E_02", "Room_X");
            yield return Goal();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC2B2PlayTests : LevelC2BPlayTests
    {
        protected override string SceneName => LevelC2B2Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator TurnBackAndConnect_PreservePlate_SealE_ResetForeignBoxAndLinks()
        {
            yield return LoadRobot();
            yield return EnterR(true);
            yield return Deliver();
            Assert.AreEqual(2.9f, Graph.FrameOf("Socket_R_01").Threshold, 0.01f);
            Vector3 position = Box.transform.position;
            int boxes = Box.Traversal.TraversalCount;
            yield return Turn(-1);
            Assert.AreEqual(0f, Graph.FrameOf("Socket_R_01").Threshold, 0.01f);
            yield return MakeConnect("Socket_R_01", "Socket_X_01");
            Assert.IsNull(G.PartnerOf("Socket_E_01"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_E_01"));
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_X_01"));
            float end = RobotTime + 0.5f;
            while (RobotTime < end)
            {
                AssertPower(true);
                Assert.AreEqual("Room_P", Box.Room.RoomId);
                Assert.Less(Vector3.Distance(position, Box.transform.position), 0.01f);
                Assert.AreEqual(boxes, Box.Traversal.TraversalCount);
                yield return null;
            }
            FixedPartners();
            yield return ResetInitial();
            yield return SeeX();
        }

        [UnityTest, Timeout(900000)]
        [Exhaustive] // 40 s (2026-12-11)
        public IEnumerator ConnectBeforeDelivery_OfflineExitRefuses_ThenTwoTurnsComplete()
        {
            yield return LoadRobot();
            yield return EnterR(true);
            yield return MakeConnect("Socket_R_01", "Socket_X_01");
            Assert.IsNull(G.PartnerOf("Socket_E_01"));
            yield return Walk(Floor(new Vector3(-3.15f, 0f, -1.8f)));
            yield return Walk(Floor(new Vector3(-3.15f, 0f, 0f)));
            yield return PushFor(new Vector3(-6f, 0f, 0f), 1.5f);
            AssertPower(false);
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_R_01") && Graph.IsMembraneSolid("Socket_X_01"));
            Assert.AreEqual("Room_R", RoomName);
            Assert.AreEqual("Socket_X_01", G.PartnerOf("Socket_R_01"));
            Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
            yield return Walk(Floor(new Vector3(-3.15f, 0f, 0f)));
            yield return Work();
            yield return Deliver();
            yield return Turn(-1);
            yield return Cross("Socket_R_01", "Room_X");
            yield return Goal();
            Assert.AreEqual(0, Puzzle.ResetCount);
        }

        [UnityTest, Timeout(900000)]
        [Exhaustive] // 33 s (2026-12-07 audit)
        public IEnumerator AlternativeViaE_ReconnectAfterSecondTurn_Completes()
        {
            yield return LoadRobot();
            yield return EnterR(true);
            yield return Deliver();
            yield return Turn(-1);
            yield return Cross("Socket_R_01", "Room_E");
            yield return MakeConnect("Socket_E_01", "Socket_X_01");
            Assert.IsNull(G.PartnerOf("Socket_R_01"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_R_01"));
            AssertPower(true);
            yield return Cross("Socket_E_01", "Room_X");
            yield return Goal();
            Assert.AreEqual(2, Puzzle.Rotations);
            Assert.AreEqual(3, Puzzle.Traversals);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Poses_HighExitCannotDepart_FixedCargoRoutesCannotReconnect()
        {
            yield return LoadRobot();
            yield return EnterR(true);
            foreach (float threshold in new[] { 2.9f, 5.8f, 2.9f })
            {
                yield return Turn(+1); // store stays clear: pose1, pose4, pose11
                DoorFrame frame = Graph.FrameOf("Socket_R_01");
                Assert.AreEqual(DoorClass.HighWall, frame.Class);
                Assert.AreEqual(threshold, frame.Threshold, 0.01f);
                Assert.AreEqual(2.9f, Graph.FrameOf("Socket_R_04").Threshold, 0.01f);
                yield return Walk(Floor(frame.Center - frame.Normal * 0.7f));
                yield return PushFor(frame.Center + frame.Normal * 2f, 2.4f, true);
                Assert.AreEqual("Room_R", RoomName, "floor jumps cannot reach the high exit");
                Assert.Greater(frame.Threshold, Box.Size + 1.1f + 0.02f, "one-metre box plus full jump remains below the sill");
                yield return Work();
                Assert.Less(Vector3.Distance(Store, Box.transform.position), 0.02f);
            }
            FixedPartners();
            yield return ResetInitial();
        }
    }
}
