using System;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class GreyboxRoomTests
    {
        const string SandboxJson = LevelSceneGenerator.LevelsFolder + "/Sandbox_Greybox_01.json";
        const float Eps = 1e-4f;

        static RoomLayout SandboxRoom() => LevelLayout.FromJson(File.ReadAllText(SandboxJson)).rooms[0];

        [Test]
        public void SandboxJson_ParsesExpectedRoom()
        {
            var level = LevelLayout.FromJson(File.ReadAllText(SandboxJson));

            Assert.AreEqual("Sandbox_Greybox_01", level.levelId);
            Assert.AreEqual(2, level.rooms.Count);
            var room = level.rooms[0];
            Assert.AreEqual("Room_A", room.roomId);
            Assert.IsTrue(room.ceiling);
            Assert.AreEqual("Room_B", level.rooms[1].roomId);
            Assert.AreEqual(1, level.interactables.Count);
            Assert.AreEqual(new Vector3(8f, 4f, 10f), room.size);
            Assert.AreEqual(1, room.doors.Count);
            Assert.AreEqual(WallSide.North, room.doors[0].Side);
            foreach (var door in level.rooms.SelectMany(r => r.doors))
            {
                // GDD v1.1 Q3: every door is a 2.2 m square opening.
                Assert.AreEqual(DoorLayout.StandardOpening, door.width, door.socketId);
                Assert.AreEqual(DoorLayout.StandardOpening, door.height, door.socketId);
            }
        }

        [Test]
        public void Solver_ProducesFloorFourWallsAndDoorFrame()
        {
            var boxes = GreyboxRoomSolver.SolveBoxes(SandboxRoom());

            Assert.AreEqual(1, boxes.Count(b => b.Part == GreyboxPart.Floor));
            foreach (var side in new[] { "North", "South", "East", "West" })
                Assert.IsTrue(boxes.Any(b => b.Part == GreyboxPart.Wall && b.Name.StartsWith($"Wall_{side}")), side);
            // North wall is split around the door: left, lintel, right.
            Assert.AreEqual(3, boxes.Count(b => b.Name.StartsWith("Wall_North")));
            // Socket_A_01 is Fixed: Navy frame.
            Assert.AreEqual(3, boxes.Count(b => b.Part == GreyboxPart.DoorFrameFixed));
            Assert.AreEqual(1, boxes.Count(b => b.Part == GreyboxPart.Membrane), "every socket has a film");
        }

        [Test]
        public void Solver_DoorOpeningIsClearAndWallsAreClosedElsewhere()
        {
            var room = SandboxRoom();
            var door = room.doors[0];
            // The membrane is toggled by the RoomGraph at runtime; the structure itself must leave the doorway open.
            var solid = GreyboxRoomSolver.SolveBoxes(room)
                .Where(b => b.Part != GreyboxPart.Floor && b.Part != GreyboxPart.Membrane).ToList();
            float northZ = room.size.z * 0.5f + room.wallThickness * 0.5f;

            // A point in the middle of the doorway intersects nothing.
            var doorway = new Vector3(door.offset, door.height * 0.5f, northZ);
            Assert.IsFalse(solid.Any(b => b.Bounds.Contains(doorway)), "Doorway should be open");

            // Points on each wall away from the door are covered.
            float southZ = -northZ;
            float eastX = room.size.x * 0.5f + room.wallThickness * 0.5f;
            var closed = new[]
            {
                new Vector3(room.size.x * 0.4f, 1f, northZ),
                new Vector3(door.offset, door.height + door.frameThickness + 0.5f, northZ), // above the door
                new Vector3(0f, 1f, southZ),
                new Vector3(eastX, 1f, 0f),
                new Vector3(-eastX, 1f, 0f),
            };
            foreach (var p in closed)
                Assert.IsTrue(solid.Any(b => b.Bounds.Contains(p)), $"Expected wall at {p}");
        }

        [Test]
        public void Solver_SocketSitsInDoorwayFacingOutward()
        {
            var room = SandboxRoom();
            var socket = GreyboxRoomSolver.SolveSockets(room).Single();

            Assert.AreEqual("Socket_A_01", socket.SocketId);
            Assert.AreEqual(room.size.z * 0.5f + room.wallThickness * 0.5f, socket.Position.z, Eps);
            Assert.AreEqual(0f, socket.Position.y, Eps);
            Assert.Greater(Vector3.Dot(socket.Rotation * Vector3.forward, Vector3.forward), 0.999f);
        }

        [Test]
        public void Builder_CreatesGddHierarchyWithSeparateCollision()
        {
            var root = GreyboxRoomBuilder.Build(SandboxRoom(), default);
            try
            {
                foreach (var child in new[]
                         {
                             GreyboxRoomBuilder.GeometryName, GreyboxRoomBuilder.CollisionName,
                             GreyboxRoomBuilder.DoorSocketsName, GreyboxRoomBuilder.GravityFrameName,
                             GreyboxRoomBuilder.RotationPivotName, GreyboxRoomBuilder.InteractionPointsName
                         })
                    Assert.IsNotNull(root.transform.Find(child), child);

                var geometry = root.transform.Find(GreyboxRoomBuilder.GeometryName);
                var collision = root.transform.Find(GreyboxRoomBuilder.CollisionName);
                Assert.AreEqual(0, geometry.GetComponentsInChildren<Collider>().Length);
                Assert.AreEqual(geometry.childCount, collision.GetComponentsInChildren<BoxCollider>().Length);
                Assert.IsNotNull(root.transform.Find($"{GreyboxRoomBuilder.DoorSocketsName}/Socket_A_01"));
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        [Test]
        public void Layout_RejectsDoorWiderThanWall()
        {
            var room = SandboxRoom();
            room.doors[0].width = room.size.x + 1f;
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Solver_CeilingOnlyWhenRequested()
        {
            var room = SandboxRoom();
            Assert.AreEqual(1, GreyboxRoomSolver.SolveBoxes(room).Count(b => b.Part == GreyboxPart.Ceiling));
            room.ceiling = false;
            Assert.AreEqual(0, GreyboxRoomSolver.SolveBoxes(room).Count(b => b.Part == GreyboxPart.Ceiling));
        }

        [Test]
        public void Layout_RejectsUnknownInteractableType()
        {
            var level = LevelLayout.FromJson(File.ReadAllText(SandboxJson));
            level.interactables[0].type = "Lever";
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [Test]
        public void Layout_RejectsUnknownWall()
        {
            var room = SandboxRoom();
            room.doors[0].wall = "Roof";
            Assert.Throws<FormatException>(() => room.Validate());
        }
    }
}
