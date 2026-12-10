using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    // Levels_C3_A_v0.2 §§1.8/2.8 explicitly have no fatal frontier. These tests exercise the listed
    // recoverable mistakes and the continuous-physics claims that the graph solver cannot prove.
    public abstract class LevelC3APlayTests : LevelRobotFixture
    {
        protected static FoldController Fold => Object.FindAnyObjectByType<FoldController>();
        protected static SocketGazeDiscovery Gaze => Object.FindAnyObjectByType<SocketGazeDiscovery>();
        protected static RoomShell Cube => Graph.Rooms.Single(r => r.RoomId == "Room_T");
        protected static MovableBody Box => MovableBody.All.Single(b => b.Id == "Box_P");
        protected static PressurePlate Plate => Object.FindObjectsByType<PressurePlate>(FindObjectsSortMode.None).Single(p => p.Id == "Plate_P");
        Dictionary<string, (Vector3 position, Quaternion rotation)> m_RoomStarts;
        Dictionary<string, (Vector3 position, Quaternion rotation)> m_BoxStarts;
        HashSet<string> m_AuthoredDiscovery;

        protected IEnumerator LoadChapter()
        {
            yield return LoadAndSettle();
            m_RoomStarts = Graph.Rooms.ToDictionary(r => r.RoomId, r => (r.transform.position, r.transform.rotation));
            m_BoxStarts = MovableBody.All.ToDictionary(b => b.Id, b => (b.transform.position, b.transform.rotation));
            // PuzzleDirector.Start snapshots the authored graph before Update discovers the spawn room.
            m_AuthoredDiscovery = new HashSet<string>(LevelLayout.FromJson(Graph.LevelJson.text).rooms
                .SelectMany(r => r.doors).Where(d => d.discovered).Select(d => d.socketId));
            AssertInitial();
        }

        protected void AssertInitial(bool blackFrame = false)
        {
            bool crosswise = SceneName == LevelC3A1Autoplay.Id;
            string[] pairs = crosswise
                ? new[] { "Socket_E_01", "Socket_T_01", "Socket_T_02", "Socket_P_01", "Socket_T_03", "Socket_X_01" }
                : new[] { "Socket_T_02", "Socket_O_01" };
            Assert.AreEqual(pairs.Length / 2, G.Connections.Count(), "initial ordinary links only");
            for (int i = 0; i < pairs.Length; i += 2)
            {
                Assert.AreEqual(pairs[i + 1], G.PartnerOf(pairs[i]));
                Assert.AreEqual(pairs[i], G.PartnerOf(pairs[i + 1]));
            }
            Assert.AreEqual(0, G.ActiveFolds.Count, "Reset removes every player fold and its order");
            foreach (DoorSocketInfo socket in G.Sockets)
            {
                Assert.IsFalse(G.IsCut(socket.SocketId), socket.SocketId + " starts uncut");
                Assert.IsFalse(Graph.IsHeldClosed(socket.SocketId), socket.SocketId + " has no fold animation hold");
                bool discovered = m_AuthoredDiscovery.Contains(socket.SocketId) || (!blackFrame && socket.RoomId == "Room_E");
                Assert.AreEqual(discovered, socket.IsDiscovered,
                    socket.SocketId + (blackFrame ? " authored discovery on reset black frame" : " authored discovery plus spawn-room discovery"));
                bool powered = !crosswise || (socket.SocketId != "Socket_T_03" && socket.SocketId != "Socket_X_01");
                Assert.AreEqual(powered, G.IsPowered(socket.SocketId), socket.SocketId + " initial power");
                Assert.AreEqual(!pairs.Contains(socket.SocketId) || !powered, Graph.IsMembraneSolid(socket.SocketId),
                    socket.SocketId + " initial membrane");
                if (socket.Kind == SocketKind.Fold) Assert.IsNull(G.PartnerOf(socket.SocketId));
            }
            foreach (RoomShell room in Graph.Rooms)
            {
                Assert.AreEqual(room.InitialPose, room.Pose, room.RoomId + " pose");
                var start = m_RoomStarts[room.RoomId];
                Assert.Less(Vector3.Distance(start.position, room.transform.position), 0.001f, room.RoomId + " position");
                Assert.Less(Quaternion.Angle(start.rotation, room.transform.rotation), 0.01f, room.RoomId + " rotation");
            }
            foreach (MovableBody body in MovableBody.All)
            {
                var start = m_BoxStarts[body.Id];
                Assert.Less(Vector3.Distance(start.position, body.transform.position), 0.04f, body.Id + " position restored");
                Assert.Less(Quaternion.Angle(start.rotation, body.transform.rotation), 0.01f, body.Id + " rotation restored");
                Assert.IsFalse(body.InStasis);
            }
            Assert.AreEqual(0, Puzzle.Rotations);
            Assert.AreEqual(0, Puzzle.Connects);
            Assert.AreEqual(0, Puzzle.Folds);
            Assert.AreEqual(0, Puzzle.Cuts);
            Assert.AreEqual(0, Puzzle.Traversals);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.IsTrue(G.Sockets.All(s => s.Kind != SocketKind.Cut), "these two levels contain no cut panels");
            var cut = Motor.GetComponent<CutInteraction>();
            Assert.IsTrue(cut == null || !cut.IsHolding, "no cut hold survives Reset");
            if (blackFrame) return; // membership and grounding update on the following motor/graph tick
            Assert.AreEqual("Room_E", RoomName);
            AssertAtSpawn(crosswise ? new Vector3(0f, 0f, -16f) : new Vector3(-16f, 10f, 0f),
                crosswise ? Vector3.forward : Vector3.right);
            if (crosswise)
            {
                Assert.IsFalse(Plate.IsPressed);
                Assert.AreEqual("Room_P", Box.Room.RoomId);
                Assert.IsTrue(Box.IsGrounded);
                Assert.IsFalse(Graph.ObjectTraversalEnabled);
            }
        }

        protected IEnumerator ResetAndAssert()
        {
            int before = Puzzle.ResetCount;
            bool observed = false;
            void OnReset() { observed = true; AssertInitial(blackFrame: true); }
            Puzzle.PuzzleReset += OnReset;
            try
            {
                Puzzle.RequestReset();
                yield return WaitUntil(() => Puzzle.ResetCount > before && Puzzle.State == PuzzleState.Playing, 4f);
                Assert.IsTrue(observed, "Reset applied on the black frame");
                Assert.AreEqual(before + 1, Puzzle.ResetCount);
                Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
                yield return WaitSeconds(0.35f); // allow plate debounce and grounding after the restored snapshot
                AssertInitial();
            }
            finally { Puzzle.PuzzleReset -= OnReset; }
        }

        protected IEnumerator Turn(RotationAxis axis, int direction)
        {
            yield return WalkTo(C3AAutoplay.SafeFeet, 0.1f, 10f);
            Assert.AreEqual("Room_T", RoomName);
            Assert.IsTrue(Motor.IsGrounded);
            RoomPose expected = Cube.Pose.Turn(axis, direction);
            int count = Rotation.CompletedRotations;
            Assert.IsTrue(Rotation.TryEnterPreview(), "safe preview: " + Rotation.LastRejection);
            if (Rotation.SelectedAxis != axis) Rotation.CycleAxis();
            Assert.AreEqual(axis, Rotation.SelectedAxis);
            Rotation.SelectDirection(direction);
            Assert.AreEqual(direction, Rotation.Direction, Rotation.LastRejection.ToString());
            Assert.IsTrue(Rotation.Confirm(), "rotation accepted: " + Rotation.LastRejection);
            yield return WaitUntil(() => Rotation.Mode == RotateMode.Idle, 5f);
            Assert.AreEqual(RotateMode.Idle, Rotation.Mode);
            Assert.AreEqual(count + 1, Rotation.CompletedRotations);
            Assert.AreEqual(expected, Cube.Pose);
            yield return WaitSeconds(0.3f);
            Assert.IsTrue(Motor.IsGrounded, "rotation sweep must leave the player on the floor");
        }

        protected IEnumerator ChooseFold(string source, string target)
        {
            yield return AimAt(Graph.FrameOf(source).Center);
            Assert.IsTrue(Fold.Enter(), "entered FOLD");
            Assert.AreEqual(source, Fold.AimedPanel);
            Fold.Confirm();
            Assert.AreEqual(FoldMode.SelectTarget, Fold.Mode);
            Assert.IsTrue(Fold.SelectTarget(target), target + " must be discovered through gameplay");
        }

        protected IEnumerator MakeFold(string source, string target)
        {
            yield return ChooseFold(source, target);
            Fold.Confirm();
            Assert.IsNotNull(Fold.LastResult);
            Assert.IsTrue(Fold.LastResult.Succeeded, "FOLD rejection: " + Fold.LastResult.Rejection);
            Assert.AreEqual(target, G.PartnerOf(source));
            Assert.IsTrue(Graph.IsHeldClosed(source) && Graph.IsHeldClosed(target), "new fold held during animation");
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 3f);
            Assert.AreEqual(FoldMode.Idle, Fold.Mode);
            Assert.IsFalse(Graph.IsHeldClosed(source) || Graph.IsHeldClosed(target));
            Camera.SetPitch(0f);
        }

        protected IEnumerator CrossSocket(string source, string room)
        {
            string targetId = G.PartnerOf(source);
            DoorFrame frame = Graph.FrameOf(source);
            Assert.IsTrue(frame.Class == DoorClass.LowWall || frame.Class == DoorClass.FloorHatch, source + " can depart");
            Assert.IsTrue(Graph.IsTraversable(source), source + " powered and open");
            bool floor = frame.Class == DoorClass.FloorHatch;
            if (!floor)
            {
                Vector3 approach = frame.Center - frame.Normal * 1.5f;
                approach += Motor.Up * Vector3.Dot(frame.FloorPoint - approach, Motor.Up);
                yield return WalkTo(approach, 0.1f);
            }
            Vector3 toward = floor ? frame.Center : frame.Center + frame.Normal * 2f;
            int before = Traversal.TraversalCount;
            bool observed = false;
            void OnCross(string a, string b, TraversalResult result)
            {
                observed = true;
                Assert.AreEqual(source, a);
                Assert.AreEqual(targetId, b);
                Assert.AreEqual(Vector3.up, result.Up, "gravity-priority arrival remains upright");
                if (result.ExitCategory == DoorCategory.Floor)
                {
                    Assert.IsTrue(Graph.IsMembraneSolid(b), "floor arrival temporarily supported by a solid membrane");
                    Assert.IsFalse(Traversal.Arming.IsArmed(b), "floor arrival cannot immediately bounce back");
                }
            }
            Traversal.Traversed += OnCross;
            Camera.SetPitch(0f);
            Press(m_Keyboard.wKey);
            yield return null;
            bool walking = true;
            try
            {
                float end = RobotTime + 12f;
                while (Traversal.TraversalCount == before && RobotTime < end)
                {
                    if (!Traversal.IsTransitioning)
                    {
                        FaceToward(toward);
                        if (floor && walking && Vector3.ProjectOnPlane(toward - Motor.FeetPosition, Motor.Up).magnitude < 0.14f)
                        {
                            Release(m_Keyboard.wKey);
                            walking = false; // brake above the opening instead of running across its far edge
                        }
                    }
                    yield return null;
                }
                if (room == "Room_T" && Graph.FrameOf(targetId).Class == DoorClass.HighWall)
                {
                    // Keep real movement input and steer the preserved arrival velocity away from T's floor hatch.
                    Assert.IsTrue(walking);
                    float landBy = RobotTime + 5f;
                    while (!Motor.IsGrounded && Traversal.TraversalCount == before + 1 && RobotTime < landBy)
                    {
                        FaceToward(C3AAutoplay.SafeFeet);
                        yield return null;
                    }
                }
            }
            finally
            {
                if (walking) Release(m_Keyboard.wKey);
                Traversal.Traversed -= OnCross;
            }
            yield return WaitUntil(() => RoomName == room && Motor.IsGrounded && !Traversal.IsTransitioning, 5f);
            Assert.IsTrue(observed, source + " must produce a real traversal");
            Assert.AreEqual(before + 1, Traversal.TraversalCount, source + " traversed exactly once");
            Assert.AreEqual(room, RoomName, source + " destination; blocked arrival or fall outside the room");
            Assert.IsTrue(Motor.IsGrounded, source + " landed without a ledge obstruction");
            DoorFrame arrival = Graph.FrameOf(targetId);
            float supportY = arrival.FloorPoint.y;
            if (arrival.Class == DoorClass.FloorHatch)
            {
                // The disarmed hatch supports the player on its thin film inside the rotated floor slab.
                RoomShell destination = Graph.Rooms.Single(r => r.RoomId == room);
                var membrane = destination.transform.Find("Collision/Membrane_" + targetId).GetComponent<BoxCollider>();
                Assert.IsTrue(membrane.enabled && membrane.gameObject.activeInHierarchy, targetId + " arrival membrane supports the player");
                supportY = membrane.bounds.max.y;
            }
            Assert.AreEqual(supportY + 0.01f, Motor.FeetPosition.y, 0.05f,
                $"{targetId} landed on its {(arrival.Class == DoorClass.FloorHatch ? "arrival membrane" : "room floor")}; " +
                $"support y={supportY:F3}, pose={Graph.PlayerRoom.Pose.Index}, feet={Motor.FeetPosition}");
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(before + 1, Traversal.TraversalCount, "landing does not re-enter the exit");
            Assert.AreEqual(room, RoomName);
        }

        protected IEnumerator DiscoverFrom(Vector3 feet, string socket)
        {
            yield return WalkTo(feet, 0.1f, 10f);
            for (int attempt = 0; attempt < 3 && !G.Socket(socket).IsDiscovered; attempt++)
            {
                Vector3? point = C3AAutoplay.FindGazePoint(Gaze, Graph, Camera.transform.position, socket);
                Assert.IsTrue(point.HasValue, socket + " has a real ray from standing eye " + Camera.transform.position);
                yield return AimAt(point.Value);
                yield return WaitUntil(() => G.Socket(socket).IsDiscovered, 1.5f);
            }
            Assert.IsTrue(G.Socket(socket).IsDiscovered, socket + " discovered by a continuous gaze dwell");
            Camera.SetPitch(0f);
        }

        protected IEnumerator HighDoorCannotDepart(string socket, float threshold)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            Assert.AreEqual(DoorClass.HighWall, frame.Class, socket);
            Assert.AreEqual(threshold, frame.Threshold, 0.001f);
            Vector3 under = frame.Center - frame.Normal * 1.1f;
            under.y = frame.FloorPoint.y;
            yield return WalkTo(under, 0.15f);
            int before = Traversal.TraversalCount;
            string room = RoomName;
            FaceToward(frame.Center);
            Press(m_Keyboard.wKey);
            yield return null;
            float maxFeet = Motor.FeetPosition.y;
            try
            {
                float end = RobotTime + 3f;
                while (RobotTime < end)
                {
                    if (Motor.IsGrounded) Motor.RequestJump();
                    maxFeet = Mathf.Max(maxFeet, Motor.FeetPosition.y);
                    Assert.AreEqual(before, Traversal.TraversalCount, socket + " cannot depart even by jumping");
                    yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return WaitUntil(() => Motor.IsGrounded, 3f);
            Assert.AreEqual(room, RoomName);
            Assert.That(maxFeet - frame.FloorPoint.y, Is.InRange(0.8f, 1.25f), "full jumps exercised");
            Assert.Less(maxFeet - frame.FloorPoint.y, threshold, "jump cannot reach the sill");
        }

        protected IEnumerator EnterGimbal()
        {
            yield return DiscoverFrom(C3AAutoplay.EntryLookFeet, "Socket_T_f1");
            yield return WalkTo(new Vector3(-16f, 10f, 0f), 0.15f);
            yield return MakeFold("Socket_E_f1", "Socket_T_f1");
            Assert.AreEqual(DoorClass.CeilingHatch, Graph.FrameOf("Socket_T_f1").Class);
            yield return CrossSocket("Socket_E_f1", "Room_T");
            Assert.AreEqual(DoorCategory.Ceiling, Traversal.LastResult.ExitCategory, "initial fold arrives from the roof");
        }

        protected IEnumerator PushBox(float targetX)
        {
            yield return WalkTo(new Vector3(11.8f, 0f, 1f), 0.1f);
            FaceToward(new Vector3(30f, 0f, 1f));
            Press(m_Keyboard.wKey);
            yield return null;
            try
            {
                float end = RobotTime + 15f, airborneSince = -1f;
                while (Box.transform.position.x < targetX && RobotTime < end)
                {
                    // A single physics step off the ground at the lip is fine; a real hop/launch is not.
                    if (Box.IsGrounded) airborneSince = -1f;
                    else if (airborneSince < 0f) airborneSince = RobotTime;
                    Assert.IsTrue(airborneSince < 0f || RobotTime - airborneSince < 0.15f,
                        "box must step over the 0.05 m tray lip without leaving the ground for more than 0.15 s");
                    Assert.AreEqual("Room_P", Box.Room.RoomId);
                    yield return null;
                }
            }
            finally { Release(m_Keyboard.wKey); }
            yield return WaitSeconds(0.3f);
            Assert.GreaterOrEqual(Box.transform.position.x, targetX, "real motor push reached the target");
            Assert.AreEqual(1f, Box.transform.position.z, 0.1f, "push stays on +X");
            Assert.AreEqual(0.4f, Box.transform.position.y, 0.08f, "box settles on the floor, not on the rim");
            Assert.IsTrue(Box.IsGrounded);
            yield return WalkTo(new Vector3(11.8f, 0f, -2f), 0.1f);
            yield return WaitSeconds(0.3f); // the robot is now clear of the plate's sensing volume
        }

        protected IEnumerator RunMain()
        {
            bool? verdict = null;
            string failure = "no verdict before 180 game seconds";
            var crossings = new List<string>();
            var poses = new List<int>();
            int folds = -1, rotations = -1, cuts = -1, connects = -1, goals = 0;
            void Finished(AutoplayRunner r) { if (r.LevelId == SceneName) { verdict = r.Passed; failure = r.FailReason; } }
            void Crossed(string a, string b, TraversalResult _) => crossings.Add(a + ">" + b);
            void Rotated(RoomShell r) => poses.Add(r.Pose.Index);
            void Completed(GoalZone _)
            {
                goals++;
                folds = Puzzle.Folds; rotations = Puzzle.Rotations; cuts = Puzzle.Cuts; connects = Puzzle.Connects;
                if (SceneName == LevelC3A1Autoplay.Id)
                {
                    Assert.AreEqual("Room_P", Box.Room.RoomId);
                    Assert.IsTrue(Plate.IsPressed, "box still powers the plate after the player leaves P");
                    Assert.IsTrue(G.IsPowered("Socket_T_03") && G.IsPowered("Socket_X_01"));
                }
            }
            var puzzle = Puzzle;
            var traversal = Traversal;
            var rotation = Rotation;
            AutoplayRunner.Finished += Finished;
            traversal.Traversed += Crossed;
            rotation.RotationCompleted += Rotated;
            puzzle.Completed += Completed;
            GameObject go = new GameObject("C3A test autoplay");
            try
            {
                // The lead owns LevelAutoplays.Create's switch. Test the new runners directly before that integration.
                if (SceneName == LevelC3A1Autoplay.Id) go.AddComponent<LevelC3A1Autoplay>();
                else go.AddComponent<LevelC3A2Autoplay>();
                yield return WaitUntil(() => verdict.HasValue, 180f);
                Assert.AreEqual(true, verdict, failure);
                Assert.AreEqual(1, goals, "PASS requires PuzzleDirector completion, not just arrival in X");
                bool a1 = SceneName == LevelC3A1Autoplay.Id;
                CollectionAssert.AreEqual(a1 ? new[] { 19, 5 } : new[] { 1, 23, 12 }, poses);
                CollectionAssert.AreEqual(a1 ? new[]
                {
                    "Socket_E_01>Socket_T_01", "Socket_T_02>Socket_P_01", "Socket_P_f1>Socket_T_f1", "Socket_T_03>Socket_X_01"
                } : new[]
                {
                    "Socket_E_f1>Socket_T_f1", "Socket_T_02>Socket_O_01", "Socket_O_01>Socket_T_02", "Socket_T_f1>Socket_X_f1"
                }, crossings);
                Assert.AreEqual(a1 ? 2 : 3, rotations);
                Assert.AreEqual(a1 ? 1 : 2, folds);
                Assert.AreEqual(0, cuts);
                Assert.AreEqual(0, connects);
            }
            finally
            {
                AutoplayRunner.Finished -= Finished;
                if (traversal != null) traversal.Traversed -= Crossed;
                if (rotation != null) rotation.RotationCompleted -= Rotated;
                if (puzzle != null) puzzle.Completed -= Completed;
                if (go != null) Object.Destroy(go);
            }
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3A1PlayTests : LevelC3APlayTests
    {
        protected override string SceneName => LevelC3A1Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Autoplay_Main_TwoWorldAxes_BoxPower_AndGoal()
        {
            yield return LoadChapter();
            yield return RunMain();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FoldBeforePush_AlternateEightActionMain_Completes()
        {
            yield return LoadChapter();
            yield return CrossSocket("Socket_E_01", "Room_T");
            yield return Turn(RotationAxis.Z, -1);
            yield return CrossSocket("Socket_T_02", "Room_P");
            yield return WalkTo(new Vector3(12f, 0f, -2f), 0.15f);
            yield return MakeFold("Socket_P_f1", "Socket_T_f1");
            yield return PushBox(14.91f);
            Assert.IsTrue(Plate.IsPressed && G.IsPowered("Socket_T_03") && G.IsPowered("Socket_X_01"));
            yield return CrossSocket("Socket_P_f1", "Room_T");
            yield return Turn(RotationAxis.X, 1);
            yield return CrossSocket("Socket_T_03", "Room_X");
            Assert.AreEqual("Room_P", Box.Room.RoomId);
            Assert.IsTrue(Plate.IsPressed);
            yield return WalkOntoGoal();
            Assert.AreEqual(2, Puzzle.Rotations);
            Assert.AreEqual(1, Puzzle.Folds);
            Assert.AreEqual(4, Puzzle.Traversals);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongAxis_MissedBox_AndHighReturn_Recover_ResetRestoresAll_ThenMainCompletes()
        {
            yield return LoadChapter();
            yield return CrossSocket("Socket_E_01", "Room_T");
            yield return Turn(RotationAxis.X, 1);
            yield return HighDoorCannotDepart("Socket_T_02", 2.9f);
            yield return Turn(RotationAxis.X, -1);
            yield return Turn(RotationAxis.Z, -1);
            yield return CrossSocket("Socket_T_02", "Room_P");
            yield return HighDoorCannotDepart("Socket_P_01", 1.6f);

            // Deliberately skip Box_P: the low fold is a legal recovery, but it does not supply power.
            yield return WalkTo(new Vector3(12f, 0f, -2f), 0.15f);
            yield return MakeFold("Socket_P_f1", "Socket_T_f1");
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_T_f1").Class);
            yield return CrossSocket("Socket_P_f1", "Room_T");
            yield return Turn(RotationAxis.X, 1);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_T_03").Class);
            Assert.IsFalse(G.IsPowered("Socket_T_03") || G.IsPowered("Socket_X_01"));
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_T_03"), "unpowered floor door remains a solid film");
            int before = Traversal.TraversalCount;
            yield return WalkTo(Vector3.zero, 0.15f);
            yield return WaitSeconds(1f);
            Assert.AreEqual(before, Traversal.TraversalCount, "cannot fall through an unpowered hatch");
            Assert.IsTrue(Motor.IsGrounded);
            Assert.AreEqual("Room_T", RoomName);
            Assert.IsFalse(Puzzle.IsComplete);

            // The documented recovery really revisits P, pushes the box, and returns along the existing fold.
            yield return Turn(RotationAxis.X, -1);
            yield return CrossSocket("Socket_T_02", "Room_P");
            yield return PushBox(14.91f);
            Assert.IsTrue(Plate.IsPressed);
            Assert.IsTrue(G.IsPowered("Socket_T_03") && G.IsPowered("Socket_X_01"));
            yield return CrossSocket("Socket_P_f1", "Room_T");
            yield return WaitSeconds(1f);
            Assert.IsTrue(Plate.IsPressed && G.IsPowered("Socket_X_01"), "power is sustained by Box_P, not player feet");
            yield return Turn(RotationAxis.Z, -1); // wrong axis after returning; still recoverable in empty T
            Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_T_03").Class);
            yield return ResetAndAssert();
            yield return RunMain();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator FoldReturn_LandingFrame_OnlyInReturnPose_RightOfArrival_OffTheHatch()
        {
            // Playtest 2026-12-07: the drop out of T_f1 carried the player onto the T_02 hatch and back to P. Two light L
            // corners on the solid floor beside it, to the right of the arrival heading, shown only while T_02 is a floor.
            yield return LoadChapter();
            NullSpace.Rendering.FaceDownMarks marks = Object.FindObjectsByType<NullSpace.Rendering.FaceDownMarks>(FindObjectsSortMode.None).Single();
            Assert.AreEqual(4, marks.Marks.Count, "two L corners, two arms each");
            Assert.IsFalse(marks.Shown || marks.Marks.Any(r => r.enabled), "initial pose: T_02 is a wall door, no marks");
            foreach (Renderer r in marks.Marks) Assert.IsNull(r.GetComponent<Collider>(), $"{r.name} is paint, not a collider");
            yield return CrossSocket("Socket_E_01", "Room_T");
            yield return Turn(RotationAxis.Z, -1);
            Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_T_02").Class);
            Assert.IsTrue(marks.Shown && marks.Marks.All(r => r.enabled), "return pose shows the frame");
            yield return CrossSocket("Socket_T_02", "Room_P");
            yield return WalkTo(new Vector3(12f, 0f, -2f), 0.15f);
            yield return MakeFold("Socket_P_f1", "Socket_T_f1");

            Vector3 at = default, heading = default;
            bool arrived = false;
            void Crossed(string a, string b, TraversalResult _)
            {
                if (a != "Socket_P_f1") return;
                arrived = true;
                at = Motor.transform.position;
                heading = Vector3.ProjectOnPlane(Motor.transform.forward, Vector3.up).normalized;
            }
            Traversal.Traversed += Crossed;
            try { yield return CrossSocket("Socket_P_f1", "Room_T"); }
            finally { Traversal.Traversed -= Crossed; }
            Assert.IsTrue(arrived);
            Vector3 right = Vector3.Cross(Vector3.up, heading);
            DoorFrame hatch = Graph.FrameOf("Socket_T_02");
            var opening = new Bounds(hatch.Center, new Vector3(hatch.Width + 0.3f, 1f, hatch.Height + 0.3f));
            float floor = hatch.FloorPoint.y;
            foreach (Renderer r in marks.Marks)
            {
                Vector3 c = r.bounds.center;
                Assert.Greater(Vector3.Dot(c - at, right), 1f, $"{r.name} lies to the right of the arrival heading {heading} (arrived at {at})");
                Assert.IsFalse(r.bounds.Intersects(opening), $"{r.name} stays off the T_02 hatch and its casing");
                Assert.AreEqual(floor, r.bounds.min.y, 0.02f, $"{r.name} lies on the floor");
            }
            Assert.IsTrue(marks.Shown);

            yield return Turn(RotationAxis.X, 1);
            Assert.IsFalse(marks.Shown || marks.Marks.Any(r => r.enabled), "any other pose hides the frame");
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OverpushToEastWall_UnpowersExit_ResetRecoversBox()
        {
            // §4.1 excludes continuous box-wall jams from the solver's zero-fatal-route claim.
            yield return LoadChapter();
            yield return CrossSocket("Socket_E_01", "Room_T");
            yield return Turn(RotationAxis.Z, -1);
            yield return CrossSocket("Socket_T_02", "Room_P");
            yield return PushBox(17.55f);
            Assert.AreEqual(17.6f, Box.transform.position.x, 0.08f, "box pushed against P's east inner wall");
            Assert.IsFalse(Plate.IsPressed);
            Assert.IsFalse(G.IsPowered("Socket_T_03") || G.IsPowered("Socket_X_01"));
            float gap = 18f - (Box.transform.position.x + Box.Size * 0.5f);
            Assert.Less(gap, Motor.Tuning.radius * 2f, "no space to stand behind the box and push it back from the wall");
            yield return ResetAndAssert();
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelC3A2PlayTests : LevelC3APlayTests
    {
        protected override string SceneName => LevelC3A2Autoplay.Id;

        [UnityTest, Timeout(900000)]
        public IEnumerator Autoplay_Main_ThreeRotations_TwoFolds_AndGoal()
        {
            yield return LoadChapter();
            yield return RunMain();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator WrongObservation_OnlyX_HighFold_AndWrongTarget_ResetThenMainCompletes()
        {
            yield return LoadChapter();
            yield return EnterGimbal();
            yield return Turn(RotationAxis.X, 1);
            yield return HighDoorCannotDepart("Socket_T_02", 2.9f);
            yield return Turn(RotationAxis.X, -1);
            yield return Turn(RotationAxis.Z, -1);
            Assert.AreEqual(19, Cube.Pose.Index);
            yield return CrossSocket("Socket_T_02", "Room_O");
            yield return WalkTo(C3AAutoplay.ObservatoryLookFeet, 0.1f);
            Assert.IsFalse(C3AAutoplay.FindGazePoint(Gaze, Graph, Camera.transform.position, "Socket_X_f1").HasValue,
                "pose 19: the door departs, but both holes still face north/south");
            yield return AimAt(Graph.FrameOf("Socket_X_f1").Center);
            yield return WaitSeconds(0.6f);
            Assert.IsFalse(G.Socket("Socket_X_f1").IsDiscovered);
            yield return CrossSocket("Socket_O_01", "Room_T");
            yield return Turn(RotationAxis.Z, 1);
            yield return Turn(RotationAxis.X, 1);
            yield return Turn(RotationAxis.Z, -1);
            yield return CrossSocket("Socket_T_02", "Room_O");
            yield return DiscoverFrom(C3AAutoplay.ObservatoryLookFeet, "Socket_X_f1");
            yield return CrossSocket("Socket_O_01", "Room_T");
            yield return WalkTo(C3AAutoplay.SafeFeet, 0.1f);
            yield return MakeFold("Socket_T_f1", "Socket_X_f1");
            yield return HighDoorCannotDepart("Socket_T_f1", 2.9f); // forgetting the third turn cannot exit
            yield return Turn(RotationAxis.X, 1);
            yield return MakeFold("Socket_T_f1", "Socket_E_f1"); // select the already-known entrance instead
            Assert.IsTrue(G.Socket("Socket_X_f1").IsDiscovered, "replacing a fold retains discovery");
            yield return CrossSocket("Socket_T_f1", "Room_E");
            Assert.IsTrue(G.Socket("Socket_X_f1").IsDiscovered);
            Assert.AreEqual("Socket_O_01", G.PartnerOf("Socket_T_02"), "fixed bridge survives fold replacement");
            yield return ResetAndAssert();
            yield return RunMain();
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator NegativeXChain_RealDwell_FloorArrivalRearms_AndGoal()
        {
            yield return LoadChapter();
            yield return EnterGimbal();
            yield return Turn(RotationAxis.X, -1);
            yield return Turn(RotationAxis.Z, -1);
            Assert.AreEqual(22, Cube.Pose.Index);
            yield return CrossSocket("Socket_T_02", "Room_O");
            yield return DiscoverFrom(C3AAutoplay.ObservatoryLookFeet, "Socket_X_f1");
            yield return CrossSocket("Socket_O_01", "Room_T");
            Assert.IsTrue(Graph.IsMembraneSolid("Socket_T_02"));
            yield return WalkTo(C3AAutoplay.SafeFeet, 0.1f);
            Assert.IsTrue(Traversal.Arming.IsArmed("Socket_T_02"), "walk > 1 m clear of floor opening re-arms it");
            Assert.IsFalse(Graph.IsMembraneSolid("Socket_T_02"));
            yield return Turn(RotationAxis.X, -1);
            Assert.AreEqual(15, Cube.Pose.Index);
            Assert.IsFalse(Fold.IsOccupied("Socket_T_f1") || Fold.IsOccupied("Socket_E_f1"));
            yield return MakeFold("Socket_T_f1", "Socket_X_f1");
            Assert.IsTrue(G.IsSealed("Socket_E_f1"));
            Assert.AreEqual(1, G.ActiveFolds.Count);
            yield return CrossSocket("Socket_T_f1", "Room_X");
            yield return WalkOntoGoal();
            Assert.AreEqual(3, Puzzle.Rotations);
            Assert.AreEqual(2, Puzzle.Folds);
            Assert.AreEqual(4, Puzzle.Traversals);
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator OccupiedEntrance_RejectsReplacementAtomically_ThenClearExitCompletes()
        {
            yield return LoadChapter();
            yield return EnterGimbal();
            yield return Turn(RotationAxis.X, 1);
            yield return Turn(RotationAxis.Z, -1);
            yield return CrossSocket("Socket_T_02", "Room_O");
            yield return DiscoverFrom(C3AAutoplay.ObservatoryLookFeet, "Socket_X_f1");
            yield return CrossSocket("Socket_O_01", "Room_T");
            yield return Turn(RotationAxis.X, 1);

            // A-2 has no authored box. Use a temporary occupancy probe at the remote panel being closed,
            // as FoldPlayTests does, while the robot still selects the real T panel through FoldController.
            var probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            probe.transform.localScale = Vector3.one * 0.8f;
            probe.transform.position = Graph.FrameOf("Socket_E_f1").Center;
            MovableBody body = probe.AddComponent<MovableBody>();
            body.Configure("C3A_FoldOccupancyProbe", 0.8f, Graph);
            body.EnterStasis();
            try
            {
                Physics.SyncTransforms();
                Assert.IsTrue(Fold.IsOccupied("Socket_E_f1"));
                var links = G.Connections.ToArray();
                var folds = G.ActiveFolds.ToArray();
                yield return ChooseFold("Socket_T_f1", "Socket_X_f1");
                Fold.Confirm();
                Assert.AreEqual(FoldRejection.Occupied, Fold.LastResult.Rejection);
                CollectionAssert.AreEquivalent(links, G.Connections, "rejected replacement leaves every link unchanged");
                CollectionAssert.AreEqual(folds, G.ActiveFolds, "rejected replacement preserves FIFO fold order");
                Assert.IsFalse(Graph.IsHeldClosed("Socket_T_f1") || Graph.IsHeldClosed("Socket_X_f1"));
                Fold.Exit();
            }
            finally { Object.Destroy(probe); }
            yield return null;
            yield return MakeFold("Socket_T_f1", "Socket_X_f1");
            Assert.IsTrue(G.IsSealed("Socket_E_f1"));
            yield return CrossSocket("Socket_T_f1", "Room_X");
            yield return WalkOntoGoal();
        }

        // Find a short sequence in the *pure pose model*, then execute every step through the real controller.
        IEnumerator ToPose(RoomPose target)
        {
            var paths = new Dictionary<RoomPose, List<(RotationAxis axis, int dir)>>
            {
                [Cube.Pose] = new List<(RotationAxis, int)>()
            };
            var pending = new Queue<RoomPose>();
            pending.Enqueue(Cube.Pose);
            while (!paths.ContainsKey(target))
            {
                RoomPose pose = pending.Dequeue();
                foreach (RotationAxis axis in Cube.Axes)
                foreach (int dir in new[] { -1, 1 })
                {
                    RoomPose next = pose.Turn(axis, dir);
                    if (paths.ContainsKey(next)) continue;
                    var path = new List<(RotationAxis, int)>(paths[pose]) { (axis, dir) };
                    paths.Add(next, path);
                    pending.Enqueue(next);
                }
            }
            foreach (var step in paths[target]) yield return Turn(step.axis, step.dir);
        }

        static void NoExitRayFromRoom(RoomShell room)
        {
            Assert.IsFalse(G.Socket("Socket_X_f1").IsDiscovered);
            Vector3 floor = room.PivotWorld - Vector3.up * (room.Size.y * 0.5f);
            foreach (float height in new[] { 1.65f, 2.75f })
            for (int x = -3; x <= 3; x++)
            for (int z = -3; z <= 3; z++)
            {
                Vector3 eye = floor + new Vector3(x, height, z);
                Assert.IsFalse(C3AAutoplay.FindGazePoint(Gaze, Graph, eye, "Socket_X_f1").HasValue,
                    $"forbidden gaze shortcut {room.RoomId}, T pose {Cube.Pose.Index}, eye {eye}");
            }
        }

        [Exhaustive] // 30 s (2026-12-06), full-matrix pose check
        [UnityTest, Timeout(900000)]
        public IEnumerator All24Poses_NoGazeShortcut_Only22And23Observe_AndSmallFloorHolesSupportPlayer()
        {
            yield return LoadChapter();
            NoExitRayFromRoom(Graph.PlayerRoom); // E cannot discover X directly
            yield return EnterGimbal();
            var gaze = Gaze;
            gaze.enabled = false; // query rays without letting an incidental view consume the undiscovered candidate
            int observations = 0, floorHoles = 0;
            try
            {
                foreach (RoomPose pose in RoomPose.All24)
                {
                    yield return ToPose(pose);
                    Assert.AreEqual(pose, Cube.Pose);
                    Physics.SyncTransforms();
                    NoExitRayFromRoom(Cube); // T has no glass before X, in every real shell pose
                    foreach (RoomAperture aperture in Cube.Apertures)
                    {
                        Assert.AreEqual(0.6f, aperture.Size, 0.001f);
                        Assert.Less(aperture.Size, Motor.Tuning.radius * 2f);
                        Vector3 normal = Cube.transform.TransformDirection(aperture.LocalOutwardNormal);
                        if (Vector3.Dot(normal, Vector3.down) < 0.99f) continue;
                        Vector3 center = Cube.transform.TransformPoint(aperture.LocalCenter);
                        yield return WalkTo(center, 0.1f);
                        yield return WaitSeconds(0.7f);
                        // A rounded capsule can sag slightly into a narrow hole without fitting through it.
                        Assert.Greater(Motor.FeetPosition.y, -0.3f,
                            $"0.6 m hole {aperture.Id} must not swallow the 0.7 m capsule, pose {pose.Index}");
                        Assert.AreEqual("Room_T", RoomName);
                        yield return WalkTo(C3AAutoplay.SafeFeet, 0.1f);
                        Assert.IsTrue(Motor.IsGrounded, "player can walk clear of the hole edge without getting stuck");
                        floorHoles++;
                    }
                    if (Graph.FrameOf("Socket_T_02").Class != DoorClass.FloorHatch) continue;
                    Assert.Contains(pose.Index, new[] { 18, 19, 22, 23 });
                    Assert.AreEqual(DoorClass.HighWall, Graph.FrameOf("Socket_T_f1").Class,
                        "every pose that can depart for O still needs another turn before T_f1 can depart");
                    yield return CrossSocket("Socket_T_02", "Room_O");
                    yield return WalkTo(C3AAutoplay.ObservatoryLookFeet, 0.1f);
                    bool visible = pose.Index == 22 || pose.Index == 23;
                    Assert.AreEqual(visible, C3AAutoplay.FindGazePoint(gaze, Graph, Camera.transform.position, "Socket_X_f1").HasValue,
                        "standing at O's window must give a stable interior ray only in pose 22/23");
                    Vector3 witnessEye = new Vector3(-17.64f, 1.65f, -0.64f);
                    Vector3 witnessDir = new Vector3(0.999176f, -0.002724f, 0.040490f).normalized;
                    Assert.AreEqual(visible ? "Socket_X_f1" : null, gaze.FindGazedSocket(witnessEye, witnessDir),
                        "the documented CLAIM ray must cross O glass and both real hole colliders");
                    if (!visible) NoExitRayFromRoom(Graph.PlayerRoom);
                    observations++;
                    yield return CrossSocket("Socket_O_01", "Room_T");
                    yield return WalkTo(C3AAutoplay.SafeFeet, 0.1f);
                    Assert.IsTrue(Traversal.Arming.IsArmed("Socket_T_02"));
                    Assert.IsFalse(Graph.IsMembraneSolid("Socket_T_02"));
                }
                Assert.AreEqual(4, observations);
                Assert.Greater(floorHoles, 0, "test actually walked over rotated sight holes");
            }
            finally { if (gaze != null) gaze.enabled = true; }
        }
    }
}
