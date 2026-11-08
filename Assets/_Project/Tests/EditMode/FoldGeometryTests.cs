using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.EditMode
{
    public class FoldGeometryTests
    {
        const string Sandbox = "Assets/_Project/Data/Levels/Sandbox_Fold_01.json";

        static RoomLayout Room(string wall = "North", string up = null, float elevation = 0f) => new RoomLayout
        {
            roomId = "FoldTest", size = new Vector3(8f, 4f, 8f), ceiling = true,
            doors = { new DoorLayout { socketId = "Socket_Test_01", wall = wall, kind = DoorKinds.Fold, up = up, elevation = elevation } }
        };

        [Test]
        public void Sandbox_Validates_HasSameRoomShortcutBoxAndInitialFold()
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(Sandbox));
            Assert.IsTrue(level.objectTraversal && level.abilities.fold);
            Assert.IsFalse(level.abilities.connect || level.abilities.rotate);
            Assert.AreEqual(1, level.maxActiveFolds);
            Assert.AreEqual(2, level.rooms[0].doors.Count);
            Assert.AreEqual(1, level.objects.Count);
            Assert.AreEqual(1, RoomGraph.FromLayout(level).ActiveFolds.Count);
            Assert.IsTrue(level.HasGoal);
        }

        [TestCase("North", null, 0f)]
        [TestCase("East", null, 1f)]
        [TestCase("South", "Floor", 0.5f)]
        [TestCase("West", "North", 0.5f)]
        [TestCase("Floor", "North", 0f)]
        [TestCase("Ceiling", "South", 0f)]
        public void FoldParts_FillOpening_HaveNamesAndNoFrameColliders(string wall, string up, float elevation)
        {
            RoomLayout room = Room(wall, up, elevation);
            DoorLayout door = room.doors[0];
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            Assert.IsFalse(boxes.Any(b => b.Name.StartsWith("DoorFrame_")));
            BoxSpec panel = boxes.Single(b => b.Name == "FoldPanel_Socket_Test_01");
            Assert.AreEqual(GreyboxPart.FoldPanel, panel.Part);
            Assert.Less(Vector3.Distance(GreyboxRoomSolver.OpeningCenter(room, door), panel.Center), 1e-5f);
            Vector3 normal = GreyboxRoomSolver.OutwardNormal(door);
            Vector3 absNormal = new Vector3(Mathf.Abs(normal.x), Mathf.Abs(normal.y), Mathf.Abs(normal.z));
            Assert.AreEqual(room.wallThickness, Vector3.Dot(panel.Size, absNormal), 1e-5f);
            Assert.AreEqual(4, boxes.Count(b => b.Part == GreyboxPart.FoldFrame));
            Assert.IsTrue(boxes.Any(b => b.Name.StartsWith("FoldPanel_Socket_Test_01_Crease_")));
            foreach (BoxSpec box in boxes.Where(b => b.Part == GreyboxPart.FoldPanel || b.Part == GreyboxPart.FoldFrame))
            {
                Assert.IsFalse(box.HasCollider, box.Name);
                if (box.Part == GreyboxPart.FoldFrame)
                    Assert.LessOrEqual(Vector3.Dot(box.CollisionSize, absNormal), room.wallThickness + 1e-5f, box.Name);
            }
            Assert.AreEqual(1, boxes.Count(b => b.Part == GreyboxPart.Membrane && b.HasCollider));
            Assert.IsFalse(boxes.Any(b => b.HasCollider && b.Part != GreyboxPart.Membrane && Inside(b, panel.Center)),
                "The wall/slab must be cut all the way through the panel");
        }

        static bool Inside(BoxSpec box, Vector3 point)
        {
            Vector3 d = point - box.Center, half = box.Size * 0.5f;
            return Mathf.Abs(d.x) < half.x && Mathf.Abs(d.y) < half.y && Mathf.Abs(d.z) < half.z;
        }

        [TestCase(false)]
        [TestCase(true)]
        public void FoldPresentation_OneNamedRendererPerBox_NoDecorColliders_AuthoredVisibility(bool folded)
        {
            RoomLayout room = Room();
            string id = room.doors[0].socketId;
            GameObject go = GreyboxRoomBuilder.Build(room, new GreyboxMaterials(), connectedSockets: folded ? new[] { id } : null);
            try
            {
                Transform geometry = go.transform.Find(GreyboxRoomBuilder.GeometryName);
                Transform collision = go.transform.Find(GreyboxRoomBuilder.CollisionName);
                foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(room))
                {
                    Transform visual = geometry.Find(box.Name);
                    Assert.IsNotNull(visual, box.Name);
                    Assert.IsNotNull(visual.GetComponent<Renderer>(), box.Name);
                    Assert.IsNull(visual.GetComponentInChildren<Collider>(true), box.Name);
                    if (box.Part == GreyboxPart.FoldPanel || box.Part == GreyboxPart.FoldFrame)
                    {
                        Assert.IsNull(collision.Find(box.Name));
                        Assert.AreEqual(box.Part == GreyboxPart.FoldFrame ? folded : !folded, visual.GetComponent<Renderer>().enabled);
                    }
                }
            }
            finally { Object.DestroyImmediate(go); }
        }

        [Test]
        public void NonFoldWallDoor_KeepsBaselineBoxOrderSizesAndFlushCollision()
        {
            RoomLayout room = Room();
            room.doors[0].kind = DoorKinds.Fixed;
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            CollectionAssert.AreEqual(new[] { "Floor", "Ceiling", "Wall_North_00", "Wall_North_02_Lintel",
                "DoorFrame_Socket_Test_01_JambL", "DoorFrame_Socket_Test_01_JambR", "DoorFrame_Socket_Test_01_Head",
                "Wall_North_03", "Wall_South_00", "Wall_East_00", "Wall_West_00", "Membrane_Socket_Test_01" },
                boxes.Select(b => b.Name));
            BoxSpec floor = boxes[0];
            Assert.AreEqual(new Vector3(0f, -0.125f, 0f), floor.Center);
            Assert.AreEqual(new Vector3(8.5f, 0.25f, 8.5f), floor.Size);
            foreach (BoxSpec box in boxes.Where(b => b.Part == GreyboxPart.DoorFrameFixed))
            {
                Assert.AreEqual(0.35f, box.Size.z, 1e-5f);
                Assert.AreEqual(0.25f, box.CollisionSize.z, 1e-5f);
            }
            Assert.AreEqual(15, (int)GreyboxPart.PathTile, "existing enum values must remain stable");
            Assert.AreEqual((int)GreyboxPart.PathTile + 1, (int)GreyboxPart.FoldPanel);
        }

        [Test]
        public void SocketAim_PlaneIntersectionHonoursMarginDistanceAndFacing()
        {
            var frame = new DoorFrame(new Vector3(0f, 0f, 4f), Quaternion.identity, 2.2f, 2.2f, 0.25f, Vector3.down, Vector3.zero);
            Assert.IsTrue(SocketAim.Intersects(Vector3.zero, Vector3.forward, frame, 5f, out float distance));
            Assert.AreEqual(4f, distance);
            Assert.IsTrue(SocketAim.Intersects(new Vector3(1.39f, 0f, 0f), Vector3.forward, frame, 5f, out _));
            Assert.IsFalse(SocketAim.Intersects(new Vector3(1.41f, 0f, 0f), Vector3.forward, frame, 5f, out _));
            Assert.IsFalse(SocketAim.Intersects(Vector3.zero, Vector3.forward, frame, 4f, out _));
            Assert.IsFalse(SocketAim.Intersects(Vector3.zero, Vector3.back, frame, 5f, out _));
            Assert.IsFalse(SocketAim.Intersects(Vector3.zero, Vector3.right, frame, 5f, out _));
        }
    }
}
