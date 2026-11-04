using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Prototype_01 data (GDD v1.1 §4.2–4.6, 4.9) and the window extension of the room generator (v1.1 Q7).
    /// </summary>
    public class PrototypeLevelTests
    {
        const string PrototypeJson = LevelSceneGenerator.LevelsFolder + "/Prototype_01.json";
        const float Eps = 1e-3f;

        readonly List<GameObject> m_Created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject go in m_Created) Object.DestroyImmediate(go);
            m_Created.Clear();
        }

        static LevelLayout Level() => LevelLayout.FromJson(File.ReadAllText(PrototypeJson));

        RoomShell Build(string roomId)
        {
            GameObject go = GreyboxRoomBuilder.Build(Level().rooms.Single(r => r.roomId == roomId), default);
            m_Created.Add(go);
            return go.GetComponent<RoomShell>();
        }

        static void Turn(RoomShell room, int direction)
        {
            var tx = RoomRotationTransaction.Begin(room, RotationAxis.X, direction);
            Assert.AreEqual(RotationRejection.None, tx.Rejection);
            tx.Commit();
        }

        static RoomLayout WindowRoom(params WindowLayout[] windows) => new RoomLayout
        {
            roomId = "Room_W",
            size = new Vector3(6f, 4f, 12f),
            ceiling = true,
            windows = windows.ToList(),
        };

        // ---------------------------------------------------------------- level data

        [Test]
        public void Prototype_MatchesTheSection4Layout()
        {
            LevelLayout level = Level();
            Assert.AreEqual("Prototype_01", level.levelId);
            Assert.AreEqual(new Vector3(0f, 0f, -4.5f), level.playerSpawn.position);

            RoomLayout a = level.rooms.Single(r => r.roomId == "Room_A");
            RoomLayout b = level.rooms.Single(r => r.roomId == "Room_B");
            RoomLayout c = level.rooms.Single(r => r.roomId == "Room_C");
            Assert.AreEqual(new Vector3(6f, 4f, 12f), a.size);
            Assert.AreEqual(Vector3.zero, a.position);
            Assert.AreEqual(new Vector3(8f, 8f, 8f), b.size);
            Assert.AreEqual(new Vector3(0f, 0f, 20f), b.position);
            Assert.AreEqual(new Vector3(0f, 4f, 20f), b.CellCenter, "pivot at the volume centre");
            Assert.IsTrue(b.IsRotatable);
            Assert.AreEqual(RotationAxis.X, b.rotation.Axis);
            Assert.AreEqual(new Vector3(8f, 4f, 8f), c.size);
            Assert.AreEqual(new Vector3(9f, 0f, 0f), c.position);

            // A and C face each other across ~1.5 m of void through aligned windows.
            float gap = (c.position.x - c.size.x * 0.5f - c.wallThickness) - (a.size.x * 0.5f + a.wallThickness);
            Assert.AreEqual(1.5f, gap, Eps);
            WindowLayout wa = a.windows.Single(), wc = c.windows.Single();
            Assert.AreEqual(WallSide.East, wa.Side);
            Assert.AreEqual(WallSide.West, wc.Side);
            Assert.AreEqual(wa.offset + a.position.z, wc.offset + c.position.z, Eps, "windows aligned");
            Assert.AreEqual(1f, wa.elevation);
            Assert.AreEqual(3f, wa.width);
            Assert.AreEqual(1.6f, wa.height);

            Assert.AreEqual(1, level.connections.Count);
            Assert.AreEqual("Socket_A_01", level.connections[0].a);
            Assert.AreEqual("Socket_B_01", level.connections[0].b);
            Assert.IsFalse(a.doors.Single().IsReconfigurable, "A_01 Fixed");
            Assert.IsFalse(b.doors.Single(d => d.socketId == "Socket_B_01").IsReconfigurable, "B_01 Fixed");
            Assert.IsTrue(b.doors.Single(d => d.socketId == "Socket_B_02").IsReconfigurable, "B_02 red");
            Assert.IsTrue(c.doors.Single().IsReconfigurable, "C_01 red");
            Assert.AreEqual(WallSide.East, c.doors.Single().Side);

            Assert.IsTrue(level.HasGoal);
            Assert.AreEqual("Room_C", level.goal.roomId);
            Assert.AreEqual(new Vector3(2f, 2f, 2f), level.goal.size);
        }

        /// <summary>v1.1 §4.5: what each pose of Room B does to its two doors.</summary>
        [Test]
        public void RoomB_FourPoses_MatchTheSection45Table()
        {
            RoomShell b = Build("Room_B");

            // 0°: B_02 out of reach in the ceiling; B_01 the way in.
            Assert.AreEqual(DoorClass.CeilingHatch, b.GetDoorFrame("Socket_B_02").Class);
            AssertWall(b, "Socket_B_01", DoorClass.LowWall, 0f);

            // +90° (ceiling rolls north): main solution. B_02 upright at the foot of the north wall, sill 0.15 m
            // (under the 0.3 m step), u turned from −Z to +Y; B_01 now in the ceiling.
            Turn(b, +1);
            AssertWall(b, "Socket_B_02", DoorClass.LowWall, 0.15f);
            Assert.Greater(Vector3.Dot(b.GetDoorFrame("Socket_B_02").Normal, Vector3.forward), 0.999f, "B_02 faces north");
            Assert.Greater(Vector3.Dot(b.GetDoorFrame("Socket_B_02").Up, Vector3.up), 0.999f, "B_02 upright");
            Assert.AreEqual(DoorClass.CeilingHatch, b.GetDoorFrame("Socket_B_01").Class);

            // 180°: alternative. B_02 a floor hatch near the south wall; B_01 high on the north wall.
            Turn(b, +1);
            DoorFrame hatch = b.GetDoorFrame("Socket_B_02");
            Assert.AreEqual(DoorClass.FloorHatch, hatch.Class);
            Assert.AreEqual(17.25f, hatch.Center.z, Eps, "z in [16.15, 18.35]: by the south wall");
            AssertWall(b, "Socket_B_01", DoorClass.HighWall, 5.8f);

            // −90° (= 270°): the trap. B_02 high on the south wall, B_01 a floor hatch near the north.
            Turn(b, +1);
            AssertWall(b, "Socket_B_02", DoorClass.HighWall, 5.65f);
            Assert.Less(b.GetDoorFrame("Socket_B_02").Normal.z, -0.999f, "south wall");
            DoorFrame entrance = b.GetDoorFrame("Socket_B_01");
            Assert.AreEqual(DoorClass.FloorHatch, entrance.Class);
            Assert.AreEqual(22.9f, entrance.Center.z, Eps, "near the north wall");

            Turn(b, +1);
            Assert.AreEqual(0, b.QuarterTurns, "four turns: back at the start");
        }

        static void AssertWall(RoomShell room, string socketId, DoorClass expected, float threshold)
        {
            DoorFrame frame = room.GetDoorFrame(socketId);
            Assert.AreEqual(expected, frame.Class, $"{socketId} at {room.QuarterTurns * 90}°");
            Assert.AreEqual(threshold, frame.Threshold, 0.01f, $"{socketId} threshold at {room.QuarterTurns * 90}°");
        }

        [Test]
        public void ResetPose_ReturnsAnyPoseToTheInitialOne()
        {
            RoomShell b = Build("Room_B");
            Vector3 position = b.transform.position;
            Turn(b, -1);
            Assert.IsTrue(b.ResetPose());
            Assert.AreEqual(0, b.QuarterTurns);
            Assert.AreEqual(Quaternion.identity, b.transform.rotation);
            Assert.AreEqual(position, b.transform.position);
        }

        [Test]
        public void ResetPose_IsRefusedWhileATransactionIsOpen()
        {
            RoomShell b = Build("Room_B");
            var tx = RoomRotationTransaction.Begin(b, RotationAxis.X, +1);
            tx.SetProgress(0.5f);
            Assert.IsFalse(b.ResetPose());
            tx.Rollback();
            Assert.IsTrue(b.ResetPose());
        }

        // ---------------------------------------------------------------- windows

        [Test]
        public void Window_CutsTheWall_WithSillLintelFrameAndGlass()
        {
            RoomLayout room = WindowRoom(new WindowLayout { wall = "East", offset = 0f, elevation = 1f, width = 3f, height = 1.6f });
            List<BoxSpec> boxes = GreyboxRoomSolver.SolveBoxes(room);
            float wallX = 3f + 0.125f;

            BoxSpec glass = boxes.Single(b => b.Part == GreyboxPart.Glass);
            Assert.AreEqual(wallX, glass.Center.x, Eps);
            Assert.AreEqual(1.8f, glass.Center.y, Eps);
            Assert.AreEqual(1.6f, glass.Size.y, Eps);
            Assert.AreEqual(3f, glass.Size.z, Eps);
            Assert.IsTrue(glass.HasCollider, "glass blocks the player");

            Assert.AreEqual(4, boxes.Count(b => b.Part == GreyboxPart.WindowFrame));
            Assert.IsFalse(boxes.Where(b => b.Part == GreyboxPart.WindowFrame).Any(b => !b.HasCollider));

            // No wall box overlaps the opening (window plus frame).
            var hole = new Bounds(new Vector3(wallX, 1.8f, 0f), new Vector3(0.2f, 1.6f + 0.2f - 2 * Eps, 3f + 0.2f - 2 * Eps));
            foreach (BoxSpec wall in boxes.Where(b => b.Part == GreyboxPart.Wall))
                Assert.IsFalse(wall.Bounds.Intersects(hole), $"{wall.Name} covers the window");

            // Below the sill and above the lintel the wall is still there.
            Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.Wall && b.Bounds.Contains(new Vector3(wallX, 0.5f, 0f))), "sill wall");
            Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.Wall && b.Bounds.Contains(new Vector3(wallX, 3.3f, 0f))), "lintel wall");
        }

        [Test]
        public void Window_GlassColliderIsMarkedSeeThrough()
        {
            RoomLayout room = WindowRoom(new WindowLayout { wall = "West", offset = 1f });
            GameObject go = GreyboxRoomBuilder.Build(room, default);
            m_Created.Add(go);
            Transform collision = go.transform.Find(GreyboxRoomBuilder.CollisionName);
            var panes = collision.GetComponentsInChildren<WindowGlass>();
            Assert.AreEqual(1, panes.Length);
            Assert.IsTrue(WindowGlass.Is(panes[0].GetComponent<Collider>()));
        }

        [Test]
        public void Window_Validation_RejectsBadPlacements()
        {
            Assert.Throws<FormatException>(() => WindowRoom(new WindowLayout { wall = "Ceiling" }).Validate(), "walls only");
            Assert.Throws<FormatException>(() => WindowRoom(new WindowLayout { wall = "North", width = 6f }).Validate(), "too wide");
            Assert.Throws<FormatException>(() => WindowRoom(new WindowLayout { wall = "East", elevation = 3f }).Validate(), "above the ceiling");
            Assert.Throws<FormatException>(() => WindowRoom(
                new WindowLayout { wall = "East", offset = 0f }, new WindowLayout { wall = "East", offset = 2f }).Validate(), "overlap");

            RoomLayout withDoor = WindowRoom(new WindowLayout { wall = "North", offset = 0f });
            withDoor.doors.Add(new DoorLayout { socketId = "Socket_W_01", wall = "North", offset = 0f });
            Assert.Throws<FormatException>(() => withDoor.Validate(), "window over a door");

            RoomLayout cube = new RoomLayout
            {
                roomId = "Room_R", size = new Vector3(8f, 8f, 8f), ceiling = true,
                rotation = new RotationLayout { allowedAxes = new List<string> { "X" } },
                windows = new List<WindowLayout> { new WindowLayout { wall = "East" } },
            };
            Assert.Throws<FormatException>(() => cube.Validate(), "§1.3.4: no windows in a rotatable room");
        }

        [Test]
        public void Goal_MustNameANonRotatableRoom()
        {
            LevelLayout level = Level();
            level.goal.roomId = "Room_Z";
            Assert.Throws<FormatException>(() => level.Validate());
            level.goal.roomId = "Room_B";
            Assert.Throws<FormatException>(() => level.Validate(), "goal in a rotating shell");
        }
    }
}
