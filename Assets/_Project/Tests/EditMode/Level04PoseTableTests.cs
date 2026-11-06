using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Levels_v0.2 §4.6, using only layout data and geometry maths; no scene or GameObjects.</summary>
    public class Level04PoseTableTests
    {
        const float Skin = 0.01f;
        RoomLayout m_Room;

        [SetUp]
        public void LoadLevel04()
        {
            var level = LevelLayout.FromJson(File.ReadAllText(
                LevelSceneGenerator.LevelsFolder + "/Level_04_Gravity.json"));
            Assert.AreEqual("Level_04_Gravity", level.levelId);
            m_Room = level.rooms.Single(r => r.roomId == "Room_R");
            AssertVector(new Vector3(0f, 0f, 14f), m_Room.position, "room origin");
            AssertVector(Vector3.one * 8f, m_Room.size, "rotation cube");
            AssertVector(Vector3.down, m_Room.gravity, "cell gravity");
            Assert.AreEqual(RotationAxis.X, m_Room.rotation.Axis);
            Assert.AreEqual(0, m_Room.rotation.initialQuarterTurns);
        }

        static Quaternion Pose(int turns)
        {
            Quaternion rotation = Quaternion.identity;
            for (int i = 0; i < RoomRotationMath.WrapQuarterTurns(turns); i++)
                rotation = RoomRotationMath.QuarterTurn(RotationAxis.X, +1) * rotation;
            return RoomRotationMath.SnapToAxisAligned(rotation);
        }

        Vector3 WorldPoint(Vector3 local, Quaternion pose) =>
            RoomRotationMath.RootPositionFor(m_Room.CellCenter, m_Room.LocalPivot, pose) + pose * local;

        DoorFrame Door(string id, Quaternion pose)
        {
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(m_Room).Single(s => s.SocketId == id);
            DoorLayout door = m_Room.doors.Single(d => d.socketId == id);
            Vector3 center = socket.Position + socket.Rotation * Vector3.up * (door.height * 0.5f);
            return new DoorFrame(WorldPoint(center, pose), pose * socket.Rotation,
                door.width, door.height, m_Room.wallThickness, m_Room.gravity, m_Room.position);
        }

        [TestCase(0, DoorClass.LowWall, 0f, DoorClass.CeilingHatch, 8.125f, WallSide.South, WallSide.Ceiling)]
        [TestCase(1, DoorClass.CeilingHatch, 8.125f, DoorClass.LowWall, 0.15f, WallSide.Ceiling, WallSide.North)]
        [TestCase(2, DoorClass.HighWall, 5.8f, DoorClass.FloorHatch, -0.125f, WallSide.North, WallSide.Floor)]
        [TestCase(-1, DoorClass.FloorHatch, -0.125f, DoorClass.HighWall, 5.65f, WallSide.Floor, WallSide.South)]
        public void Doors_FollowFourPoseTable(int turns, DoorClass r01Class, float r01Threshold,
            DoorClass r02Class, float r02Threshold, WallSide r01Face, WallSide r02Face)
        {
            Quaternion pose = Pose(turns);
            DoorFrame r01 = Door("Socket_R_01", pose), r02 = Door("Socket_R_02", pose);
            Assert.AreEqual(r01Class, r01.Class, "R_01 class");
            Assert.AreEqual(r02Class, r02.Class, "R_02 class");
            Assert.AreEqual(r01Threshold, r01.Threshold, Skin, "R_01 threshold");
            Assert.AreEqual(r02Threshold, r02.Threshold, Skin, "R_02 threshold");
            Assert.AreEqual(0f, (r01.Center - m_Room.position).x, Skin, "R_01 centred across the face");
            Assert.AreEqual(0f, (r02.Center - m_Room.position).x, Skin, "R_02 centred across the face");
            AssertVector(Normal(r01Face), r01.Normal, "R_01 face");
            AssertVector(Normal(r02Face), r02.Normal, "R_02 face");
            if (turns == 0 || turns == 1)
            {
                DoorFrame hatch = turns == 0 ? r02 : r01;
                Assert.AreEqual(turns == 0 ? 2.75f : -2.9f,
                    (hatch.InnerCenter - m_Room.position).z, Skin, "ceiling hatch north/south position");
            }
            else
            {
                DoorFrame hatch = turns == 2 ? r02 : r01;
                Assert.AreEqual(turns == 2 ? -2.75f : 2.9f,
                    (hatch.InnerCenter - m_Room.position).z, Skin, "floor hatch south/north position");
            }
        }

        [TestCase(0, WallSide.North, WallSide.Floor, 2f, 4f, 0.3f, -0.5f)]
        [TestCase(1, WallSide.Floor, WallSide.South, 0f, -2f, 4.5f, -3.7f)]
        [TestCase(2, WallSide.South, WallSide.Ceiling, 6f, -4f, 7.7f, 0.5f)]
        [TestCase(-1, WallSide.Ceiling, WallSide.North, 8f, 2f, 3.5f, 3.7f)]
        public void Fixtures_FollowFourPoseTable(int turns, WallSide trayFace, WallSide ridgeFace,
            float trayY, float trayZ, float ridgeY, float ridgeZ)
        {
            Quaternion pose = Pose(turns);
            FixtureLayout tray = m_Room.fixtures.Single(f => f.id == "Tray_R_01");
            var geometry = GreyboxRoomSolver.GetTrayGeometry(m_Room, tray);
            AssertVector(Normal(trayFace), pose * -geometry.InwardNormal, "tray mounting face");
            AssertVector(new Vector3(1.5f, trayY, trayZ),
                WorldPoint(geometry.InnerCenter, pose) - m_Room.position, "tray inner centre");

            var boxes = GreyboxRoomSolver.SolveBoxes(m_Room);
            BoxSpec ridge = boxes.Single(b => b.Name == "Fixture_Ridge_R_01");
            AssertVector(Normal(ridgeFace), pose * Vector3.down, "ridge mounting face");
            AssertVector(new Vector3(0f, ridgeY, ridgeZ),
                WorldPoint(ridge.Center, pose) - m_Room.position, "ridge centre");
            AssertVector(new Vector3(8f, 0.6f, 0.3f), ridge.Size, "ridge dimensions");
            Assert.AreEqual(4, boxes.Count(b => b.Part == GreyboxPart.Fixture && b.Name.StartsWith("Fixture_Tray_R_01_")));
        }

        [Test]
        public void Plus90_TrayRimsEncloseTheSpecifiedFloorOpening()
        {
            Quaternion pose = Pose(1);
            var bars = GreyboxRoomSolver.SolveBoxes(m_Room)
                .Where(b => b.Part == GreyboxPart.Fixture && b.Name.StartsWith("Fixture_Tray_R_01_"))
                .ToDictionary(b => b.Name, b => RotatedBounds(b, pose));
            Assert.AreEqual(4, bars.Count);
            Bounds left = bars["Fixture_Tray_R_01_Left"], right = bars["Fixture_Tray_R_01_Right"];
            // At +90 the north wall becomes the floor and its upper bar (Top) lands on the north side of the opening.
            Bounds south = bars["Fixture_Tray_R_01_Bottom"], north = bars["Fixture_Tray_R_01_Top"];
            // Coordinates relative to the unrotated room origin: world z = 14 + [-2.8, -1.2].
            Assert.AreEqual(0.7f, left.max.x, Skin, "inner west edge");
            Assert.AreEqual(2.3f, right.min.x, Skin, "inner east edge");
            Assert.AreEqual(-2.8f, south.max.z, Skin, "inner south edge");
            Assert.AreEqual(-1.2f, north.min.z, Skin, "inner north edge");
            foreach (Bounds bar in bars.Values)
            {
                Assert.AreEqual(0f, bar.min.y, Skin, "rim on the world floor");
                Assert.AreEqual(0.6f, bar.max.y, Skin, "rim too high for a box to step over");
            }
        }

        Bounds RotatedBounds(BoxSpec box, Quaternion pose)
        {
            Bounds bounds = default;
            bool first = true;
            for (int x = -1; x <= 1; x += 2)
            for (int y = -1; y <= 1; y += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                Vector3 corner = box.Center + box.Rotation * Vector3.Scale(box.Size * 0.5f, new Vector3(x, y, z));
                Vector3 point = WorldPoint(corner, pose) - m_Room.position;
                if (first) { bounds = new Bounds(point, Vector3.zero); first = false; }
                else bounds.Encapsulate(point);
            }
            return bounds;
        }

        static Vector3 Normal(WallSide side)
        {
            switch (side)
            {
                case WallSide.North: return Vector3.forward;
                case WallSide.South: return Vector3.back;
                case WallSide.Floor: return Vector3.down;
                case WallSide.Ceiling: return Vector3.up;
                default: throw new AssertionException("Unexpected face " + side);
            }
        }

        static void AssertVector(Vector3 expected, Vector3 actual, string message) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), Skin, message);
    }
}
