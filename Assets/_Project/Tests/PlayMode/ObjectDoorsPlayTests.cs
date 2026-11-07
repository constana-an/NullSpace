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

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public partial class ObjectDoorsPlayTests : LevelRobotFixture
    {
        // A blocked player is put back at the last pre-crossing position, inside the wall band: PlayerRoom is none by design
        // (Level06PlayTests.Trap4 documents it); use the traversal margin like that test does.
        static string RoomNear => Graph.FindRoomContaining(Motor.transform.position, 0.6f)?.RoomId ?? "(none)";

        protected override string SceneName => "Sandbox_ObjectDoors_01";
        static MovableBody Box(string id) => GameObject.Find("Objects/" + id).GetComponent<MovableBody>();

        IEnumerator LoadDoors()
        {
            yield return LoadAndSettle();
            // Same ownership of intent as AutoplayRunner: the Input System must not overwrite MoveInput.
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.MoveInput = Vector2.zero;
            Assert.IsTrue(Graph.ObjectTraversalEnabled);
            foreach (MovableBody body in MovableBody.All) Assert.IsTrue(body.Traversal.Enabled, body.Id);
            foreach (RoomShell room in Graph.Rooms)
            foreach (DoorOpening door in room.Doors)
            {
                Collider film = room.transform.Find("Collision/Membrane_" + door.socketId)?.GetComponent<Collider>();
                Assert.IsNotNull(film, door.socketId);
                Assert.AreEqual(door.socketId, Graph.MembraneSocketOf(film));
            }
        }

        static void PlaceBox(MovableBody box, Vector3 center)
        {
            box.EnterStasis();
            box.transform.position = center;
            box.ExitStasis();
            Physics.SyncTransforms();
        }

        static IEnumerator PlacePlayer(Vector3 feet)
        {
            Motor.MoveInput = Vector2.zero;
            Motor.Teleport(feet, Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(Motor.IsGrounded, $"player grounded at {Motor.FeetPosition}");
        }

        IEnumerator LineUp(MovableBody box, string socket)
        {
            DoorFrame frame = Graph.FrameOf(socket);
            Assert.AreEqual(DoorClass.LowWall, frame.Class, "robot pushes horizontally; hatch uses gravity");
            Vector3 center = frame.InnerCenter - frame.Normal * 1.6f;
            center.y = Graph.RoomOf(socket).transform.position.y + box.Size * 0.5f + 0.01f;
            PlaceBox(box, center);
            Vector3 stance = ObjectPushRobot.PushStance(Motor, box, frame.Normal);
            stance.y = center.y - box.Size * 0.5f - 0.01f;
            yield return PlacePlayer(stance);
            yield return WaitUntil(() => box.IsGrounded, 2f);
            Assert.IsTrue(box.IsGrounded);
            Assert.AreSame(Graph.RoomOf(socket), box.Room);
        }

        IEnumerator Push(MovableBody box, string socket, ObjectPushRobot.Outcome expected)
        {
            ObjectPushRobot.Outcome outcome = ObjectPushRobot.Outcome.TimedOut;
            yield return ObjectPushRobot.PushThrough(Motor, Camera, Graph, box, socket, 12f, value => outcome = value);
            Assert.AreEqual(expected, outcome, $"{box.Id} at {socket}; rejection={box.Traversal.LastRejection}");
        }

        static IEnumerator Drive(Vector3 direction, float seconds)
        {
            Camera.SetPitch(0f);
            FaceToward(Motor.FeetPosition + direction);
            Motor.MoveInput = Vector2.up;
            try { yield return WaitSeconds(seconds); }
            finally { Motor.MoveInput = Vector2.zero; }
        }

        static IEnumerator PlayerThrough(string source, string targetRoom)
        {
            int count = Traversal.TraversalCount;
            Vector3 axis = Graph.FrameOf(source).Normal;
            FaceToward(Motor.FeetPosition + axis);
            Motor.MoveInput = Vector2.up;
            try
            {
                yield return WaitUntil(() => Traversal.TraversalCount > count, 6f);
                Assert.AreEqual(count + 1, Traversal.TraversalCount);
                yield return WaitUntil(() => !Traversal.IsTransitioning && RoomName == targetRoom, 3f);
                Assert.AreEqual(targetRoom, RoomName);
            }
            finally { Motor.MoveInput = Vector2.zero; }
        }

        [UnityTest]
        public IEnumerator Rotation_NewFloorHatchDropsBoxIntoRoomC()
        {
            yield return LoadDoors();
            yield return PlacePlayer(new Vector3(0f, 0f, -19.5f));
            MovableBody box = Box("Box_Rot");
            RoomShell room = Graph.RoomOf("Socket_R_02");
            int events = 0;
            void OnTraversed(MovableBody body, string source, string target)
            {
                if (body != box) return;
                events++;
                Assert.AreEqual("Socket_R_02", source);
                Assert.AreEqual("Socket_C_02", target);
            }
            ObjectTraversal.Traversed += OnTraversed;
            try
            {
                var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, 1, new[] { Rotation.PlayerOccupant() });
                Assert.AreEqual(RotationTransactionState.Validated, tx.State, tx.Rejection.ToString());
                try
                {
                    tx.SetProgress(0.5f);
                    Assert.IsTrue(box.InStasis);
                    yield return WaitSeconds(0.2f);
                    Assert.AreEqual(0, box.Traversal.TraversalCount, "no crossing during rotation");
                    tx.Commit();
                }
                finally { if (tx.IsOpen) tx.Rollback(); }
                Assert.AreEqual(DoorClass.FloorHatch, Graph.FrameOf("Socket_R_02").Class);
                Assert.AreEqual(0, box.Traversal.TraversalCount, "commit itself does not cross");
                yield return WaitUntil(() => box.Traversal.TraversalCount > 0, 4f);
                Assert.AreEqual(1, box.Traversal.TraversalCount);
                Assert.AreEqual(1, events);
                Assert.AreEqual("Room_C", box.Room.RoomId);
                yield return WaitUntil(() => box.IsGrounded, 3f);
                Assert.IsTrue(box.IsGrounded, "lands under Room_C gravity");
            }
            finally { ObjectTraversal.Traversed -= OnTraversed; }
        }

        [UnityTest]
        public IEnumerator RotationCommitFrame_DoesNotJudgeCrossingUntilNextFrame()
        {
            yield return LoadDoors();
            yield return PlacePlayer(new Vector3(0f, 0f, -19.5f));
            MovableBody box = Box("Box_Rot");
            var tx = RoomRotationTransaction.Begin(Graph.RoomOf("Socket_R_02"), RotationAxis.X, 1,
                new[] { Rotation.PlayerOccupant() });
            Assert.AreEqual(RotationTransactionState.Validated, tx.State, tx.Rejection.ToString());
            try { tx.Commit(); }
            finally { if (tx.IsOpen) tx.Rollback(); }
            DoorFrame hatch = Graph.FrameOf("Socket_R_02");
            Vector3 start = box.transform.position;
            // Force a segment across the new floor plane in this very frame, via the real body simulation.
            box.transform.position = hatch.Center - hatch.Normal * 0.001f;
            Physics.SyncTransforms();
            box.Simulate(0.05f);
            Assert.Greater(Vector3.Dot(box.transform.position - hatch.Center, hatch.Normal), 0f,
                "precondition: the simulated segment actually crossed the plane");
            Assert.AreEqual(0, box.Traversal.TraversalCount);
            box.transform.position = start;
            Physics.SyncTransforms();
            yield return WaitUntil(() => box.Traversal.TraversalCount > 0, 4f);
            Assert.AreEqual(1, box.Traversal.TraversalCount, "crossing resumes on following frames");
        }

        [UnityTest]
        public IEnumerator HalfMetreBox_PassesHalfMetreLimit()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Small");
            Assert.AreEqual(0.5f, box.Size);
            yield return LineUp(box, "Socket_A_02");
            yield return Push(box, "Socket_A_02", ObjectPushRobot.Outcome.Traversed);
            Assert.AreEqual("Room_C", box.Room.RoomId);
            Assert.AreEqual("Socket_A_02", box.Traversal.LastSource);
            Assert.AreEqual("Socket_C_01", box.Traversal.LastTarget);
            Assert.AreEqual(1, box.Traversal.TraversalCount);
        }

        [UnityTest]
        public IEnumerator LargeBox_TooLarge_StaysBehindFilm_RefusalsAtMostOncePerSecond()
        {
            yield return LoadDoors();
            PlaceBox(Box("Box_Small"), new Vector3(1f, 0.26f, -4f));
            MovableBody box = Box("Box_Large");
            yield return LineUp(box, "Socket_A_02");
            var times = new List<float>();
            void OnRejected(MovableBody body, string source, string target, ObjectTraversalRejection reason)
            {
                if (body != box) return;
                Assert.AreEqual("Socket_A_02", source);
                Assert.AreEqual("Socket_C_01", target);
                Assert.AreEqual(ObjectTraversalRejection.TooLarge, reason);
                times.Add(Time.time);
            }
            ObjectTraversal.Rejected += OnRejected;
            try
            {
                Assert.AreEqual(PassBlock.TooLarge, box.Traversal.PassBlockAt("Socket_A_02"));
                Assert.IsFalse(box.Traversal.IsOpen("Socket_A_02"));
                yield return Push(box, "Socket_A_02", ObjectPushRobot.Outcome.Refused);
                StringAssert.Contains("object_traverse", Log.LastLine);
                StringAssert.Contains("id=Box_Large", Log.LastLine);
                StringAssert.Contains("reason=toolarge", Log.LastLine);
                yield return Drive(Vector3.right, 2.2f);
                Assert.GreaterOrEqual(times.Count, 2, "held contact retries its feedback");
                for (int i = 1; i < times.Count; i++) Assert.GreaterOrEqual(times[i] - times[i - 1], 1f - 0.001f);
                Assert.AreEqual(ObjectTraversalRejection.TooLarge, box.Traversal.LastRejection);
                Assert.AreEqual(0, box.Traversal.TraversalCount);
                Assert.AreEqual("Room_A", box.Room.RoomId);
                DoorFrame door = Graph.FrameOf("Socket_A_02");
                Assert.LessOrEqual(Vector3.Dot(box.transform.position - door.InnerCenter, door.Normal), -box.Size / 2f + 0.02f);
            }
            finally { ObjectTraversal.Rejected -= OnRejected; }
        }

        [UnityTest]
        public IEnumerator OccupiedExit_HoldsLargeBoxForOneSecond_ThenRetries()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Large");
            yield return LineUp(box, "Socket_A_06");
            Assert.IsTrue(box.Traversal.IsOpen("Socket_A_06"));
            float refusedAt = -1f;
            void OnRejected(MovableBody body, string source, string target, ObjectTraversalRejection reason)
            { if (body == box) { Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, reason); refusedAt = Time.time; } }
            ObjectTraversal.Rejected += OnRejected;
            try
            {
                yield return Push(box, "Socket_A_06", ObjectPushRobot.Outcome.Refused);
                Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, box.Traversal.LastRejection);
                Assert.AreEqual("Room_A", box.Room.RoomId);
                Assert.IsTrue(box.Traversal.IsHeld("Socket_A_06"));
                Assert.IsFalse(box.Traversal.IsOpen("Socket_A_06"));
                PlaceBox(Box("Box_Plug"), new Vector3(22f, 0.51f, 0f));
                FaceToward(Motor.FeetPosition + Vector3.right);
                Motor.MoveInput = Vector2.up;
                float deadline = RobotTime + 4f;
                try
                {
                    while (Time.time < refusedAt + 0.95f && RobotTime < deadline)
                    {
                        Assert.AreEqual(0, box.Traversal.TraversalCount, "does not retry early after obstacle removal");
                        yield return null;
                    }
                    yield return WaitUntil(() => box.Traversal.TraversalCount > 0, 3f);
                }
                finally { Motor.MoveInput = Vector2.zero; }
                Assert.GreaterOrEqual(Time.time - refusedAt, 1f);
                Assert.AreEqual(1, box.Traversal.TraversalCount);
                Assert.AreEqual("Room_C", box.Room.RoomId);
            }
            finally { ObjectTraversal.Rejected -= OnRejected; }
        }

        [UnityTest]
        public IEnumerator ObjectOnly_BoxPasses_PlayerRefusalRearmsOnlyAfterLeavingOneMetre()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Gate");
            yield return LineUp(box, "Socket_A_03");
            int refusals = 0;
            void OnRefused(string socket, PassBlock reason)
            { Assert.AreEqual("Socket_A_03", socket); Assert.AreEqual(PassBlock.TypeBlocked, reason); refusals++; }
            Traversal.PassRefused += OnRefused;
            try
            {
                yield return Push(box, "Socket_A_03", ObjectPushRobot.Outcome.Traversed);
                Assert.AreEqual("Room_D", box.Room.RoomId);
                int crossings = Traversal.TraversalCount;
                Assert.AreEqual(PassBlock.TypeBlocked, Graph.PlayerPassBlock("Socket_A_03"));
                yield return Drive(Vector3.left, 1.5f);
                Assert.AreEqual(1, refusals);
                yield return Drive(Vector3.left, 1.2f);
                Assert.AreEqual(1, refusals, "continuous contact does not repeat feedback");
                Assert.AreEqual(crossings, Traversal.TraversalCount);
                Assert.AreEqual("Room_A", RoomNear);
                Assert.AreEqual("Socket_A_03", Traversal.LastPassRefused);
                yield return Drive(Vector3.right, 0.12f);
                yield return Drive(Vector3.left, 0.5f);
                Assert.AreEqual(1, refusals, "short retreat below 1 m does not rearm");
                yield return Drive(Vector3.right, 0.7f);
                Assert.Greater(Motor.FeetPosition.x - Graph.FrameOf("Socket_A_03").InnerCenter.x - Motor.Tuning.radius, 1f);
                yield return Drive(Vector3.left, 1.5f);
                Assert.AreEqual(2, refusals, "return after leaving 1 m gets one new refusal");
                Assert.AreEqual(crossings, Traversal.TraversalCount);
            }
            finally { Traversal.PassRefused -= OnRefused; }
        }

        [UnityTest]
        public IEnumerator PlayerOnly_BoxIsPhysicallyRefused_PlayerPasses()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Big");
            yield return LineUp(box, "Socket_B_02");
            Assert.AreEqual(PassBlock.TypeBlocked, box.Traversal.PassBlockAt("Socket_B_02"));
            yield return Push(box, "Socket_B_02", ObjectPushRobot.Outcome.Refused);
            StringAssert.Contains("reason=type", Log.LastLine);
            Assert.AreEqual(ObjectTraversalRejection.TypeBlocked, box.Traversal.LastRejection);
            Assert.AreEqual(0, box.Traversal.TraversalCount);
            Assert.AreEqual("Room_B", box.Room.RoomId);
            Assert.Less(box.transform.position.z, Graph.FrameOf("Socket_B_02").InnerCenter.z);
            PlaceBox(box, new Vector3(2.5f, 0.51f, 20f));
            yield return PlacePlayer(new Vector3(0f, 0f, 22f));
            Assert.AreEqual(PassBlock.None, Graph.PlayerPassBlock("Socket_B_02"));
            yield return PlayerThrough("Socket_B_02", "Room_E");
        }

        [UnityTest]
        public IEnumerator PlainWallDoor_BoxTraversesAndLandsInRoomB()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Big");
            yield return LineUp(box, "Socket_A_01");
            yield return Push(box, "Socket_A_01", ObjectPushRobot.Outcome.Traversed);
            Assert.AreEqual("Room_B", box.Room.RoomId);
            Assert.AreEqual("Socket_A_01", box.Traversal.LastSource);
            Assert.AreEqual("Socket_B_01", box.Traversal.LastTarget);
            yield return WaitUntil(() => box.IsGrounded, 3f);
            Assert.IsTrue(box.IsGrounded);
            Assert.AreEqual(box.Size / 2f, box.transform.position.y, 0.02f);
            StringAssert.Contains("object_traverse", Log.LastLine);
        }

        [UnityTest]
        public IEnumerator SelfLoop_TraversesExactlyOnce_AndArmingIsPerBox()
        {
            yield return CheckSelfLoopArming(false);
        }

        [UnityTest]
        public IEnumerator TargetDoor_RearmsOnlyAfterWholeBoxClearsLateralEdgeByHalfMetre()
        {
            yield return CheckSelfLoopArming(true);
        }

        IEnumerator CheckSelfLoopArming(bool lateral)
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Loop");
            yield return LineUp(box, "Socket_E_02");
            yield return Push(box, "Socket_E_02", ObjectPushRobot.Outcome.Traversed);
            Assert.AreEqual("Socket_E_02", box.Traversal.LastSource);
            Assert.AreEqual("Socket_E_03", box.Traversal.LastTarget);
            Assert.AreEqual("Room_E", box.Room.RoomId);
            Assert.IsFalse(box.Traversal.IsArmed("Socket_E_03"));
            CollectionAssert.Contains(box.Traversal.Disarmed, "Socket_E_03");
            Assert.IsTrue(Box("Box_Big").Traversal.IsArmed("Socket_E_03"), "arrival only disarms this box");
            yield return WaitSeconds(2f);
            Assert.AreEqual(1, box.Traversal.TraversalCount);
            Assert.IsFalse(box.Traversal.IsArmed("Socket_E_03"));
            DoorFrame exit = Graph.FrameOf("Socket_E_03");
            // Keep the box at rest while probing exact arming boundaries through the public API.
            box.EnterStasis();
            float clearance = box.Size / 2f + ObjectTraversal.RearmMargin;
            Vector3 axis = lateral ? exit.Right : -exit.Normal;
            if (lateral) clearance += exit.Width / 2f;
            box.Traversal.UpdateArming(exit.Center + axis * (clearance - 0.01f));
            Assert.IsFalse(box.Traversal.IsArmed("Socket_E_03"));
            box.Traversal.UpdateArming(exit.Center + axis * (clearance + 0.01f));
            Assert.IsTrue(box.Traversal.IsArmed("Socket_E_03"));
            box.ExitStasis();
        }

        [UnityTest]
        public IEnumerator Reset_ReturnsForeignRoomBox_AndClearsEveryBoxTraversalState()
        {
            yield return LoadDoors();
            MovableBody moved = Box("Box_Big"), refused = Box("Box_Large");
            var initial = MovableBody.All.ToDictionary(b => b.Id, b => (b.transform.position, b.Room.RoomId));
            yield return LineUp(moved, "Socket_A_01");
            yield return Push(moved, "Socket_A_01", ObjectPushRobot.Outcome.Traversed);
            RoomShell rotating = Graph.RoomOf("Socket_R_02");
            var tx = RoomRotationTransaction.Begin(rotating, RotationAxis.X, 1);
            Assert.AreEqual(RotationTransactionState.Validated, tx.State, tx.Rejection.ToString());
            try { tx.Commit(); }
            finally { if (tx.IsOpen) tx.Rollback(); }
            yield return WaitUntil(() => Box("Box_Rot").Traversal.TraversalCount > 0, 4f);
            Assert.AreEqual("Room_C", Box("Box_Rot").Room.RoomId);
            yield return LineUp(refused, "Socket_A_06");
            yield return Push(refused, "Socket_A_06", ObjectPushRobot.Outcome.Refused);
            Assert.IsTrue(refused.Traversal.IsHeld("Socket_A_06"), "reset starts with a live exit hold");
            refused.Traversal.ReportRefused("Socket_A_02");
            Assert.AreEqual("Room_B", moved.Room.RoomId);
            CollectionAssert.Contains(moved.Traversal.Disarmed, "Socket_B_01");
            Assert.AreEqual(ObjectTraversalRejection.TooLarge, refused.Traversal.LastRejection);
            int resets = Puzzle.ResetCount;
            int feedback = 0;
            bool holdClearedAtReset = false;
            float refusalTime = Time.time, resetTime = -1f;
            void OnRejected(MovableBody box, string s, string t, ObjectTraversalRejection reason) { if (box == refused) feedback++; }
            void OnReset()
            {
                resetTime = Time.time;
                holdClearedAtReset = !refused.Traversal.IsHeld("Socket_A_06");
                refused.Traversal.ReportRefused("Socket_A_02");
            }
            ObjectTraversal.Rejected += OnRejected;
            Puzzle.PuzzleReset += OnReset;
            try
            {
                Puzzle.RequestReset();
                yield return WaitUntil(() => Puzzle.ResetCount > resets && Puzzle.State == PuzzleState.Playing, 3f);
            }
            finally
            {
                Puzzle.PuzzleReset -= OnReset;
                ObjectTraversal.Rejected -= OnRejected;
            }
            Assert.AreEqual(resets + 1, Puzzle.ResetCount);
            Assert.Less(resetTime - refusalTime, ObjectTraversal.RetryInterval, "precondition: the original hold/cooldown has not expired");
            Assert.IsTrue(holdClearedAtReset, "Reset clears a live exit hold");
            Assert.AreEqual(1, feedback, "Reset clears the refusal cooldown before its normal 1 s expiry");
            Assert.AreEqual(0, rotating.QuarterTurns, "shell resets before boxes re-probe their initial room");
            yield return WaitSeconds(0.3f);
            foreach (MovableBody box in MovableBody.All)
            {
                Assert.AreEqual(initial[box.Id].RoomId, box.Room.RoomId, box.Id);
                Assert.Less(Vector3.Distance(initial[box.Id].position, box.transform.position), 0.02f, box.Id);
                Assert.IsEmpty(box.Traversal.Disarmed, box.Id);
                Assert.IsFalse(box.InStasis, box.Id);
                foreach (DoorSocketInfo socket in G.Sockets)
                {
                    Assert.IsTrue(box.Traversal.IsArmed(socket.SocketId), box.Id);
                    Assert.IsFalse(box.Traversal.IsHeld(socket.SocketId), box.Id);
                }
            }
        }

        [UnityTest]
        public IEnumerator ConnectAfterBoxArrival_DoesNotPullBoxBack()
        {
            yield return LoadDoors();
            // The shipped sandbox deliberately has Fixed doors. Replace only the in-memory graph for this CONNECT
            // interaction; retain the real generated shells, membranes, motor and ObjectPushRobot route.
            LevelLayout level = LevelLayout.FromJson(Graph.LevelJson.text);
            foreach (DoorLayout door in level.rooms.SelectMany(r => r.doors))
            { door.kind = "Reconfigurable"; door.discovered = true; }
            typeof(RoomGraphManager).GetProperty(nameof(RoomGraphManager.Graph)).GetSetMethod(true)
                .Invoke(Graph, new object[] { RoomGraph.FromLayout(level) });
            MovableBody box = Box("Box_Big");
            yield return LineUp(box, "Socket_A_01");
            yield return Push(box, "Socket_A_01", ObjectPushRobot.Outcome.Traversed);
            yield return WaitUntil(() => box.IsGrounded, 3f);
            Vector3 arrival = box.transform.position;
            Assert.IsTrue(Graph.TryConnect("Socket_A_01", "Socket_A_05").Succeeded);
            Assert.AreEqual("Socket_A_05", G.PartnerOf("Socket_A_01"));
            Assert.IsNull(G.PartnerOf("Socket_B_01"));
            yield return WaitSeconds(1.2f);
            Assert.AreEqual("Room_B", box.Room.RoomId);
            Assert.Less(Vector3.Distance(arrival, box.transform.position), 0.02f);
            Assert.AreEqual(1, box.Traversal.TraversalCount);
        }

        // objectTraversal=false / open R_01 remains covered by
        // ObjectsPlayTests.ConnectedSouthDoor_IsAlwaysSolidToBox; do not duplicate that route here.
    }
}
