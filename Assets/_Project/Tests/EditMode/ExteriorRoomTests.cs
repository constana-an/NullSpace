using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>S10B frozen exterior contract; geometry is in the unrotated room's local axes.</summary>
    public class ExteriorRoomTests
    {
        const float Eps = 1e-4f;
        const string ExteriorJson = @"{
          ""levelId"":""ExteriorContract"",""rooms"":[{
            ""roomId"":""Room_O"",""type"":""Exterior"",
            ""position"":{""x"":5,""y"":-8,""z"":18},
            ""size"":{""x"":6,""y"":30,""z"":24},
            ""gravity"":{""x"":-1,""y"":0,""z"":0},
            ""doors"":[{""socketId"":""Socket_O_01"",""wall"":""North"",
              ""up"":""East"",""offset"":-1.9,""elevation"":8.9,
              ""kind"":""Reconfigurable"",""powered"":false}]
          }]}";

        static RoomLayout Exterior() => LevelLayout.FromJson(ExteriorJson).rooms.Single();

        static void AssertVector(Vector3 expected, Vector3 actual, string message) =>
            Assert.LessOrEqual(Vector3.Distance(expected, actual), Eps, message);

        [Test]
        public void Json_ParsesExteriorTypeWorldVolumeAndSidewaysDoor()
        {
            RoomLayout room = Exterior();
            Assert.AreEqual("Exterior", room.type);
            Assert.IsTrue(room.IsExterior);
            AssertVector(new Vector3(5f, -8f, 18f), room.position, "volume origin");
            AssertVector(new Vector3(6f, 30f, 24f), room.size, "volume dimensions");
            AssertVector(Vector3.left, room.gravity, "world cell gravity");
            Assert.IsFalse(room.ceiling);
            Assert.IsFalse(room.IsRotatable);
            Assert.IsEmpty(room.windows);
            Assert.DoesNotThrow(() => room.Validate());
        }

        [Test]
        public void Validation_RejectsCeiling()
        {
            RoomLayout room = Exterior();
            room.ceiling = true;
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Validation_RejectsRotationEvenForAnOtherwiseValidRotatableCube()
        {
            RoomLayout room = Exterior();
            room.size = Vector3.one * 8f;
            room.doors.Clear();
            room.ceiling = true;
            room.gravity = Vector3.down;
            room.rotation = new RotationLayout { allowedAxes = new List<string> { "X" } };
            // This exact layout is a valid ordinary room: the exterior restriction must reject it.
            room.type = "Room";
            Assert.DoesNotThrow(() => room.Validate());
            room.type = "Exterior";
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Validation_RejectsRotationWithoutCeiling()
        {
            RoomLayout room = Exterior();
            room.size = Vector3.one * 8f;
            room.doors.Clear();
            room.rotation = new RotationLayout { allowedAxes = new List<string> { "Y" } };
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Validation_RejectsWindows()
        {
            RoomLayout room = Exterior();
            room.windows.Add(new WindowLayout { wall = "South" });
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase(0f, 0f, 0f)]
        [TestCase(-1f, -1f, 0f)]
        [TestCase(0.01f, -1f, 0f)]
        [TestCase(1f, 1f, 1f)]
        public void Validation_RejectsZeroOrNonAxialGravity(float x, float y, float z)
        {
            RoomLayout room = Exterior();
            room.doors.Clear();
            room.gravity = new Vector3(x, y, z);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase(-1f, 0f, 0f, "West")]
        [TestCase(-1f, 0f, 0f, "East")]
        [TestCase(0f, 0f, 1f, "North")]
        [TestCase(0f, 0f, 1f, "South")]
        [TestCase(0f, -1f, 0f, "Floor")]
        [TestCase(0f, -1f, 0f, "Ceiling")]
        public void Validation_RejectsDoorsOnGravityAndOppositeFaces(float x, float y, float z, string wall)
        {
            RoomLayout room = Exterior();
            room.gravity = new Vector3(x, y, z);
            room.doors = new List<DoorLayout>
            {
                new DoorLayout { socketId = "Forbidden", wall = wall,
                    up = wall == "Floor" || wall == "Ceiling" ? "South" : "Ceiling" }
            };
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase(-1f, 0f, 0f)]
        [TestCase(1f, 0f, 0f)]
        [TestCase(0f, -1f, 0f)]
        [TestCase(0f, 1f, 0f)]
        [TestCase(0f, 0f, -1f)]
        [TestCase(0f, 0f, 1f)]
        public void Solver_OnlyBuildsOneCollidableSlabOnTheGravityFace(float x, float y, float z)
        {
            RoomLayout room = Exterior();
            room.doors.Clear();
            room.gravity = new Vector3(x, y, z);
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            var shell = boxes.Where(b => b.Part == GreyboxPart.Floor || b.Part == GreyboxPart.Ceiling
                || b.Part == GreyboxPart.Wall).ToArray();
            Assert.AreEqual(1, shell.Length, "no structure on the other five faces");
            BoxSpec slab = shell.Single();
            Vector3 normal = room.gravity;
            Vector3 half = room.size * 0.5f;
            Vector3 abs = new Vector3(Mathf.Abs(x), Mathf.Abs(y), Mathf.Abs(z));
            float extent = Vector3.Dot(half, abs);
            Vector3 face = room.LocalPivot + normal * extent;
            AssertVector(face + normal * (room.wallThickness * 0.5f), slab.Center,
                "slab lies outside the interior, with its inner surface on the gravity face");
            Assert.AreEqual(room.wallThickness, Vector3.Dot(slab.Size, abs), Eps, "slab thickness");
            for (int axis = 0; axis < 3; axis++)
                if (abs[axis] < 0.5f)
                    Assert.GreaterOrEqual(slab.Size[axis], room.size[axis] - Eps, "covers the whole gravity face");
            Assert.IsTrue(slab.HasCollider);
        }

        [Test]
        public void Solver_EachDoorGetsOneCollidableGatehouseOutsideItsFace()
        {
            RoomLayout room = Exterior();
            room.doors.Add(new DoorLayout { socketId = "Socket_O_02", wall = "South",
                up = "East", offset = -1.9f, elevation = 8.9f, kind = DoorKinds.Reconfigurable });
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            var houses = boxes.Where(b => b.Part == GreyboxPart.Gatehouse).ToArray();
            Assert.AreEqual(room.doors.Count, houses.Length);
            foreach (SocketSpec socket in GreyboxRoomSolver.SolveSockets(room))
            {
                DoorLayout door = room.doors.Single(d => d.socketId == socket.SocketId);
                Vector3 normal = socket.Rotation * Vector3.forward;
                Vector3 up = socket.Rotation * Vector3.up;
                Vector3 right = socket.Rotation * Vector3.right;
                Vector3 opening = socket.Position + up * (door.height * 0.5f);
                BoxSpec house = houses.Single(b => Vector3.Dot(b.Center - opening, normal) > 0f);
                Vector3 localNormal = Quaternion.Inverse(house.Rotation) * normal;
                float halfDepth = 0.5f * Vector3.Dot(house.Size,
                    new Vector3(Mathf.Abs(localNormal.x), Mathf.Abs(localNormal.y), Mathf.Abs(localNormal.z)));
                Vector3 face = room.LocalPivot + normal * (room.size.z * 0.5f);
                Assert.GreaterOrEqual(Vector3.Dot(house.Center - face, normal) - halfDepth, -Eps,
                    "the entire gatehouse is outside the cell volume");
                Assert.AreEqual(3f, 2f * halfDepth, Eps, "outward depth");
                foreach (Vector3 axis in new[] { up, right })
                {
                    Vector3 local = Quaternion.Inverse(house.Rotation) * axis;
                    Assert.AreEqual(3.2f, Vector3.Dot(house.Size,
                        new Vector3(Mathf.Abs(local.x), Mathf.Abs(local.y), Mathf.Abs(local.z))), Eps, "door facade");
                    Assert.AreEqual(0f, Vector3.Dot(house.Center - opening, axis), Eps, "centred on opening");
                }
                Assert.IsTrue(house.HasCollider, socket.SocketId);
                Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.Membrane && b.Name.Contains(socket.SocketId)));
                Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.DoorFrame && b.Name.Contains(socket.SocketId)));
            }
        }

        [Test]
        public void Builder_ExteriorShellAndSidewaysDoorUseTheFacadeAsFloor()
        {
            RoomLayout room = Exterior();
            var root = GreyboxRoomBuilder.Build(room, default);
            try
            {
                RoomShell shell = root.GetComponent<RoomShell>();
                Assert.IsTrue(shell.IsExterior);
                AssertVector(Vector3.left, shell.CellGravity, "world cell gravity");
                Assert.AreEqual(2f, shell.FloorPoint.x, Eps, "world facade x=2, rather than the room origin x=5");
                DoorFrame frame = shell.GetDoorFrame("Socket_O_01");
                Assert.AreEqual(DoorClass.LowWall, frame.Class);
                Assert.AreEqual(0f, frame.Threshold, Eps, "sill touches the facade under sideways gravity");
                AssertVector(Vector3.right, frame.Up, "door up agrees with player up");
                var collision = root.transform.Find(GreyboxRoomBuilder.CollisionName);
                foreach (BoxSpec house in GreyboxRoomSolver.SolveBoxes(room).Where(b => b.Part == GreyboxPart.Gatehouse))
                {
                    Transform built = collision.Find(house.Name);
                    Assert.IsNotNull(built, house.Name);
                    Assert.IsNotNull(built.GetComponent<BoxCollider>(), house.Name);
                }
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void LegacyJson_OmittedTypeKeepsTheOriginalSixSurfaceGeometry()
        {
            const string json = @"{""levelId"":""Legacy"",""rooms"":[{
              ""roomId"":""Room_A"",""size"":{""x"":8,""y"":4,""z"":6},""ceiling"":true}]}";
            RoomLayout legacy = LevelLayout.FromJson(json).rooms.Single();
            Assert.IsFalse(legacy.IsExterior);
            var actual = GreyboxRoomSolver.SolveBoxes(legacy);
            var expected = new[]
            {
                new BoxSpec("Floor", GreyboxPart.Floor, new Vector3(0f,-0.125f,0f), new Vector3(8.5f,0.25f,6.5f)),
                new BoxSpec("Ceiling", GreyboxPart.Ceiling, new Vector3(0f,4.125f,0f), new Vector3(8.5f,0.25f,6.5f))
            };
            Assert.AreEqual(6, actual.Count);
            Assert.AreEqual(4, actual.Count(b => b.Part == GreyboxPart.Wall));
            foreach (BoxSpec slab in expected)
            {
                BoxSpec found = actual.Single(b => b.Name == slab.Name);
                Assert.AreEqual(slab.Part, found.Part);
                AssertVector(slab.Center, found.Center, slab.Name + " centre");
                AssertVector(slab.Size, found.Size, slab.Name + " size");
            }
            RoomLayout explicitRoom = LevelLayout.FromJson(json.Replace("\"roomId\":", "\"type\":\"Room\",\"roomId\":")).rooms.Single();
            var explicitBoxes = GreyboxRoomSolver.SolveBoxes(explicitRoom);
            for (int i = 0; i < actual.Count; i++)
            {
                Assert.AreEqual(actual[i].Name, explicitBoxes[i].Name);
                Assert.AreEqual(actual[i].Part, explicitBoxes[i].Part);
                AssertVector(actual[i].Center, explicitBoxes[i].Center, actual[i].Name);
                AssertVector(actual[i].Size, explicitBoxes[i].Size, actual[i].Name);
                Assert.LessOrEqual(Quaternion.Angle(actual[i].Rotation, explicitBoxes[i].Rotation), Eps);
                Assert.AreEqual(actual[i].HasCollider, explicitBoxes[i].HasCollider);
            }
        }

        [Test]
        public void DepartableDoors_GatehousesAreRenderOnlyFacadesInTheSamePlace()
        {
            RoomLayout plain = Exterior();
            RoomLayout open = Exterior();
            open.departableDoors = true;
            open.Validate();
            var houses = GreyboxRoomSolver.SolveBoxes(plain).Where(b => b.Part == GreyboxPart.Gatehouse).ToArray();
            var facades = GreyboxRoomSolver.SolveBoxes(open).Where(b => b.Name.StartsWith("Gatehouse_")).ToArray();
            Assert.AreEqual(houses.Length, facades.Length);
            Assert.Greater(facades.Length, 0);
            for (int i = 0; i < facades.Length; i++)
            {
                Assert.AreEqual(GreyboxPart.GatehouseFacade, facades[i].Part);
                Assert.IsFalse(facades[i].HasCollider, "a departable door's gatehouse does not block the capsule");
                Assert.AreEqual(houses[i].Name, facades[i].Name);
                AssertVector(houses[i].Center, facades[i].Center, "same place");
                AssertVector(houses[i].Size, facades[i].Size, "same size");
            }
        }

        [Test]
        public void DepartableDoors_OnlyForExteriorRooms()
        {
            var room = new RoomLayout { roomId = "Room_R", size = new Vector3(6, 4, 6), departableDoors = true };
            Assert.Throws<FormatException>(() => room.Validate());
        }
    }
}
