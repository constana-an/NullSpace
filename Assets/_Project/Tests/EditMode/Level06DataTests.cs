using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S10B frozen data contract, Levels_v0.2 §6.2–6.5 / §6.7 / §6.10; no scenes.</summary>
    public class Level06DataTests
    {
        const float Eps = 1e-3f;
        LevelLayout m_Level;

        [SetUp]
        public void LoadLevel06()
        {
            m_Level = LevelLayout.FromJson(File.ReadAllText(
                LevelSceneGenerator.LevelsFolder + "/Level_06_Outside.json"));
            Assert.AreEqual("Level_06_Outside", m_Level.levelId);
        }

        RoomLayout Room(string id) => m_Level.rooms.Single(r => r.roomId == id);
        FixtureLayout Tray => Room("Room_Z").fixtures.Single(f => f.id == "Tray_Z_01");

        static void AssertVector(Vector3 expected, Vector3 actual, string message) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), Eps, message);

        static Quaternion Pose(int turns)
        {
            Quaternion pose = Quaternion.identity;
            for (int i = 0; i < RoomRotationMath.WrapQuarterTurns(turns); i++)
                pose = RoomRotationMath.QuarterTurn(RotationAxis.X, 1) * pose;
            return RoomRotationMath.SnapToAxisAligned(pose);
        }

        DoorFrame Frame(string roomId, string socketId, int turns = 0)
        {
            RoomLayout room = Room(roomId);
            DoorLayout door = room.doors.Single(d => d.socketId == socketId);
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).Single(s => s.SocketId == socketId);
            Quaternion pose = Pose(turns);
            Vector3 root = RoomRotationMath.RootPositionFor(room.CellCenter, room.LocalPivot, pose);
            Vector3 center = root + pose * (socket.Position + socket.Rotation * Vector3.up * (door.height * 0.5f));
            Vector3 g = room.gravity.normalized;
            Vector3 half = room.size * 0.5f;
            float extent = Mathf.Abs(g.x) * half.x + Mathf.Abs(g.y) * half.y + Mathf.Abs(g.z) * half.z;
            Vector3 floor = room.CellCenter + g * extent;
            return new DoorFrame(center, pose * socket.Rotation, door.width, door.height,
                room.wallThickness, room.gravity, floor);
        }

        [Test]
        public void Ids_MatchAllRoomsSocketsFixturesPlatesAndObjects()
        {
            // Room_FY: the ch1 finale's copy of 1-02's yard on the roof (Ch1_Wing_Impossible_Beats_v0.1 §3).
            CollectionAssert.AreEquivalent(new[] { "Room_H", "Room_Z", "Room_V", "Room_O", "Room_FY" },
                m_Level.rooms.Select(r => r.roomId));
            CollectionAssert.AreEquivalent(new[] { "Socket_H_01", "Socket_Z_01", "Socket_Z_02", "Socket_Z_03",
                "Socket_Z_04", "Socket_V_01", "Socket_O_01", "Socket_O_02" }, m_Level.rooms.SelectMany(r => r.doors).Select(d => d.socketId));
            CollectionAssert.AreEquivalent(new[] { "Tray_Z_01" },
                m_Level.rooms.Where(r => r.roomId != "Room_FY").SelectMany(r => r.fixtures).Select(f => f.id));
            CollectionAssert.AreEquivalent(new[] { "Plate_Z_01" },
                m_Level.rooms.SelectMany(r => r.fixtures).Where(f => f.HasPlate).Select(f => f.plate.id));
            CollectionAssert.AreEquivalent(new[] { "Box_01" }, m_Level.objects.Select(o => o.id));
        }

        [TestCase("Room_H", 8f, 4f, 8f, 0f, 0f, 0f)]
        [TestCase("Room_Z", 8f, 8f, 8f, -40f, 0f, 0f)]
        [TestCase("Room_V", 6f, 4f, 6f, 9f, 0f, 0f)]
        [TestCase("Room_O", 6f, 30f, 24f, 5f, -8f, 18f)]
        public void Rooms_UseDesignedDimensionsOriginsGravityAndRotation(string id,
            float x, float y, float z, float px, float py, float pz)
        {
            RoomLayout room = Room(id);
            AssertVector(new Vector3(x, y, z), room.size, "interior dimensions");
            AssertVector(new Vector3(px, py, pz), room.position, "unrotated origin");
            AssertVector(id == "Room_O" ? Vector3.left : Vector3.down, room.gravity, "world gravity");
            Assert.AreEqual(id == "Room_O", room.IsExterior);
            Assert.AreEqual(id == "Room_Z", room.IsRotatable);
            if (room.IsRotatable)
            {
                CollectionAssert.AreEqual(new[] { "X" }, room.rotation.allowedAxes);
                Assert.AreEqual(0, room.rotation.initialQuarterTurns);
                Assert.IsTrue(room.ceiling);
            }
            if (room.IsExterior)
            {
                Assert.IsFalse(room.ceiling);
                Assert.IsEmpty(room.windows);
            }
        }

        [TestCase("Room_H", "Socket_H_01", "North", 0f, 0f, "Ceiling", DoorKinds.Fixed)]
        [TestCase("Room_Z", "Socket_Z_01", "South", 0f, 0f, "Ceiling", DoorKinds.Fixed)]
        [TestCase("Room_Z", "Socket_Z_02", "North", 0f, 2.9f, "Ceiling", DoorKinds.Reconfigurable)]
        [TestCase("Room_Z", "Socket_Z_03", "Ceiling", 0f, 0f, "South", DoorKinds.Reconfigurable)]
        [TestCase("Room_Z", "Socket_Z_04", "South", 0f, 2.9f, "Ceiling", DoorKinds.Reconfigurable)]
        [TestCase("Room_V", "Socket_V_01", "East", 0f, 0f, "Ceiling", DoorKinds.Reconfigurable)]
        [TestCase("Room_O", "Socket_O_01", "North", -1.9f, 8.9f, "East", DoorKinds.Reconfigurable)]
        public void SocketTable_MatchesDesignedFacesOffsetsElevationsAndUp(string roomId, string socketId,
            string face, float offset, float elevation, string up, string kind)
        {
            RoomLayout room = Room(roomId);
            DoorLayout door = room.doors.Single(d => d.socketId == socketId);
            Assert.AreEqual(face, door.Side.ToString());
            Assert.AreEqual(offset, door.offset, Eps);
            Assert.AreEqual(elevation, door.elevation, Eps);
            Assert.AreEqual(0f, door.offsetZ, Eps, "hatch stays at the face centre");
            Vector3 expectedUp = up == "South" ? Vector3.back : up == "East" ? Vector3.right : Vector3.up;
            AssertVector(expectedUp, door.LocalUp, "door up");
            AssertVector(expectedUp, Frame(roomId, socketId).Up, "solved socket up");
            Assert.AreEqual(kind, door.kind);
            Assert.AreEqual(2.2f, door.width, Eps);
            Assert.AreEqual(2.2f, door.height, Eps);
            Assert.IsTrue(door.enabled);
            Assert.AreEqual(socketId != "Socket_O_01", door.powered);
        }

        [Test]
        public void OutsideDoor_IsSidewaysLowWallAtTheFacadeAndStartsPoweredOffByRemotePlate()
        {
            DoorFrame frame = Frame("Room_O", "Socket_O_01");
            AssertVector(new Vector3(3.1f, 2f, 30f), frame.InnerCenter, "opening centre on inner boundary");
            Assert.AreEqual(DoorClass.LowWall, frame.Class);
            Assert.AreEqual(0f, frame.Threshold, Eps);
            AssertVector(Vector3.right, frame.Up, "sideways up = external player up");
            Assert.IsFalse(Room("Room_O").doors.Single(d => d.socketId == "Socket_O_01").powered);
            Assert.IsTrue(Tray.HasPlate);
            Assert.AreEqual("Plate_Z_01", Tray.plate.id);
            CollectionAssert.AreEqual(new[] { "Socket_O_01" }, Tray.plate.powers);
        }

        [Test]
        public void InitialConnection_OnlyLinksH01AndZ01_AllRedDoorsAreSealed()
        {
            Assert.AreEqual(2, m_Level.connections.Count);
            ConnectionLayout link = m_Level.connections.Single(c => c.a == "Socket_H_01" || c.b == "Socket_H_01");
            CollectionAssert.AreEquivalent(new[] { "Socket_H_01", "Socket_Z_01" }, new[] { link.a, link.b });
            ConnectionLayout roof = m_Level.connections.Single(c => c.a == "Socket_O_02" || c.b == "Socket_O_02");
            CollectionAssert.AreEquivalent(new[] { "Socket_O_02", "Socket_FY_05" }, new[] { roof.a, roof.b },
                "the facade's top door opens at the garden gate, facing the shed (1-02's #18 frame; playtest v2 #1)");
            Assert.IsFalse(Room("Room_O").doors.Single(d => d.socketId == "Socket_O_01").discovered, "O_01 must be discovered through V's north window");
        }

        [Test]
        public void TrayPlateAndBox_UseSpecifiedLocalCoordinatesAndDimensions()
        {
            Assert.IsTrue(Tray.IsTray);
            Assert.AreEqual(WallSide.Ceiling, Tray.FaceSide);
            // 2026-12-02 merge (Ch1_Redo_Proposal §6): a flat tray, the box starts in V and goes through V_01
            Assert.AreEqual(0f, Tray.center.x, Eps);
            Assert.AreEqual(-3.1f, Tray.center.z, Eps);
            Assert.AreEqual(1.6f, Tray.inner, Eps);
            Assert.AreEqual(0.1f, Tray.rim, Eps);
            Assert.AreEqual(0.02f, Tray.depth, Eps);
            Assert.IsTrue(m_Level.objectTraversal, "the merged chapter's finale sends the box through a door");
            ObjectLayout box = m_Level.objects.Single();
            Assert.AreEqual("Box", box.type);
            Assert.AreEqual("Room_V", box.roomId);
            AssertVector(new Vector3(-1f, 0f, -1.6f), box.position, "box bottom centre");
            Assert.AreEqual(1f, box.size, Eps);
        }

        [Test]
        public void Goal_EndsTheGameInTheRoofYard_BesideTheShed_AndAllAbilitiesAreEnabled()
        {
            // Ch1 finale (Ch1_Wing_Impossible_Beats_v0.1 §3): the facade's top door opens at the back of 1-02's shed, in a
            // copy of its yard standing on the building's roof (roof = top of the facade cell, y 22.25); EXIT beside the shed.
            Assert.IsTrue(m_Level.HasGoal);
            Assert.IsTrue(m_Level.goal.ending);
            Assert.AreEqual("Room_FY", m_Level.goal.roomId);
            RoomLayout yard = Room("Room_FY");
            Assert.IsTrue(yard.IsExterior);
            AssertVector(Vector3.down, yard.gravity, "the yard has ordinary gravity");
            Assert.GreaterOrEqual(yard.position.y, Room("Room_O").position.y + Room("Room_O").size.y + Room("Room_O").wallThickness,
                "the yard stands on the roof");
            DoorLayout top = Room("Room_O").doors.Single(d => d.socketId == "Socket_O_02");
            Assert.AreEqual("South", top.Side.ToString(), "exterior rooms take wall doors only: the top door is on the facade's south edge");
            AssertVector(Vector3.right, top.LocalUp, "upright for the player on the facade");
            // Ch1 playtest v2 F-1 (2026-12-10): out of the gate (x 8, z 3.4) the shed is over the railing; the EXIT pad
            // is in front of the shed's south door (1-02's opening spot), >= 8 m away past the railing's south end, so
            // the player has seconds in the yard (Level06Autoplay checks >= 3 s and that the shed's door is seen).
            Vector3 gate = new Vector3(8f, 0f, 3.4f), pad = m_Level.goal.center;
            Assert.GreaterOrEqual(Vector3.Distance(pad, gate), 8f, "EXIT at least 8 m from the gate");
            Assert.Less(pad.z, -1.7f - 3f, "south of the shed, in front of its south door");
            Assert.Less(Mathf.Abs(pad.x), 1.5f, "on the shed's south door axis");
            FixtureLayout rail = yard.fixtures.Single(f => f.id == "Garden_Rail_W");
            Assert.IsFalse(yard.fixtures.Any(f => f.id == "Garden_Fence_S" || f.id == "Garden_Rail_S"),
                "the garden's south side is open (the way out of the garden)");
            Vector3 corner = NullSpace.Puzzles.Level06Autoplay.YardRoute[0] - yard.position; // the robots' way round
            Assert.Less(corner.z, rail.center.z - rail.size.z * 0.5f - 0.6f, "the robots' waypoint clears the railing's south end");
            Assert.Greater(corner.x, rail.center.x + 0.6f, "the robots' waypoint is still on the garden side");
            Assert.IsTrue(m_Level.abilities.scan);
            Assert.IsTrue(m_Level.abilities.rotate);
            Assert.IsTrue(m_Level.abilities.connect);
        }

        [TestCase(0, new[] { "Socket_Z_01" })]
        [TestCase(1, new[] { "Socket_Z_02" })]
        [TestCase(2, new[] { "Socket_Z_03" })]
        [TestCase(-1, new[] { "Socket_Z_01", "Socket_Z_04" })]
        public void FourPoseTable_OnlySpecifiedDoorsAllowDeparture(int turns, string[] expected)
        {
            var departure = Room("Room_Z").doors.Where(d =>
            {
                DoorClass kind = Frame("Room_Z", d.socketId, turns).Class;
                return kind == DoorClass.LowWall || kind == DoorClass.FloorHatch;
            }).Select(d => d.socketId).ToArray();
            CollectionAssert.AreEquivalent(expected, departure, "Levels_v0.2 §6.4");
        }

        // 2026-12-02 merge: the flat tray hangs at ceiling (0, -3.1) and is fed by a box pushed through V_01
        [TestCase(0, 0f, 1f, 0f, 8f, -3.1f)]
        [TestCase(1, 0f, 0f, 1f, 7.1f, 4f)]
        [TestCase(2, 0f, -1f, 0f, 0f, 3.1f)]
        [TestCase(-1, 0f, 0f, -1f, 0.9f, -4f)]
        public void FourPoseTable_TrayOnlyRestsOnTheFloorAt180(int turns,
            float nx, float ny, float nz, float y, float z)
        {
            RoomLayout room = Room("Room_Z");
            var g = GreyboxRoomSolver.GetTrayGeometry(room, Tray);
            Quaternion pose = Pose(turns);
            Vector3 root = RoomRotationMath.RootPositionFor(room.CellCenter, room.LocalPivot, pose);
            Vector3 outward = pose * -g.InwardNormal;
            AssertVector(new Vector3(nx, ny, nz), outward, "mounting face in world axes");
            AssertVector(new Vector3(0f, y, z), root + pose * g.InnerCenter - room.position,
                "inner centre relative to Z origin");
            Assert.AreEqual(turns == 2, Vector3.Dot(outward, room.gravity.normalized) > 0.999f);
        }

        [Test]
        public void Trap1_Z02IsReachableWhileOutsideIsOffline_AndUnreachableWhenTrayLands()
        {
            Assert.AreEqual(DoorClass.FloorHatch, Frame("Room_Z", "Socket_Z_02", 1).Class);
            Assert.IsFalse(Room("Room_O").doors.Single(d => d.socketId == "Socket_O_01").powered);
            Assert.AreEqual(DoorClass.HighWall, Frame("Room_Z", "Socket_Z_02", 2).Class);
            Assert.AreEqual(DoorClass.FloorHatch, Frame("Room_Z", "Socket_Z_03", 2).Class);
        }

        [Test]
        public void Windows_AlignHallAndViewroom_AndNorthWindowHasTheDesignedSize()
        {
            RoomLayout hall = Room("Room_H"), view = Room("Room_V");
            Assert.AreEqual(1, hall.windows.Count);
            Assert.AreEqual(2, view.windows.Count);
            WindowLayout east = hall.windows.Single(w => w.Side == WallSide.East);
            WindowLayout west = view.windows.Single(w => w.Side == WallSide.West);
            WindowLayout north = view.windows.Single(w => w.Side == WallSide.North);
            Assert.AreEqual(0f, east.offset, Eps);
            Assert.AreEqual(0f, west.offset, Eps);
            Assert.AreEqual(0f, north.offset, Eps);
            Assert.AreEqual(0.8f, north.elevation, Eps);
            Assert.AreEqual(3f, north.width, Eps);
            Assert.AreEqual(2.4f, north.height, Eps);
        }

        // These LOS checks use only clear window rectangles and the solver's structural AABBs.
        // Glass is deliberately excluded: it blocks bodies but not gaze discovery.
        static Bounds WindowRectangle(RoomLayout room, WindowLayout window)
        {
            bool north = window.Side == WallSide.North;
            Assert.IsTrue(north || window.Side == WallSide.East || window.Side == WallSide.West);
            float plane = north ? room.size.z * 0.5f + room.wallThickness * 0.5f
                : (window.Side == WallSide.East ? 1f : -1f) * (room.size.x * 0.5f + room.wallThickness * 0.5f);
            Vector3 c = north ? new Vector3(window.offset, window.elevation + window.height * 0.5f, plane)
                : new Vector3(plane, window.elevation + window.height * 0.5f, window.offset);
            return new Bounds(room.position + c, north
                ? new Vector3(window.width, window.height, 0f) : new Vector3(0f, window.height, window.width));
        }

        static bool CrossesWindow(Vector3 start, Vector3 end, Bounds rectangle, int normalAxis)
        {
            float delta = end[normalAxis] - start[normalAxis];
            if (Mathf.Abs(delta) < Eps) return false;
            float t = (rectangle.center[normalAxis] - start[normalAxis]) / delta;
            if (t <= 0f || t >= 1f) return false;
            Vector3 p = Vector3.Lerp(start, end, t);
            for (int axis = 0; axis < 3; axis++)
                if (axis != normalAxis && (p[axis] < rectangle.min[axis] - Eps || p[axis] > rectangle.max[axis] + Eps))
                    return false;
            return true;
        }

        void AssertClearOfHallAndViewroomWalls(Vector3 start, Vector3 end)
        {
            Vector3 delta = end - start;
            var ray = new Ray(start, delta.normalized);
            foreach (RoomLayout room in new[] { Room("Room_H"), Room("Room_V") })
            foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(room).Where(b => b.Part == GreyboxPart.Wall
                || b.Part == GreyboxPart.Floor || b.Part == GreyboxPart.Ceiling || b.Part == GreyboxPart.WindowFrame
                || b.Part == GreyboxPart.DoorFrame || b.Part == GreyboxPart.DoorFrameFixed))
            {
                Bounds bounds = box.Bounds;
                bounds.center += room.position;
                Assert.IsFalse(bounds.IntersectRay(ray, out float distance) && distance < delta.magnitude - Eps,
                    room.roomId + "/" + box.Name + " blocks gaze");
            }
        }

        [Test]
        public void Sightline_ViewroomCentreAtEyeHeightSeesOutsideOpeningThroughNorthWindow()
        {
            RoomLayout view = Room("Room_V");
            Vector3 eye = view.position + Vector3.up * 1.6f;
            Vector3 opening = Frame("Room_O", "Socket_O_01").InnerCenter;
            Bounds north = WindowRectangle(view, view.windows.Single(w => w.Side == WallSide.North));
            Assert.IsTrue(CrossesWindow(eye, opening, north, 2), "line segment crosses the clear north-window rectangle");
            AssertClearOfHallAndViewroomWalls(eye, opening);
        }

        [Test]
        public void Sightline_NoLineFromHallEastWindowToAnyOutsideOpeningPointCanReachEitherViewroomWindow()
        {
            RoomLayout hall = Room("Room_H"), view = Room("Room_V");
            Bounds east = WindowRectangle(hall, hall.windows.Single(w => w.Side == WallSide.East));
            Bounds west = WindowRectangle(view, view.windows.Single(w => w.Side == WallSide.West));
            Bounds north = WindowRectangle(view, view.windows.Single(w => w.Side == WallSide.North));
            DoorFrame door = Frame("Room_O", "Socket_O_01");
            float openingHalfX = Mathf.Abs(door.Right.x) * door.Width * 0.5f
                + Mathf.Abs(door.Up.x) * door.Height * 0.5f;
            float allLinesMaxX = Mathf.Max(east.max.x, door.InnerCenter.x + openingHalfX);
            // Every point on every such segment is a convex combination of its endpoints.
            // Both endpoint sets lie strictly west of BOTH possible V exits: no sampling is needed.
            Assert.Less(allLinesMaxX, west.min.x - Eps, "cannot reach V's west-window plane");
            Assert.Less(allLinesMaxX, north.min.x - Eps, "cannot pass through any point of V's north rectangle");
            Assert.LessOrEqual(hall.position.x + hall.size.x * 0.5f, allLinesMaxX + Eps,
                "the same X bound covers every starting point inside H");
        }

        [Test]
        public void Sightline_HallCentreSeesV01ThroughTheTwoFacingWindows()
        {
            RoomLayout hall = Room("Room_H"), view = Room("Room_V");
            Vector3 eye = hall.position + Vector3.up * 1.6f;
            Vector3 opening = Frame("Room_V", "Socket_V_01").InnerCenter;
            Assert.IsTrue(CrossesWindow(eye, opening,
                WindowRectangle(hall, hall.windows.Single(w => w.Side == WallSide.East)), 0));
            Assert.IsTrue(CrossesWindow(eye, opening,
                WindowRectangle(view, view.windows.Single(w => w.Side == WallSide.West)), 0));
            AssertClearOfHallAndViewroomWalls(eye, opening);
        }
    }
}
