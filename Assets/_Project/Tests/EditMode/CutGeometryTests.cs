using System;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class CutGeometryTests
    {
        const string Sandbox = "Assets/_Project/Data/Levels/Sandbox_Cut_01.json";
        static RoomLayout Room(string face) => new RoomLayout
        {
            roomId = "CutTest", ceiling = true, size = new Vector3(8f, 4f, 8f),
            doors = { new DoorLayout { socketId = "Socket_Test_01", wall = face, up = face == "Floor" || face == "Ceiling" ? "North" : null, kind = DoorKinds.Cut } }
        };

        [TestCase("North")]
        [TestCase("South")]
        [TestCase("East")]
        [TestCase("West")]
        [TestCase("Floor")]
        [TestCase("Ceiling")]
        public void CutPanel_FillsOpening_HasOnlyOneCollider_WithoutDoorParts(string face)
        {
            RoomLayout room = Room(face);
            DoorLayout door = room.doors[0];
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            BoxSpec panel = boxes.Single(b => b.Part == GreyboxPart.CutPanel);
            Assert.AreEqual("CutPanel_Socket_Test_01", panel.Name);
            Assert.IsTrue(panel.HasCollider);
            Assert.AreEqual(GreyboxRoomSolver.OpeningCenter(room, door), panel.Center);
            Assert.AreEqual(GreyboxRoomSolver.DoorCut(room, door).size, panel.Size);
            Assert.AreEqual(panel.Size, panel.CollisionSize);
            Assert.IsFalse(boxes.Any(b => b.Name.StartsWith("Membrane_") || b.Name.StartsWith("DoorFrame_")));
            Assert.IsTrue(boxes.Any(b => b.Name.Contains("_Dash")));
            Assert.IsTrue(boxes.Any(b => b.Name.Contains("_Scissors")));
            foreach (BoxSpec box in boxes.Where(b => b.Name.StartsWith("CutPanel_") || b.Name.StartsWith("CutEdge_")))
                Assert.AreEqual(box.Part == GreyboxPart.CutPanel, box.HasCollider, box.Name);
            Assert.IsFalse(boxes.Any(b => b.HasCollider && b.Part != GreyboxPart.CutPanel && Overlaps(b.Bounds, panel.Bounds)));
            Assert.AreEqual(20, (int)GreyboxPart.CutPanel, "append without renumbering existing parts");
        }

        [Test]
        public void CutPanel_BuilderUsesFrozenNamesAndVisualOnlyEdges()
        {
            RoomLayout room = Room("East");
            GameObject go = GreyboxRoomBuilder.Build(room, new GreyboxMaterials());
            try
            {
                Transform collision = go.transform.Find("Collision");
                Transform geometry = go.transform.Find("Geometry");
                foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(room))
                {
                    Assert.IsNotNull(geometry.Find(box.Name).GetComponent<Renderer>());
                    Assert.IsNull(geometry.Find(box.Name).GetComponentInChildren<Collider>(true));
                    Assert.AreEqual(box.HasCollider, collision.Find(box.Name) != null, box.Name);
                    if (box.Name.StartsWith("CutEdge_")) Assert.IsFalse(geometry.Find(box.Name).GetComponent<Renderer>().enabled);
                }
                BoxCollider panel = collision.Find("CutPanel_Socket_Test_01").GetComponent<BoxCollider>();
                Assert.AreEqual(new Vector3(.25f, 2.2f, 2.2f), panel.size);
                Assert.IsNull(collision.Find("Membrane_Socket_Test_01"));
                Assert.IsNull(go.GetComponentInChildren<NullSpace.Core.IInteractable>());
                Assert.IsEmpty(go.GetComponentsInChildren<Collider>().Where(c => c.isTrigger));
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NoCuts_KeepsFrozenPlainRoomSpecs()
        {
            new LightBeamRuntimeTests().BeamFreeRoom_KeepsFrozenBoxSpecBytesAndEnumValues();
            new FoldGeometryTests().NonFoldWallDoor_KeepsBaselineBoxOrderSizesAndFlushCollision();
        }

        [Test]
        public void Sandbox_Validates_HasThreeTouchingPairsAndDeadEndView()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(Sandbox));
            Assert.IsTrue(level.abilities.scan && level.abilities.cut);
            Assert.IsFalse(level.abilities.rotate || level.abilities.connect || level.abilities.fold);
            Assert.AreEqual(3, level.cuts.Count);
            Assert.AreEqual(4, level.rooms.Count);
            Assert.IsTrue(level.rooms.All(r => !r.IsRotatable));
            RoomLayout dead = level.rooms.Single(r => r.roomId == "Room_D");
            Assert.AreEqual(1, dead.doors.Count);
            Assert.IsNotEmpty(dead.windows);
            Assert.AreEqual("Room_C", level.goal.roomId);
            Assert.IsFalse(level.connections.Any());
            AssertClearTunnels(level);
        }

        [Test]
        public void StackedRooms_LeaveFullClearTunnelThroughCeilingAndFloor()
        {
            RoomLayout lower = Room("Ceiling"), upper = Room("Floor");
            lower.roomId = "Lower";
            upper.roomId = "Upper";
            lower.doors[0].socketId = "Socket_Lower_01";
            upper.doors[0].socketId = "Socket_Upper_01";
            upper.position = new Vector3(0f, 4.5f, 0f);
            var level = new LevelLayout
            {
                levelId = "StackedCut", rooms = { lower, upper },
                cuts = { new ConnectionLayout { a = "Socket_Lower_01", b = "Socket_Upper_01" } }
            };
            level.Validate();
            AssertClearTunnels(level);
        }

        public static void AssertClearTunnels(LevelLayout level)
        {
            foreach (ConnectionLayout pair in level.cuts)
            {
                RoomLayout a = level.rooms.Single(r => r.doors.Any(d => d.socketId == pair.a));
                RoomLayout b = level.rooms.Single(r => r.doors.Any(d => d.socketId == pair.b));
                DoorLayout da = a.doors.Single(d => d.socketId == pair.a), db = b.doors.Single(d => d.socketId == pair.b);
                Vector3 ca = a.position + GreyboxRoomSolver.OpeningCenter(a, da);
                Vector3 cb = b.position + GreyboxRoomSolver.OpeningCenter(b, db);
                Vector3 n = GreyboxRoomSolver.OutwardNormal(da);
                Vector3 abs = new Vector3(Mathf.Abs(n.x), Mathf.Abs(n.y), Mathf.Abs(n.z));
                Vector3 size = (Vector3.one - abs) * 2.2f + abs * (a.wallThickness + b.wallThickness + .1f);
                var tunnel = new Bounds((ca + cb) * .5f, size);
                foreach (RoomLayout room in level.rooms)
                    foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(room).Where(s => s.HasCollider))
                    {
                        if (box.Name == "CutPanel_" + pair.a || box.Name == "CutPanel_" + pair.b) continue;
                        var world = new Bounds(room.position + box.Center, box.CollisionSize);
                        Assert.IsFalse(Overlaps(world, tunnel), pair.a + " -> " + pair.b + ": " + room.roomId + "/" + box.Name);
                    }
            }
        }

        // Touching the floor, lintel or jamb boundary leaves the complete open 2.2 m volume free.
        static bool Overlaps(Bounds a, Bounds b) => a.min.x < b.max.x - 1e-5f && a.max.x > b.min.x + 1e-5f
            && a.min.y < b.max.y - 1e-5f && a.max.y > b.min.y + 1e-5f
            && a.min.z < b.max.z - 1e-5f && a.max.z > b.min.z + 1e-5f;
    }
}
