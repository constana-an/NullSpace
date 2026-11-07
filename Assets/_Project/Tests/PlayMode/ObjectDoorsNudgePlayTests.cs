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
    public partial class ObjectDoorsPlayTests
    {
        const string NudgeSource = "Socket_A_01";
        const string NudgeExit = "Socket_B_01";

        static List<MovableBody> BodiesInExit(string socket)
        {
            DoorTraversalSolver.GetExitBox(Graph.FrameOf(socket), out Vector3 center, out Vector3 half,
                out Quaternion rotation);
            // Match the controller's query, including buffer size and discovery order, for the rollback test.
            var overlaps = new Collider[16];
            int count = Physics.OverlapBoxNonAlloc(center, half - Vector3.one * ObjectTraversal.ExitBoxShrink,
                overlaps, rotation, ~0, QueryTriggerInteraction.Ignore);
            return overlaps.Take(count).Select(c => c.GetComponent<MovableBody>())
                .Where(b => b != null).Distinct().ToList();
        }

        static Vector3 ExitRestPosition(MovableBody body, float lateral = 0f)
        {
            DoorFrame door = Graph.FrameOf(NudgeExit);
            Vector3 p = door.InnerCenter - door.Normal * (body.Size * 0.5f + 0.01f) + door.Right * lateral;
            p.y = Graph.RoomOf(NudgeExit).FloorPoint.y + body.Size * 0.5f + 0.01f;
            return p;
        }

        static IEnumerator ApproachNudgeDoor()
        {
            DoorFrame door = Graph.FrameOf(NudgeSource);
            Vector3 feet = door.InnerCenter - door.Normal * 0.6f;
            feet.y = Graph.RoomOf(NudgeSource).FloorPoint.y;
            yield return PlacePlayer(feet);
        }

        static void AssertNudgeStep(MovableBody body)
        {
            float distance = body.LastNudge.magnitude;
            Assert.Greater(distance, 0f);
            Assert.LessOrEqual(distance, ObjectTraversal.MaxNudge + 0.001f);
            Assert.AreEqual(Mathf.Round(distance / ObjectTraversal.NudgeStep),
                distance / ObjectTraversal.NudgeStep, 0.001f);
            Assert.AreEqual(0f, Vector3.Dot(body.LastNudge, body.Room.CellGravity), 0.001f);
        }

        static GameObject BlockNudgeLane(MovableBody body)
        {
            DoorFrame exit = Graph.FrameOf(NudgeExit);
            var go = new GameObject("Test_FixedNudgeObstacle");
            go.transform.SetParent(Graph.RoomOf(NudgeExit).CollisionRoot, false);
            // Outside the exit box, but inside this body's swept path. The other lateral lane remains free.
            go.transform.SetPositionAndRotation(body.transform.position - exit.Normal * 0.9f + Vector3.up * 0.5f,
                exit.Rotation);
            go.AddComponent<BoxCollider>().size = new Vector3(0.4f, 2f, 0.2f);
            Physics.SyncTransforms();
            return go;
        }

        IEnumerator PrepareTwoExitBoxes()
        {
            yield return LoadDoors();
            MovableBody first = Box("Box_Big"), second = Box("Box_Gate");
            PlaceBox(first, ExitRestPosition(first, -0.55f));
            PlaceBox(second, ExitRestPosition(second, 0.55f));
            yield return WaitUntil(() => first.IsGrounded && second.IsGrounded, 2f);
            Assert.IsTrue(first.IsGrounded && second.IsGrounded);
            Assert.AreSame(Graph.RoomOf(NudgeExit), first.Room);
            Assert.AreSame(first.Room, second.Room);
            CollectionAssert.AreEquivalent(new[] { first, second }, BodiesInExit(NudgeExit));
            yield return ApproachNudgeDoor();
        }

        static IEnumerator ExpectNudgeBlocked(IReadOnlyList<MovableBody> bodies)
        {
            DoorTraversalController traversal = Traversal;
            var positions = bodies.Select(b => b.transform.position).ToArray();
            var rotations = bodies.Select(b => b.transform.rotation).ToArray();
            var counts = bodies.Select(b => b.NudgeCount).ToArray();
            var last = bodies.Select(b => b.LastNudge).ToArray();
            var disarmed = bodies.Select(b => b.Traversal.Disarmed.ToArray()).ToArray();
            int traversals = traversal.TraversalCount, blocked = 0, nudged = 0;
            void OnNudged(string socket, IReadOnlyList<MovableBody> moved) { nudged++; }
            void OnBlocked(string socket)
            {
                Assert.AreEqual(NudgeExit, socket);
                // Sample synchronously: this is after rollback, before another body simulation or retry.
                for (int i = 0; i < bodies.Count; i++)
                {
                    Assert.AreEqual(positions[i], bodies[i].transform.position, bodies[i].Id + " rolled back pose");
                    Assert.AreEqual(rotations[i], bodies[i].transform.rotation);
                    Assert.AreEqual(counts[i], bodies[i].NudgeCount, bodies[i].Id + " rolled back count");
                    Assert.AreEqual(last[i], bodies[i].LastNudge, bodies[i].Id + " rolled back last displacement");
                    CollectionAssert.AreEquivalent(disarmed[i], bodies[i].Traversal.Disarmed);
                }
                Assert.AreEqual(SpatialCue.Reject, traversal.FeedbackAudio.LastCue);
                blocked++;
            }
            traversal.Blocked += OnBlocked;
            traversal.BodiesNudged += OnNudged;
            try
            {
                Camera.SetPitch(0f);
                FaceToward(Motor.FeetPosition + Graph.FrameOf(NudgeSource).Normal);
                Motor.MoveInput = Vector2.up;
                yield return WaitUntil(() => blocked > 0, 4f);
                Assert.Greater(blocked, 0, "the real player reached the door and was refused");
                Assert.AreEqual(0, nudged, "a failed transaction emits no success event");
                Assert.IsEmpty(traversal.LastNudged);
                Assert.AreEqual(traversals, traversal.TraversalCount);
                Assert.IsFalse(traversal.IsTransitioning);
                Assert.AreEqual("Room_A", RoomNear);
            }
            finally
            {
                Motor.MoveInput = Vector2.zero;
                traversal.Blocked -= OnBlocked;
                traversal.BodiesNudged -= OnNudged;
            }
        }

        [UnityTest]
        public IEnumerator FollowSameDoor_NudgesBoxOnce_RearmsWithoutPingPong()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Big");
            yield return LineUp(box, NudgeSource);
            yield return Push(box, NudgeSource, ObjectPushRobot.Outcome.Traversed);
            yield return WaitUntil(() => box.IsGrounded, 3f);
            Assert.IsTrue(box.IsGrounded);
            Assert.IsFalse(box.Traversal.IsArmed(NudgeExit), "box has just arrived at B_01");
            CollectionAssert.Contains(BodiesInExit(NudgeExit), box);
            Vector3 before = box.transform.position;
            int nudges = box.NudgeCount, crossings = box.Traversal.TraversalCount, events = 0;
            void OnNudged(string socket, IReadOnlyList<MovableBody> bodies)
            {
                Assert.AreEqual(NudgeExit, socket);
                CollectionAssert.AreEqual(new[] { box }, bodies);
                Assert.AreEqual(nudges + 1, box.NudgeCount);
                Assert.AreEqual(1f, box.LastNudge.magnitude, 0.001f);
                Assert.Greater(Vector3.Dot(box.LastNudge.normalized, -Graph.FrameOf(NudgeExit).Normal), 0.999f);
                Assert.Less(Vector3.Distance(before + box.LastNudge, box.transform.position), 0.001f);
                AssertNudgeStep(box);
                Assert.IsFalse(BodiesInExit(NudgeExit).Contains(box));
                Assert.IsTrue(box.Traversal.IsArmed(NudgeExit), "the nudge re-arms the arrival door for this box");
                events++;
            }
            Traversal.BodiesNudged += OnNudged;
            try
            {
                yield return PlayerThrough(NudgeSource, "Room_B");
                Assert.AreEqual(1, events);
                CollectionAssert.AreEqual(new[] { box }, Traversal.LastNudged);
                Assert.AreEqual(nudges + 1, box.NudgeCount);
                DoorFrame exit = Graph.FrameOf(NudgeExit);
                float depth = Vector3.Dot(box.transform.position - exit.InnerCenter, -exit.Normal);
                Assert.Greater(depth, 1f);
                Assert.Greater(depth - box.Size * 0.5f, ObjectTraversal.RearmMargin);
                yield return WaitSeconds(2f);
                Assert.AreEqual(crossings, box.Traversal.TraversalCount, "no immediate traversal back through B_01");
                Assert.AreEqual("Room_B", box.Room.RoomId);
                Assert.IsTrue(box.Traversal.IsArmed(NudgeExit));
                Assert.AreEqual(nudges + 1, box.NudgeCount);
                Assert.AreEqual(1, events);
            }
            finally { Traversal.BodiesNudged -= OnNudged; }
        }

        [UnityTest]
        public IEnumerator FixedObstacleBehindExit_RejectsPlayerWithoutMovingBox()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Big");
            PlaceBox(box, ExitRestPosition(box));
            yield return WaitUntil(() => box.IsGrounded, 2f);
            Assert.IsTrue(box.IsGrounded);
            GameObject obstacle = BlockNudgeLane(box);
            try
            {
                yield return ApproachNudgeDoor();
                yield return ExpectNudgeBlocked(new[] { box });
            }
            finally { Object.Destroy(obstacle); }
        }

        [UnityTest]
        public IEnumerator TwoExitBoxes_BothMoveBeforePlayerArrives_WithoutOverlapping()
        {
            yield return PrepareTwoExitBoxes();
            MovableBody[] boxes = { Box("Box_Big"), Box("Box_Gate") };
            Vector3[] before = boxes.Select(b => b.transform.position).ToArray();
            int[] counts = boxes.Select(b => b.NudgeCount).ToArray();
            int events = 0;
            void OnNudged(string socket, IReadOnlyList<MovableBody> bodies)
            {
                Assert.AreEqual(NudgeExit, socket);
                CollectionAssert.AreEquivalent(boxes, bodies);
                Assert.IsEmpty(BodiesInExit(NudgeExit));
                Assert.IsFalse(boxes[0].GetComponent<BoxCollider>().bounds.Intersects(boxes[1].GetComponent<BoxCollider>().bounds));
                for (int i = 0; i < boxes.Length; i++)
                {
                    Assert.AreEqual(counts[i] + 1, boxes[i].NudgeCount);
                    Assert.Less(Vector3.Distance(before[i] + boxes[i].LastNudge, boxes[i].transform.position), 0.001f);
                    AssertNudgeStep(boxes[i]);
                }
                events++;
            }
            Traversal.BodiesNudged += OnNudged;
            try
            {
                yield return PlayerThrough(NudgeSource, "Room_B");
                Assert.AreEqual(1, events);
                CollectionAssert.AreEquivalent(boxes, Traversal.LastNudged);
            }
            finally { Traversal.BodiesNudged -= OnNudged; }
        }

        [UnityTest]
        public IEnumerator TwoExitBoxes_LaterPlanFails_RestoresEarlierPoseAndCounters()
        {
            yield return PrepareTwoExitBoxes();
            List<MovableBody> order = BodiesInExit(NudgeExit);
            Assert.AreEqual(2, order.Count);
            GameObject obstacle = BlockNudgeLane(order[1]);
            try
            {
                CollectionAssert.AreEqual(order, BodiesInExit(NudgeExit), "precondition: free body is planned first");
                DoorTraversalSolver.GetExitBox(Graph.FrameOf(NudgeExit), out Vector3 center, out Vector3 half,
                    out Quaternion rotation);
                Assert.IsTrue(order[0].TryPlanNudge(Graph.FrameOf(NudgeExit), center, half, rotation, out _));
                Assert.IsFalse(order[1].TryPlanNudge(Graph.FrameOf(NudgeExit), center, half, rotation, out _));
                yield return ExpectNudgeBlocked(order);
            }
            finally { Object.Destroy(obstacle); }
        }

        [UnityTest]
        public IEnumerator AirborneExitBox_NudgesHorizontally_ThenContinuesFallingAndLands()
        {
            yield return LoadDoors();
            yield return ApproachNudgeDoor();
            MovableBody box = Box("Box_Small");
            Vector3 start = ExitRestPosition(box);
            start.y = 1.7f;
            PlaceBox(box, start);
            box.Simulate(0.02f); // Establish Room and a nonzero downward speed, without waiting away the fall.
            Assert.IsFalse(box.IsGrounded);
            Assert.Less(box.transform.position.y, start.y);
            int nudges = box.NudgeCount, landings = 0, events = 0;
            float nudgedY = 0f;
            void OnLanded(MovableBody body) { landings++; }
            void OnNudged(string socket, IReadOnlyList<MovableBody> bodies)
            {
                Assert.AreEqual(NudgeExit, socket);
                CollectionAssert.AreEqual(new[] { box }, bodies);
                Assert.IsFalse(box.IsGrounded, "still airborne at the actual nudge");
                Assert.IsFalse(box.InStasis);
                AssertNudgeStep(box);
                Assert.AreEqual(0f, box.LastNudge.y, 0.001f);
                nudgedY = box.transform.position.y;
                events++;
            }
            box.Landed += OnLanded;
            Traversal.BodiesNudged += OnNudged;
            try
            {
                yield return PlayerThrough(NudgeSource, "Room_B");
                Assert.AreEqual(1, events);
                yield return WaitUntil(() => box.IsGrounded, 3f);
                Assert.IsTrue(box.IsGrounded);
                Assert.Greater(nudgedY - box.transform.position.y, 0.05f);
                Assert.AreEqual(box.Size * 0.5f, box.transform.position.y, 0.02f);
                Assert.AreEqual(1, landings);
                Assert.Greater(box.LastLandingSpeed, 0f);
                Assert.AreEqual(nudges + 1, box.NudgeCount);
                Assert.AreEqual("Room_B", box.Room.RoomId);
            }
            finally
            {
                box.Landed -= OnLanded;
                Traversal.BodiesNudged -= OnNudged;
            }
        }

        [UnityTest]
        public IEnumerator StasisExitBox_BlocksPlayerWithoutPlanningAMove()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Big");
            PlaceBox(box, ExitRestPosition(box));
            yield return WaitUntil(() => box.IsGrounded, 2f);
            Assert.IsTrue(box.IsGrounded);
            box.EnterStasis();
            try
            {
                yield return ApproachNudgeDoor();
                yield return ExpectNudgeBlocked(new[] { box });
                Assert.IsTrue(box.InStasis);
            }
            finally { box.ExitStasis(); }
        }

        [UnityTest]
        public IEnumerator PlayerOccupiesExit_ArrivingBoxStillGetsExitBlocked()
        {
            yield return LoadDoors();
            MovableBody box = Box("Box_Big");
            yield return LineUp(box, NudgeSource);
            Vector3 feet = ExitRestPosition(box);
            feet.y = 0f;
            yield return PlacePlayer(feet);
            Assert.AreEqual("Room_B", RoomName);
            int rejected = 0, nudged = 0;
            void OnRejected(MovableBody body, string source, string target, ObjectTraversalRejection reason)
            {
                if (body != box) return;
                Assert.AreEqual(NudgeSource, source);
                Assert.AreEqual(NudgeExit, target);
                Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, reason);
                rejected++;
            }
            void OnNudged(string socket, IReadOnlyList<MovableBody> bodies) { nudged++; }
            ObjectTraversal.Rejected += OnRejected;
            Traversal.BodiesNudged += OnNudged;
            try
            {
                // The sole player must occupy the destination, so drive the box's public push API at the source.
                float deadline = RobotTime + 4f;
                while (rejected == 0 && RobotTime < deadline)
                {
                    box.TryPush(Graph.FrameOf(NudgeSource).Normal, Time.deltaTime);
                    yield return null;
                }
                Assert.Greater(rejected, 0);
                Assert.AreEqual(ObjectTraversalRejection.ExitBlocked, box.Traversal.LastRejection);
                Assert.AreEqual(0, box.Traversal.TraversalCount);
                Assert.AreEqual("Room_A", box.Room.RoomId);
                Assert.AreEqual(0, box.NudgeCount);
                Assert.AreEqual(0, nudged);
                Assert.AreEqual("Room_B", RoomName);
            }
            finally
            {
                ObjectTraversal.Rejected -= OnRejected;
                Traversal.BodiesNudged -= OnNudged;
            }
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ObjectDoorsLegacyNudgePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Sandbox_Objects_01";

        [UnityTest]
        public IEnumerator LegacyTraversalDisabled_ExitBoxStillRejectsPlayer_WithoutNudging()
        {
            yield return LoadAndSettle();
            Motor.GetComponent<PlayerInputController>().enabled = false;
            Motor.MoveInput = Vector2.zero;
            Assert.IsFalse(Graph.ObjectTraversalEnabled);
            MovableBody box = GameObject.Find("Objects/Box_01").GetComponent<MovableBody>();
            Assert.IsFalse(box.Traversal.Enabled);
            box.EnterStasis();
            box.transform.position = new Vector3(0f, 0.51f, 10.6f);
            box.ExitStasis();
            Physics.SyncTransforms();
            Motor.Teleport(new Vector3(0f, 0f, 2.5f), Quaternion.identity);
            Traversal.ResetState();
            yield return WaitSeconds(0.2f);
            Assert.IsTrue(box.IsGrounded && Motor.IsGrounded);
            Vector3 before = box.transform.position;
            int count = Traversal.TraversalCount, blocked = 0, nudged = 0;
            void OnBlocked(string socket)
            {
                Assert.AreEqual("Socket_R_01", socket);
                for (int axis = 0; axis < 3; axis++)
                    Assert.AreEqual(BitConverter.SingleToInt32Bits(before[axis]),
                        BitConverter.SingleToInt32Bits(box.transform.position[axis]), "legacy position bits");
                Assert.AreEqual(SpatialCue.Reject, Traversal.FeedbackAudio.LastCue);
                blocked++;
            }
            void OnNudged(string socket, IReadOnlyList<MovableBody> bodies) { nudged++; }
            Traversal.Blocked += OnBlocked;
            Traversal.BodiesNudged += OnNudged;
            try
            {
                FaceToward(Graph.FrameOf("Socket_E_01").Center);
                Motor.MoveInput = Vector2.up;
                yield return WaitUntil(() => blocked > 0, 4f);
                Assert.Greater(blocked, 0);
                Assert.AreEqual(count, Traversal.TraversalCount);
                Assert.AreEqual("Room_E", Graph.FindRoomContaining(Motor.transform.position, 0.6f)?.RoomId ?? "(none)"); // blocked player sits in the wall band: PlayerRoom is none by design
                Assert.IsFalse(Traversal.IsTransitioning);
                Assert.AreEqual(before, box.transform.position, "legacy body pose is bit-for-bit untouched");
                Assert.AreEqual(0, box.NudgeCount);
                Assert.AreEqual(Vector3.zero, box.LastNudge);
                Assert.AreEqual(0, nudged);
                Assert.IsEmpty(Traversal.LastNudged);
            }
            finally
            {
                Motor.MoveInput = Vector2.zero;
                Traversal.Blocked -= OnBlocked;
                Traversal.BodiesNudged -= OnNudged;
            }
        }
    }
}
