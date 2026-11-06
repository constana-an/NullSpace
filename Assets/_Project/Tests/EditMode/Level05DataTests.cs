using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S9B frozen contract and Levels_v0.2 §5.2–5.5; layout and pure traversal maths only.</summary>
    public class Level05DataTests
    {
        const float Eps = 1e-3f;
        const float Radius = 0.35f;
        const float Height = 1.8f;
        const float Gravity = 9.81f;
        LevelLayout m_Level;

        [SetUp]
        public void LoadLevel05()
        {
            m_Level = LevelLayout.FromJson(File.ReadAllText(
                LevelSceneGenerator.LevelsFolder + "/Level_05_Recursion.json"));
            Assert.AreEqual("Level_05_Recursion", m_Level.levelId);
        }

        RoomLayout Room(string id) => m_Level.rooms.Single(r => r.roomId == id);

        static void AssertVector(Vector3 expected, Vector3 actual, string message) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), Eps, message);

        DoorFrame Frame(string roomId, string socketId)
        {
            RoomLayout room = Room(roomId);
            DoorLayout door = room.doors.Single(d => d.socketId == socketId);
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).Single(s => s.SocketId == socketId);
            Vector3 center = room.position + socket.Position + socket.Rotation * Vector3.up * (door.height * 0.5f);
            return new DoorFrame(center, socket.Rotation, door.width, door.height,
                room.wallThickness, room.gravity, room.position);
        }

        Bounds Platform() => GreyboxRoomSolver.SolveBoxes(Room("Room_P"))
            .Single(b => b.Name == "Fixture_Ledge_P_01" && b.Part == GreyboxPart.Fixture).Bounds;

        [Test]
        public void RoomAndSocketIds_MatchFrozenContract()
        {
            CollectionAssert.AreEquivalent(new[] { "Room_E", "Room_T", "Room_P" },
                m_Level.rooms.Select(r => r.roomId).ToArray());
            CollectionAssert.AreEquivalent(new[]
            {
                "Socket_E_01", "Socket_E_02", "Socket_T_01", "Socket_T_02", "Socket_T_03", "Socket_P_01", "Socket_P_02"
            }, m_Level.rooms.SelectMany(r => r.doors).Select(d => d.socketId).ToArray());
        }

        [TestCase("Room_E", 8f, 4f, 8f, 0f, 0f)]
        [TestCase("Room_T", 6f, 14f, 6f, 0f, 12f)]
        [TestCase("Room_P", 18f, 16f, 6f, 14f, 0f)]
        public void Rooms_HaveDesignedDimensionsPositionAndGravity(string id, float x, float y, float z, float px, float pz)
        {
            RoomLayout room = Room(id);
            AssertVector(new Vector3(x, y, z), room.size, "interior dimensions");
            AssertVector(new Vector3(px, 0f, pz), room.position, "floor origin");
            AssertVector(Vector3.down, room.gravity, "world gravity direction");
            Assert.IsFalse(room.IsRotatable);
            Assert.IsTrue(room.ceiling);
        }

        [TestCase("Room_E", "Socket_E_01", WallSide.North, 0f, WallSide.Ceiling, DoorKinds.Fixed, 0f)]
        [TestCase("Room_E", "Socket_E_02", WallSide.East, 0f, WallSide.Ceiling, DoorKinds.Fixed, 0f)]
        [TestCase("Room_T", "Socket_T_01", WallSide.South, 0f, WallSide.Ceiling, DoorKinds.Fixed, 0f)]
        [TestCase("Room_T", "Socket_T_02", WallSide.Floor, 0f, WallSide.South, DoorKinds.Reconfigurable, 0f)]
        [TestCase("Room_T", "Socket_T_03", WallSide.Ceiling, 0f, WallSide.South, DoorKinds.Reconfigurable, 0f)]
        [TestCase("Room_P", "Socket_P_01", WallSide.South, -5f, WallSide.Ceiling, DoorKinds.Fixed, 0f)]
        [TestCase("Room_P", "Socket_P_02", WallSide.West, 0f, WallSide.North, DoorKinds.Reconfigurable, 13f)]
        public void SocketTable_MatchesFaceOffsetUpKindAndElevation(string roomId, string id, WallSide face,
            float offset, WallSide up, string kind, float elevation)
        {
            DoorLayout door = Room(roomId).doors.Single(d => d.socketId == id);
            Assert.AreEqual(face, door.Side);
            Assert.AreEqual(offset, door.offset, Eps);
            Assert.AreEqual(elevation, door.elevation, Eps);
            Assert.AreEqual(kind, door.kind);
            Vector3 expectedUp = up == WallSide.Ceiling ? Vector3.up
                : up == WallSide.South ? Vector3.back : Vector3.forward;
            AssertVector(expectedUp, door.LocalUp, "door up");
            DoorFrame frame = Frame(roomId, id);
            AssertVector(expectedUp, frame.Up, "solved frame up");
            bool hatch = face == WallSide.Floor || face == WallSide.Ceiling;
            Assert.AreEqual(hatch, door.IsHatch);
            Assert.AreEqual(face == WallSide.Floor ? DoorCategory.Floor
                : face == WallSide.Ceiling ? DoorCategory.Ceiling : DoorCategory.Wall, frame.Category);
            if (hatch) Assert.AreEqual(0f, door.offsetZ, Eps, "centred hatch");
            else Assert.AreEqual(elevation, frame.Threshold, Eps, "lowest opening edge above floor");
            Assert.IsTrue(door.enabled && door.powered);
        }

        [Test]
        public void InitialConnections_OnlyLinkHubFixedDoors_RedDoorsStartSealed()
        {
            Assert.AreEqual(2, m_Level.connections.Count);
            Assert.IsTrue(m_Level.connections.Any(c =>
                c.a == "Socket_E_01" && c.b == "Socket_T_01" || c.b == "Socket_E_01" && c.a == "Socket_T_01"));
            Assert.IsTrue(m_Level.connections.Any(c =>
                c.a == "Socket_E_02" && c.b == "Socket_P_01" || c.b == "Socket_E_02" && c.a == "Socket_P_01"));
            CollectionAssert.AreEquivalent(new[] { "Socket_E_01", "Socket_E_02" },
                m_Level.rooms.SelectMany(r => r.doors).Where(d => d.discovered).Select(d => d.socketId).ToArray());
        }

        [Test]
        public void LedgeP01_BlockBoundsSpanPlatformFromPitFloorToThreeMetres()
        {
            FixtureLayout ledge = Room("Room_P").fixtures.Single(f => f.id == "Ledge_P_01");
            Assert.IsTrue(ledge.IsBlock);
            Bounds expected = ledge.GetBounds(Room("Room_P"));
            AssertVector(new Vector3(1.8f, 0f, -3f), expected.min, "platform minimum");
            AssertVector(new Vector3(9f, 3f, 3f), expected.max, "platform maximum");
            AssertVector(expected.min, Platform().min, "generated collider minimum");
            AssertVector(expected.max, Platform().max, "generated collider maximum");
        }

        [Test]
        public void Goal_SitsOnPlatformAtDesignedLocalPosition()
        {
            Assert.IsTrue(m_Level.HasGoal);
            Assert.AreEqual("Room_P", m_Level.goal.roomId);
            AssertVector(new Vector3(5f, 3f, 0f), m_Level.goal.center, "goal bottom centre");
            Bounds platform = Platform();
            Assert.AreEqual(platform.max.y, m_Level.goal.center.y, Eps);
            Vector3 half = m_Level.goal.size * 0.5f;
            Assert.GreaterOrEqual(m_Level.goal.center.x - half.x, platform.min.x - Eps);
            Assert.LessOrEqual(m_Level.goal.center.x + half.x, platform.max.x + Eps);
            Assert.GreaterOrEqual(m_Level.goal.center.z - half.z, platform.min.z - Eps);
            Assert.LessOrEqual(m_Level.goal.center.z + half.z, platform.max.z + Eps);
        }

        [Test]
        public void Abilities_EnableScanAndConnect_DisableRotate()
        {
            Assert.IsTrue(m_Level.abilities.scan);
            Assert.IsTrue(m_Level.abilities.connect);
            Assert.IsFalse(m_Level.abilities.rotate);
        }

        [TestCase(4.5f, 4.5f, false)]
        [TestCase(6.46f, 6.46f, false)]
        [TestCase(15f, 8f, true)]
        [TestCase(20f, 8f, true)]
        public void T02ToP02_BallisticRangeRequiresRecursiveFall(float incomingSpeed, float exitSpeed, bool reachesPlatform)
        {
            DoorFrame source = Frame("Room_T", "Socket_T_02"), target = Frame("Room_P", "Socket_P_02");
            var body = new TraversalBody
            {
                Position = source.Center, Velocity = Vector3.down * incomingSpeed,
                Up = Vector3.up, Forward = Vector3.forward, Radius = Radius, Height = Height
            };
            TraversalResult exit = DoorTraversalSolver.Solve(source, target, body);
            Assert.IsFalse(exit.Compatible, "floor hatch to sideways wall redirects velocity");
            Assert.AreEqual(DoorCategory.Wall, exit.ExitCategory);
            Assert.AreEqual(DoorClass.HighWall, target.Class);
            Assert.AreEqual(13f, target.Threshold, Eps);
            Assert.AreEqual(8f, DoorTraversalSolver.WallExitMaxSpeed, Eps, "SYS-25 cap");
            AssertVector(Vector3.right * exitSpeed, exit.Velocity, "eastward horizontal launch, no vertical speed");

            Vector3 feet = exit.Position - Room("Room_P").position - Vector3.up * (Height * 0.5f);
            Assert.AreEqual(-8.5f, feet.x, Eps, "0.5 m inward from the west interior wall");
            Assert.GreaterOrEqual(feet.y, 13f, "feet no lower than the 13 m sill");
            Assert.LessOrEqual(feet.y + Height, target.LowestPoint.y + 2f * target.VerticalHalfExtent + Eps,
                "capsule fits below the top of the sideways opening");
            Bounds platform = Platform();
            // Evaluate when the feet cross the platform top, even for a shot that misses its front face.
            float time = Mathf.Sqrt(2f * (feet.y - platform.max.y) / Gravity);
            Vector3 landing = feet + exit.Velocity * time + Vector3.down * (0.5f * Gravity * time * time);
            Assert.AreEqual(1.43f, time, 0.02f, "§5.4 approximate flight time at g = 9.81, no drag");
            Assert.AreEqual(platform.max.y, landing.y, Eps);
            Assert.That(landing.z, Is.InRange(platform.min.z, platform.max.z));
            if (!reachesPlatform)
            {
                Assert.Less(landing.x, 1.8f, "slow shot is still over the pit at platform height");
            }
            else
            {
                Assert.That(landing.x, Is.InRange(1.8f, 9f), "recursive shot lands on the platform");
                float edgeDistance = Mathf.Min(landing.x - platform.min.x, platform.max.x - landing.x,
                    landing.z - platform.min.z, platform.max.z - landing.z);
                Assert.GreaterOrEqual(edgeDistance, 0.5f, "landing centre is at least 0.5 m from every platform edge");
            }
        }
    }
}
