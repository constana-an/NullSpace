using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Issue #33: keep the visible frame relief without a collision lip beside the opening.</summary>
    public class DoorFrameCollisionTests
    {
        const float Eps = 1e-5f;

        static IEnumerable<TestCaseData> LevelsWithWallDoors()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json",
                         SearchOption.AllDirectories).OrderBy(p => p))
            {
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                if (level.rooms.Any(r => r.doors.Any(d => !d.IsHatch && !d.IsFold && !d.IsCut && d.frameThickness > 0f)))
                    yield return new TestCaseData(path).SetName($"Frames_CollideFlush_KeepVisuals_{level.levelId}");
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void BoxSpec_LegacyConstructors_DefaultCollisionSizeToVisualSize(bool withRotation)
        {
            var size = new Vector3(1.2f, 2.3f, 0.45f);
            var center = new Vector3(3f, 4f, 5f);
            var rotation = Quaternion.Euler(20f, 30f, 40f);
            BoxSpec box = withRotation
                ? new BoxSpec("Legacy", GreyboxPart.DoorFrame, center, size, rotation)
                : new BoxSpec("Legacy", GreyboxPart.DoorFrame, center, size);
            Assert.AreEqual(size, box.CollisionSize);
            Assert.AreEqual(size, box.Size);
            Assert.AreEqual(center, box.Center);
            Assert.AreEqual(withRotation ? rotation : Quaternion.identity, box.Rotation);
        }

        [TestCaseSource(nameof(LevelsWithWallDoors))]
        public void ShippedFrames_CollideFlush_AndBuilderKeepsVisualSizes(string path)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
            int wallFrames = 0;
            foreach (RoomLayout room in level.rooms)
            {
                List<BoxSpec> boxes = GreyboxRoomSolver.SolveBoxes(room);
                // Ch6 §3.4: standing-door frames are free-standing (not flush with a wall); Ch6StandingDoorTests covers them.
                var standing = new HashSet<string>(room.StandingFaces().Select(f => $"DoorFrame_{f.socketId}_"));
                var frames = boxes.Where(b => b.Name.StartsWith("DoorFrame_") && !standing.Any(b.Name.StartsWith)).ToArray();
                int expectedCount = room.doors.Sum(d => d.frameThickness <= 0f || d.IsFold || d.IsCut ? 0 : d.IsHatch ? 4 : 3); // Fold/Cut panels have no DoorFrame_*
                Assert.AreEqual(expectedCount, frames.Length, $"{level.levelId}/{room.roomId}: frame count");
                if (frames.Length == 0) continue;

                GameObject root = GreyboxRoomBuilder.Build(room, default);
                try
                {
                    foreach (DoorLayout door in room.doors.Where(d => d.frameThickness > 0f && !d.IsFold && !d.IsCut))
                    {
                        string prefix = $"DoorFrame_{door.socketId}_";
                        BoxSpec[] parts = frames.Where(b => b.Name.StartsWith(prefix)).ToArray();
                        CollectionAssert.AreEquivalent(door.IsHatch
                                ? new[] { "South", "North", "West", "East" }
                                : new[] { "JambL", "JambR", "Head" },
                            parts.Select(b => b.Name.Substring(prefix.Length)).ToArray(),
                            $"{level.levelId}/{door.socketId}: every frame piece is present");
                        int normalAxis = door.IsHatch ? 1
                            : door.Side == WallSide.East || door.Side == WallSide.West ? 0 : 2;
                        foreach (BoxSpec box in parts)
                        {
                            string context = $"{level.levelId}/{room.roomId}/{box.Name}";
                            Assert.AreEqual(room.wallThickness, box.CollisionSize[normalAxis], Eps,
                                context + ": collider is flush with the wall/slab");
                            Assert.AreEqual(room.wallThickness + (door.IsHatch ? 0f : 0.1f),
                                box.Size[normalAxis], Eps, context + ": visual depth is unchanged");
                            for (int axis = 0; axis < 3; axis++)
                            {
                                Assert.Greater(box.CollisionSize[axis], 0f, context + $": positive axis {axis}");
                                Assert.LessOrEqual(box.CollisionSize[axis], box.Size[axis] + Eps,
                                    context + $": collision fits inside visual axis {axis}");
                                if (axis != normalAxis)
                                    Assert.AreEqual(box.Size[axis], box.CollisionSize[axis], Eps,
                                        context + $": in-plane axis {axis} is unchanged");
                            }
                            if (door.IsHatch)
                                Assert.AreEqual(box.Size, box.CollisionSize, context + ": hatch was already flush");
                            else wallFrames++;

                            Transform collision = root.transform.Find($"{GreyboxRoomBuilder.CollisionName}/{box.Name}");
                            Transform visual = root.transform.Find($"{GreyboxRoomBuilder.GeometryName}/{box.Name}");
                            Assert.IsNotNull(collision, context + ": collision object");
                            Assert.IsNotNull(visual, context + ": visual object");
                            var collider = collision.GetComponent<BoxCollider>();
                            Assert.IsNotNull(collider, context + ": BoxCollider");
                            Assert.AreEqual(box.CollisionSize, collider.size, context + ": builder uses CollisionSize");
                            Assert.AreEqual(box.Center, collision.localPosition, context + ": collider centre");
                            Assert.AreEqual(box.Size, visual.localScale, context + ": renderer uses Size");
                            Assert.IsEmpty(visual.GetComponentsInChildren<Collider>(), context + ": no visual collider");
                        }
                    }
                }
                finally { Object.DestroyImmediate(root); }
            }
            Assert.Greater(wallFrames, 0, level.levelId + ": exercised wall frames");
        }
    }
}
