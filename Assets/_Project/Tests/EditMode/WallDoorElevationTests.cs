using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class WallDoorElevationTests
    {
        const float Eps = 1e-4f;

        static RoomLayout Room(DoorLayout door) => new RoomLayout
        {
            roomId = "Room_P", size = new Vector3(18f, 16f, 6f),
            position = new Vector3(14f, 0f, 0f), ceiling = true,
            doors = new List<DoorLayout> { door }
        };

        static DoorLayout Door(string wall = "West", string up = "North", float elevation = 13f) => new DoorLayout
        {
            socketId = "Socket_P_02", wall = wall, up = up, elevation = elevation, kind = "Reconfigurable"
        };

        static void AssertVector(Vector3 expected, Vector3 actual, string message)
            => Assert.Less((expected - actual).magnitude, Eps, message);

        [Test]
        public void Json_ParsesWallDoorElevationUpAndPowered()
        {
            const string json = @"{
              ""levelId"":""WallDoorContract"",
              ""rooms"":[{""roomId"":""Room_P"",""size"":{""x"":18,""y"":16,""z"":6},""doors"": [
                {""socketId"":""Socket_P_02"",""wall"":""West"",""offset"":0,""elevation"":13,""up"":""North"",""powered"":false},
                {""socketId"":""Socket_P_03"",""wall"":""North"",""elevation"":4,""up"":""Floor"",""powered"":true}
              ]}]
            }";
            RoomLayout room = LevelLayout.FromJson(json).rooms.Single();
            DoorLayout sideways = room.doors[0];
            Assert.AreEqual(13f, sideways.elevation, Eps);
            Assert.AreEqual("North", sideways.up);
            Assert.AreEqual(Vector3.forward, sideways.LocalUp);
            Assert.IsFalse(sideways.powered);
            Assert.AreEqual(4f, room.doors[1].elevation, Eps);
            Assert.AreEqual("Floor", room.doors[1].up);
            Assert.AreEqual(Vector3.down, room.doors[1].LocalUp);
            Assert.IsTrue(room.doors[1].powered);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase("Ceiling")]
        public void WallDoor_DefaultOrCeilingUpIsUprightWithLegacySill(string up)
        {
            DoorLayout door = Door("North", up, 0f);
            RoomLayout room = Room(door);
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).Single();
            Assert.AreEqual(Vector3.up, door.LocalUp);
            AssertVector(new Vector3(0f, 0f, 3.125f), socket.Position, "legacy sill on wall centre plane");
            AssertVector(Vector3.up, socket.Rotation * Vector3.up, "upright up");
            AssertVector(Vector3.forward, socket.Rotation * Vector3.forward, "outward normal");
        }

        // S7B DoorLayout: origin=C-Up*height/2; extentY=height upright/inverted, width sideways.
        // Deliberately non-square to catch swapping width and height in the new wall-door calculation.
        [TestCase("North", "Ceiling", 0.4f, 2f, 4.125f, 0f, 1f, 0f)]
        [TestCase("South", "Ceiling", 0.4f, 2f, -4.125f, 0f, 1f, 0f)]
        [TestCase("East", "Ceiling", 4.125f, 2f, 0.4f, 0f, 1f, 0f)]
        [TestCase("West", "Ceiling", -4.125f, 2f, 0.4f, 0f, 1f, 0f)]
        [TestCase("North", "Floor", 0.4f, 4.4f, 4.125f, 0f, -1f, 0f)]
        [TestCase("South", "Floor", 0.4f, 4.4f, -4.125f, 0f, -1f, 0f)]
        [TestCase("East", "Floor", 4.125f, 4.4f, 0.4f, 0f, -1f, 0f)]
        [TestCase("West", "Floor", -4.125f, 4.4f, 0.4f, 0f, -1f, 0f)]
        [TestCase("North", "East", -0.8f, 2.8f, 4.125f, 1f, 0f, 0f)]
        [TestCase("North", "West", 1.6f, 2.8f, 4.125f, -1f, 0f, 0f)]
        [TestCase("South", "East", -0.8f, 2.8f, -4.125f, 1f, 0f, 0f)]
        [TestCase("South", "West", 1.6f, 2.8f, -4.125f, -1f, 0f, 0f)]
        [TestCase("East", "North", 4.125f, 2.8f, -0.8f, 0f, 0f, 1f)]
        [TestCase("East", "South", 4.125f, 2.8f, 1.6f, 0f, 0f, -1f)]
        [TestCase("West", "North", -4.125f, 2.8f, -0.8f, 0f, 0f, 1f)]
        [TestCase("West", "South", -4.125f, 2.8f, 1.6f, 0f, 0f, -1f)]
        public void Solver_WallDoorPoseUsesElevationAndLocalUp(string wall, string up,
            float x, float y, float z, float ux, float uy, float uz)
        {
            DoorLayout door = Door(wall, up, 2f);
            door.offset = 0.4f;
            door.width = 1.6f;
            door.height = 2.4f;
            RoomLayout room = Room(door);
            room.size = new Vector3(8f, 8f, 8f);
            Assert.DoesNotThrow(() => room.Validate());
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).Single();
            Vector3 expectedUp = new Vector3(ux, uy, uz);
            Assert.AreEqual("Socket_P_02", socket.SocketId);
            AssertVector(new Vector3(x, y, z), socket.Position, "sill-edge midpoint");
            AssertVector(expectedUp, door.LocalUp, "layout up");
            AssertVector(expectedUp, socket.Rotation * Vector3.up, "socket up");
            Vector3 expectedNormal = wall == "North" ? Vector3.forward : wall == "South" ? Vector3.back
                : wall == "East" ? Vector3.right : Vector3.left;
            AssertVector(expectedNormal, socket.Rotation * Vector3.forward, "socket faces outward");
            Vector3 expectedCenter = wall == "North" ? new Vector3(0.4f, 0f, 4.125f)
                : wall == "South" ? new Vector3(0.4f, 0f, -4.125f)
                : wall == "East" ? new Vector3(4.125f, 0f, 0.4f) : new Vector3(-4.125f, 0f, 0.4f);
            expectedCenter.y = uy == 0f ? 2.8f : 3.2f;
            AssertVector(expectedCenter, socket.Position + socket.Rotation * Vector3.up * 1.2f, "opening centre");
            BoxSpec membrane = GreyboxRoomSolver.SolveBoxes(room).Single(b => b.Part == GreyboxPart.Membrane);
            AssertVector(expectedCenter, membrane.Center, "membrane follows opening centre");
            Assert.AreEqual(uy == 0f ? 1.6f : 2.4f, membrane.Size.y, Eps, "opening vertical extent");
            Assert.IsFalse(GreyboxRoomSolver.SolveBoxes(room)
                .Any(b => b.Part == GreyboxPart.Wall && b.Bounds.Contains(expectedCenter)), "no wall across opening centre");
        }

        [Test]
        public void Solver_SocketP02MatchesLevel05SidewaysDoor()
        {
            RoomLayout room = Room(Door());
            room.Validate();
            SocketSpec socket = GreyboxRoomSolver.SolveSockets(room).Single();
            AssertVector(new Vector3(-9.125f, 14.1f, -1.1f), socket.Position, "§5.3 sill-edge midpoint");
            AssertVector(Vector3.forward, socket.Rotation * Vector3.up, "up North");
            AssertVector(Vector3.left, socket.Rotation * Vector3.forward, "West outward normal");
            AssertVector(new Vector3(-9.125f, 14.1f, 0f),
                socket.Position + socket.Rotation * Vector3.up * 1.1f, "opening centre above elevation 13");
        }

        [TestCase("North", "Ceiling", 3f)]
        [TestCase("West", "North", 13f)]
        [TestCase("South", "Floor", 2f)]
        public void Builder_DoorFrameClassAndThresholdUseLowestOpeningEdge(string wall, string up, float elevation)
        {
            RoomLayout room = Room(Door(wall, up, elevation));
            var root = GreyboxRoomBuilder.Build(room, default);
            try
            {
                DoorFrame frame = root.GetComponent<RoomShell>().GetDoorFrame("Socket_P_02");
                Assert.AreEqual(DoorCategory.Wall, frame.Category);
                Assert.AreEqual(DoorClass.HighWall, frame.Class);
                Assert.AreEqual(elevation, frame.Threshold, Eps, "lowest opening edge, even when socket origin is higher");
                Assert.AreEqual(elevation, frame.LowestPoint.y, Eps);
                SocketSpec local = GreyboxRoomSolver.SolveSockets(room).Single();
                AssertVector(room.position + local.Position + local.Rotation * Vector3.up * 1.1f,
                    frame.Center, "RoomShell uses sill origin plus up*height/2");
                AssertVector(local.Rotation * Vector3.up, frame.Up, "DoorFrame retains sideways/inverted up");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [TestCase("North", "North")]
        [TestCase("North", "South")]
        [TestCase("South", "North")]
        [TestCase("South", "South")]
        [TestCase("East", "East")]
        [TestCase("East", "West")]
        [TestCase("West", "East")]
        [TestCase("West", "West")]
        [TestCase("North", "Diagonal")]
        public void Room_RejectsWallDoorUpOutsideWallPlane(string wall, string up)
        {
            RoomLayout room = Room(Door(wall, up, 2f));
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase("Ceiling", 0f, -0.1f, 1.6f, 2.4f)]
        [TestCase("Ceiling", 0f, 6f, 1.6f, 2.4f)]
        [TestCase("Ceiling", 3.5f, 2f, 1.6f, 2.4f)]
        [TestCase("Floor", 0f, 6f, 1.6f, 2.4f)]
        [TestCase("East", 2.5f, 2f, 1.6f, 3f)] // sideways horizontal extent comes from height
        [TestCase("East", 0f, 5.2f, 3f, 1.6f)] // sideways vertical extent comes from width
        public void Room_RejectsWallDoorBoundsOutsideWall(string up, float offset, float elevation, float width, float height)
        {
            DoorLayout door = Door("North", up, elevation);
            door.offset = offset;
            door.width = width;
            door.height = height;
            RoomLayout room = Room(door);
            room.size = new Vector3(8f, 8f, 8f);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        // width=height=2.2, frame=0.15. First (upright): along=[-1.25,1.25], vertical=[2,4.35].
        // Second (inverted): along=[offset-1.25,offset+1.25], vertical=[elevation-0.15,elevation+2.2].
        [TestCase(0f, 2f, true)] // clear openings overlap
        [TestCase(2.1f, 2f, true)] // clear openings overlap horizontally
        [TestCase(0f, 4.1f, true)] // clear openings overlap vertically
        [TestCase(2.2f, 2f, true)] // clear openings touch; framed boxes overlap by 2*0.15 horizontally
        [TestCase(0f, 4.2f, true)] // clear openings touch; opposing lintels overlap by 2*0.15 vertically
        [TestCase(2.35f, 2f, true)] // 2.2+0.15: clear openings separate; framed boxes overlap by 0.15
        [TestCase(0f, 4.35f, true)] // 2+2.2+0.15: clear openings separate; framed boxes overlap by 0.15
        [TestCase(2.5f, 2f, false)] // 2.2+2*0.15: framed boxes touch at along=1.25
        [TestCase(0f, 4.5f, false)] // 2+2.2+2*0.15: framed boxes touch at vertical=4.35
        [TestCase(2.65f, 2f, false)] // 2.2+3*0.15: framed boxes have a 0.15 horizontal gap
        [TestCase(0f, 4.65f, false)] // 2+2.2+3*0.15: framed boxes have a 0.15 vertical gap
        public void Room_DoorBoundsOverlapUsesStrictIntersectionIncludingFrames(float secondOffset, float secondElevation, bool overlaps)
        {
            RoomLayout room = Room(Door("North", "Ceiling", 2f));
            DoorLayout other = Door("North", "Floor", secondElevation);
            other.socketId = "Socket_P_03";
            other.offset = secondOffset;
            room.doors.Add(other);
            if (overlaps) Assert.Throws<FormatException>(() => room.Validate());
            else Assert.DoesNotThrow(() => room.Validate(), "touching or separate framed boxes do not overlap");
        }

        [Test]
        public void Room_AllowsSameOffsetDoorsAtSeparateElevationsAndSolverLeavesBothOpen()
        {
            RoomLayout room = Room(Door("North", "Ceiling", 0f));
            DoorLayout upper = Door("North", "Floor", 5f);
            upper.socketId = "Socket_P_03";
            room.doors.Add(upper);
            Assert.DoesNotThrow(() => room.Validate());
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            var sockets = GreyboxRoomSolver.SolveSockets(room);
            Assert.AreEqual(2, sockets.Count);
            Assert.AreEqual(2, boxes.Count(b => b.Part == GreyboxPart.Membrane));
            foreach (SocketSpec socket in sockets)
            {
                Vector3 center = socket.Position + socket.Rotation * Vector3.up * 1.1f;
                Assert.IsFalse(boxes.Any(b => b.Part == GreyboxPart.Wall && b.Bounds.Contains(center)), socket.SocketId);
            }
            Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.Wall && b.Bounds.Contains(new Vector3(0f, 3.5f, 3.125f))),
                "wall stays closed between stacked openings");
        }

        [TestCase(2f, true)]
        [TestCase(7f, false)]
        public void Room_WindowDoorOverlapUsesElevationAsWellAsOffset(float windowElevation, bool overlaps)
        {
            RoomLayout room = Room(Door("North", "East", 2f));
            room.windows.Add(new WindowLayout { wall = "North", offset = 0f, elevation = windowElevation, width = 2f, height = 1f });
            if (overlaps) Assert.Throws<FormatException>(() => room.Validate());
            else Assert.DoesNotThrow(() => room.Validate(), "same offset is valid when vertical bounds are separate");
        }
    }
}
