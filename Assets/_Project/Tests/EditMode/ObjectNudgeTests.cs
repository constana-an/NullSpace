using System.Collections.Generic;
using NullSpace.Puzzles;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class ObjectNudgeTests
    {
        const float Epsilon = 0.0002f;
        // Keep these few physics objects away from any scene open in the Editor.
        static readonly Vector3 Origin = new Vector3(100f, 0f, 100f);
        readonly List<GameObject> m_Objects = new List<GameObject>();
        RoomShell m_Room;
        BoxCollider m_Floor;

        GameObject NewObject(string name)
        {
            var go = new GameObject(name);
            m_Objects.Add(go);
            return go;
        }

        BoxCollider Solid(string name, Vector3 center, Vector3 size)
        {
            GameObject go = NewObject(name);
            go.transform.position = center;
            var collider = go.AddComponent<BoxCollider>();
            collider.size = size;
            return collider;
        }

        void ConfigureRoom(Vector3 size)
        {
            m_Room.Configure(new RoomLayout
            {
                roomId = "NudgeRoom", size = size, gravity = Vector3.down, wallThickness = 0.25f
            }, Origin + Vector3.up * (size.y * 0.5f), null, new List<DoorOpening>());
        }

        [SetUp]
        public void SetUp()
        {
            m_Room = NewObject("NudgeRoom").AddComponent<RoomShell>();
            ConfigureRoom(new Vector3(8f, 4f, 8f));
            m_Floor = Solid("Floor", Origin + Vector3.down * 0.1f, new Vector3(8f, 0.2f, 8f));
        }

        [TearDown]
        public void TearDown()
        {
            for (int i = m_Objects.Count - 1; i >= 0; i--) Object.DestroyImmediate(m_Objects[i]);
            m_Objects.Clear();
            Physics.SyncTransforms();
        }

        MovableBody Body(Vector3 center, float size = 1f, bool grounded = true)
        {
            GameObject go = NewObject("NudgeBox");
            go.transform.position = center;
            var body = go.AddComponent<MovableBody>();
            body.Configure(go.name, size, null);
            go.GetComponent<BoxCollider>().size = Vector3.one * size;
            go.GetComponent<Rigidbody>().isKinematic = true;
            // Room has no public injection API. Set only the containing room; do not invoke lifecycle methods
            // or construct a scene/RoomGraphManager just to exercise the planner's physics queries.
            typeof(MovableBody).GetProperty(nameof(MovableBody.Room)).SetValue(body, m_Room);
            Physics.SyncTransforms();
            if (grounded)
            {
                body.Simulate(1f / 60f);
                Assert.IsTrue(body.IsGrounded, "precondition: box rests on the test floor");
            }
            return body;
        }

        DoorFrame Wall(Vector3 outward) => new DoorFrame(
            Origin + outward * (m_Room.Size.z * 0.5f + 0.125f) + Vector3.up * 1.1f,
            Quaternion.LookRotation(outward, Vector3.up), 2.2f, 2.2f, 0.25f, Vector3.down, Origin);

        DoorFrame Hatch() => new DoorFrame(Origin + Vector3.down * 0.125f,
            Quaternion.LookRotation(Vector3.down, Vector3.forward), 2.2f, 2.2f, 0.25f, Vector3.down, Origin);

        static Vector3 RestingAt(in DoorFrame door, float depth, float size = 1f)
        {
            Vector3 center = door.InnerCenter - door.Normal * depth;
            center.y = size * 0.5f + 0.01f;
            return center;
        }

        static bool Plan(MovableBody body, in DoorFrame door, out Vector3 target)
        {
            DoorTraversalSolver.GetExitBox(door, out Vector3 center, out Vector3 half, out Quaternion rotation);
            Assert.AreEqual(new Vector3(1.1f, 1.1f, 0.5f), half);
            Vector3 before = body.transform.position;
            Quaternion orientation = body.transform.rotation;
            bool grounded = body.IsGrounded, stasis = body.InStasis;
            int nudges = body.NudgeCount, crossings = body.Traversal.TraversalCount;
            Vector3 last = body.LastNudge;
            var disarmed = new List<string>(body.Traversal.Disarmed);
            bool result = body.TryPlanNudge(door, center, half, rotation, out target);
            Assert.AreEqual(before, body.transform.position, "planning never moves the body");
            Assert.AreEqual(orientation, body.transform.rotation);
            Assert.AreEqual(grounded, body.IsGrounded);
            Assert.AreEqual(stasis, body.InStasis);
            Assert.AreEqual(nudges, body.NudgeCount);
            Assert.AreEqual(last, body.LastNudge);
            Assert.AreEqual(crossings, body.Traversal.TraversalCount);
            CollectionAssert.AreEquivalent(disarmed, body.Traversal.Disarmed);
            if (!result) Assert.AreEqual(before, target, "failed planning returns the original position");
            return result;
        }

        static void AssertStep(Vector3 displacement)
        {
            float distance = displacement.magnitude;
            Assert.Greater(distance, 0f);
            Assert.LessOrEqual(distance, ObjectTraversal.MaxNudge + Epsilon);
            Assert.AreEqual(Mathf.Round(distance / ObjectTraversal.NudgeStep),
                distance / ObjectTraversal.NudgeStep, Epsilon);
            Assert.AreEqual(0f, displacement.y, Epsilon, "nudge lies in the gravity-perpendicular plane");
        }

        [Test]
        public void Constants_MatchAutoNudgeContract()
        {
            Assert.AreEqual(0.25f, ObjectTraversal.NudgeStep);
            Assert.AreEqual(1.5f, ObjectTraversal.MaxNudge);
            Assert.AreEqual(0.05f, ObjectTraversal.ExitBoxShrink);
        }

        [TestCase(0f)]
        [TestCase(90f)]
        [TestCase(180f)]
        [TestCase(270f)]
        public void Wall_PurePlanIsOneMetreAlongInwardNormal(float yaw)
        {
            DoorFrame door = Wall(Quaternion.Euler(0f, yaw, 0f) * Vector3.back);
            MovableBody body = Body(RestingAt(door, 0.51f));
            Assert.IsTrue(Plan(body, door, out Vector3 target));
            Assert.Less(Vector3.Distance(-door.Normal, target - body.transform.position), Epsilon);
            AssertStep(target - body.transform.position);
        }

        [Test]
        public void TiltedWallNormal_IsFlattenedIntoGravityPerpendicularPlane()
        {
            var door = new DoorFrame(Origin + new Vector3(0f, 1.1f, -4.125f),
                Quaternion.LookRotation(new Vector3(0f, 0.2f, -1f), Vector3.up),
                2.2f, 2.2f, 0.25f, Vector3.down, Origin);
            Vector3 start = door.InnerCenter + Vector3.forward * 0.51f;
            start.y = 0.26f;
            MovableBody body = Body(start, 0.5f);
            Assert.IsTrue(Plan(body, door, out Vector3 target));
            Assert.Less(Vector3.Distance(Vector3.forward, target - body.transform.position), Epsilon);
            AssertStep(target - body.transform.position);
        }

        [TestCase(0.5f, 0.26f, 1f)]
        [TestCase(0.5f, 0.51f, 0.75f)]
        [TestCase(0.5f, 0.76f, 0.5f)]
        [TestCase(1f, 0.51f, 1f)]
        [TestCase(1f, 0.76f, 0.75f)]
        public void Wall_ChoosesSmallestQuarterMetreThatClearsShrunkExit(float size, float depth, float expected)
        {
            DoorFrame door = Wall(Vector3.back);
            MovableBody body = Body(RestingAt(door, depth, size), size);
            Assert.IsTrue(Plan(body, door, out Vector3 target));
            Vector3 delta = target - body.transform.position;
            Assert.AreEqual(expected, delta.magnitude, Epsilon);
            AssertStep(delta);
            float rear = Vector3.Dot(target - door.InnerCenter, -door.Normal) - size * 0.5f;
            Assert.Greater(rear, 0.95f, "clears the 1 m exit after its 0.05 m shrink");
            Assert.LessOrEqual(rear - ObjectTraversal.NudgeStep, 0.95f,
                "one step less would still intersect the exit");
        }

        [Test]
        public void RoomBoundary_NoRoomWithinMaximumShift_ReturnsFalseWithoutMutation()
        {
            ConfigureRoom(new Vector3(8f, 4f, 1.75f));
            DoorFrame door = Wall(Vector3.back);
            MovableBody body = Body(RestingAt(door, 0.51f));
            Assert.IsFalse(Plan(body, door, out _));
        }

        [Test]
        public void FixedFixture_FreeLandingBeyondThinObstacleStillRejectsSweptPath()
        {
            DoorFrame door = Wall(Vector3.back);
            MovableBody body = Body(RestingAt(door, 0.26f, 0.5f), 0.5f);
            // Its far face precedes the candidate's rear face: only a sweep catches this thin obstruction.
            BoxCollider obstacle = Solid("FixedFixture", Origin + new Vector3(0f, 0.5f, -3.25f),
                new Vector3(2f, 1f, 0.02f));
            Physics.SyncTransforms();
            Assert.IsFalse(obstacle.bounds.Intersects(body.GetComponent<BoxCollider>().bounds));
            Assert.IsFalse(obstacle.bounds.Intersects(new Bounds(body.transform.position + Vector3.forward,
                Vector3.one * body.Size)), "precondition: the minimum landing itself is free");
            Assert.IsFalse(Plan(body, door, out _));
            Assert.AreEqual(Origin + new Vector3(0f, 0.5f, -3.25f), obstacle.transform.position);
        }

        [Test]
        public void TwoBoxes_SequentialPlansAndAppliesLeaveDisjointLandings()
        {
            DoorFrame door = Wall(Vector3.back);
            Vector3 center = RestingAt(door, 0.51f, 0.5f);
            MovableBody first = Body(center + door.Right * 0.3f, 0.5f);
            MovableBody second = Body(center - door.Right * 0.3f, 0.5f);
            Assert.IsTrue(Plan(first, door, out Vector3 a));
            first.ApplyNudge(a);
            Assert.IsTrue(Plan(second, door, out Vector3 b));
            second.ApplyNudge(b);
            Assert.IsFalse(first.GetComponent<BoxCollider>().bounds.Intersects(second.GetComponent<BoxCollider>().bounds));
            Assert.AreEqual(1, first.NudgeCount);
            Assert.AreEqual(1, second.NudgeCount);
            AssertStep(first.LastNudge);
            AssertStep(second.LastNudge);
        }

        [Test]
        public void BoxAlreadyMovedIntoSameLane_BlocksNextPlan()
        {
            DoorFrame door = Wall(Vector3.back);
            MovableBody front = Body(RestingAt(door, 0.8f, 0.5f), 0.5f);
            MovableBody rear = Body(RestingAt(door, 0.26f, 0.5f), 0.5f);
            Assert.IsTrue(Plan(front, door, out Vector3 target));
            front.ApplyNudge(target);
            Assert.IsFalse(Plan(rear, door, out _), "the earlier landing obstructs the next swept path");
            Assert.AreEqual(target, front.transform.position);
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void Hatch_TriesUpThenNegativeUpThenRightThenNegativeRight(int blockedDirections)
        {
            DoorFrame door = Hatch();
            MovableBody body = Body(Origin + Vector3.up * 0.6f, 0.5f, grounded: false);
            Vector3[] directions = { door.Up, -door.Up, door.Right, -door.Right };
            for (int i = 0; i < blockedDirections; i++)
                Solid("BlockedHatchSide", body.transform.position + directions[i] * 0.8f, Vector3.one * 0.2f);
            Physics.SyncTransforms();
            Assert.IsTrue(Plan(body, door, out Vector3 target));
            Assert.Less(Vector3.Distance(directions[blockedDirections] * 1.5f, target - body.transform.position), Epsilon);
            AssertStep(target - body.transform.position);
        }

        [TestCase(true)]
        [TestCase(false)]
        public void GroundedHatchBox_RejectsUnsupportedLandingOverOpenFloor(bool safeOppositeSide)
        {
            m_Floor.enabled = false;
            Solid("InitialSupport", Origin + Vector3.down * 0.1f, new Vector3(0.6f, 0.2f, 0.6f));
            // No slab/collider at +up: an open floor hatch under the otherwise clear first candidate.
            if (safeOppositeSide)
                Solid("OppositeSupport", Origin + new Vector3(0f, -0.1f, -1.5f), new Vector3(0.6f, 0.2f, 0.6f));
            MovableBody body = Body(Origin + Vector3.up * 0.26f, 0.5f);
            // Enable the actual open-hatch clamp path. Without a graph, this would only test the floor cast
            // and miss a regression that mistakenly treats the room boundary as support over an open hatch.
            var layout = new RoomLayout
            {
                roomId = "NudgeRoom", size = m_Room.Size, gravity = Vector3.down, wallThickness = 0.25f
            };
            var openings = new List<DoorOpening>();
            Vector3[] sides = { Vector3.forward, Vector3.back, Vector3.right, Vector3.left };
            for (int i = 0; i < sides.Length; i++)
            {
                string id = "OpenHatch_" + i;
                layout.doors.Add(new DoorLayout { socketId = id, wall = "Floor" });
                Transform socket = NewObject(id).transform;
                socket.SetPositionAndRotation(Origin + sides[i] * 1.5f + Vector3.down * 0.125f
                    - Vector3.forward * 1.1f, Quaternion.LookRotation(Vector3.down, Vector3.forward));
                openings.Add(new DoorOpening { socketId = id, socket = socket, width = 2.2f, height = 2.2f });
            }
            var level = new LevelLayout { objectTraversal = true };
            level.rooms.Add(layout);
            level.connections.Add(new ConnectionLayout { a = "OpenHatch_0", b = "OpenHatch_1" });
            level.connections.Add(new ConnectionLayout { a = "OpenHatch_2", b = "OpenHatch_3" });
            var graph = NewObject("NudgeGraph").AddComponent<RoomGraphManager>();
            typeof(RoomGraphManager).GetProperty(nameof(RoomGraphManager.Graph)).SetValue(graph, RoomGraph.FromLayout(level));
            typeof(RoomGraphManager).GetProperty(nameof(RoomGraphManager.ObjectTraversalEnabled)).SetValue(graph, true);
            m_Room.Configure(layout, Origin + Vector3.up * 2f, null, openings);
            body.Graph = graph;
            Assert.IsTrue(body.Traversal.Enabled);
            foreach (DoorOpening opening in openings) Assert.IsTrue(body.Traversal.IsOpen(opening.socketId));
            Physics.SyncTransforms();
            DoorFrame door = Hatch();
            Assert.AreEqual(safeOppositeSide, Plan(body, door, out Vector3 target));
            if (safeOppositeSide)
            {
                Assert.Less(Vector3.Distance(-door.Up * 1.5f, target - body.transform.position), Epsilon);
                AssertStep(target - body.transform.position);
            }
        }

        [Test]
        public void StasisBox_CannotPlanOrChangeState()
        {
            DoorFrame door = Wall(Vector3.back);
            MovableBody body = Body(RestingAt(door, 0.51f));
            body.EnterStasis();
            Assert.IsFalse(Plan(body, door, out _));
            Assert.IsTrue(body.InStasis);
        }
    }
}
