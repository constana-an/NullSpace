using System;
using System.Collections.Generic;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using static NullSpace.Tests.EditMode.ZoneTestLevels;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch4 §0 / §6 X3: zone data, defaults and every zone validation rule (one accepted and one rejected case).</summary>
    public class ZoneLayoutTests
    {
        static void AssertRejected(LevelLayout level, params string[] mentions)
        {
            var e = Assert.Throws<FormatException>(level.Validate);
            StringAssert.Contains($"Level '{LevelId}'", e.Message);
            foreach (string mention in mentions) StringAssert.Contains(mention, e.Message);
        }

        static ZoneLayout ZoneById(LevelLayout level, string id) => level.zones.Find(z => z.id == id);

        // ---- data and defaults ----

        [Test]
        public void BaseLevel_IsValid_AndZoneOfFindsEveryRoom()
        {
            LevelLayout level = Level();
            Assert.DoesNotThrow(level.Validate);
            Assert.IsTrue(level.HasZones);
            Assert.AreEqual("A", level.ZoneOf("Room_A2"));
            Assert.AreEqual("B", level.ZoneOf("Room_B1"));
            Assert.IsNull(level.ZoneOf("Room_Missing"));
            Assert.IsNull(level.ZoneOf(null));
            Assert.AreEqual("A", level.CutZoneOf(level.cuts[0]));
        }

        [Test]
        public void Json_WithoutZones_IsTheOldBehaviour()
        {
            const string json = @"{""levelId"":""NoZones"",""rooms"":[{""roomId"":""Room_A"",""size"":{""x"":6,""y"":4,""z"":6}}]}";
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.IsNotNull(level.zones);
            Assert.IsEmpty(level.zones);
            Assert.IsFalse(level.HasZones);
            Assert.IsFalse(level.culling);
            Assert.IsNull(level.ZoneOf("Room_A"));
            RoomGraph graph = RoomGraph.FromLayout(level);
            Assert.IsFalse(graph.HasZones);
            Assert.IsEmpty(graph.SocketsInZone(null));
        }

        [Test]
        public void Json_ZoneDefaults_AndCutZoneParse()
        {
            LevelLayout source = Level();
            string json = JsonUtility.ToJson(source)
                .Replace(@"""maxActiveFolds"":1,""checkpoints""", @"""checkpoints""") // drop zone A's explicit cap
                .Replace(@"""culling"":false", @"""culling"":true");
            StringAssert.Contains(@"""rooms"":[""Room_A1"",""Room_A2""],""checkpoints""", json);
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.AreEqual(1, ZoneById(level, "A").maxActiveFolds, "a zone's maxActiveFolds defaults to 1");
            Assert.AreEqual(2, ZoneById(level, "B").maxActiveFolds);
            Assert.IsTrue(level.culling);
            Assert.AreEqual("zone.test.a", ZoneById(level, "A").nameKey);
            Assert.AreEqual("A", level.cuts[0].zone);
            Assert.AreEqual(90f, ZoneById(level, "A").checkpoints[0].yaw);
            Assert.IsTrue(string.IsNullOrEmpty(level.connections[0].zone));
        }

        [Test]
        public void ZoneCap_OutOfRange_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").maxActiveFolds = 0;
            AssertRejected(level, "Zone 'B'", "maxActiveFolds");
        }

        // ---- membership ----

        [Test]
        public void RoomInNoZone_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "A").rooms.Remove("Room_A2");
            AssertRejected(level, "Room_A2", "no zone");
        }

        [Test]
        public void RoomInTwoZones_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").rooms.Add("Room_A2");
            AssertRejected(level, "Room_A2", "zone 'A'", "zone 'B'");
        }

        [Test]
        public void UnknownRoomInZone_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").rooms.Add("Room_Nowhere");
            AssertRejected(level, "Zone 'B'", "Room_Nowhere");
        }

        [Test]
        public void DuplicateZoneId_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").id = "A";
            AssertRejected(level, "Duplicate zone id 'A'");
        }

        // ---- checkpoints ----

        [Test]
        public void DuplicateCheckpointId_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").checkpoints[0].id = "cp_a";
            AssertRejected(level, "cp_a", "zone 'B'");
        }

        [Test]
        public void CheckpointInRoomOfAnotherZone_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "A").checkpoints[0].roomId = "Room_B2";
            AssertRejected(level, "cp_a", "zone 'A'", "Room_B2", "zone 'B'");
        }

        [Test]
        public void CheckpointVolumeOutsideRoom_IsRejected_TouchingWallsIsFine()
        {
            LevelLayout level = Level();
            CheckpointLayout cp = ZoneById(level, "A").checkpoints[0];
            cp.center = new Vector3(2f, 0f, 0f);
            cp.size = new Vector3(2f, 4f, 2f); // reaches the east wall and the wall top exactly
            Assert.DoesNotThrow(level.Validate);
            cp.size = new Vector3(2.2f, 2f, 2f);
            AssertRejected(level, "cp_a", "zone 'A'", "volume");
        }

        [Test]
        public void CheckpointSpawnOutsideRoom_IsRejected()
        {
            LevelLayout level = Level();
            CheckpointLayout cp = ZoneById(level, "A").checkpoints[0];
            cp.spawn = new Vector3(0f, 0f, 3f);
            Assert.DoesNotThrow(level.Validate);
            cp.spawn = new Vector3(0f, 0f, 3.5f);
            AssertRejected(level, "cp_a", "zone 'A'", "spawn");
        }

        [Test]
        public void ZoneWithoutCheckpoint_IsRejected()
        {
            LevelLayout level = Level();
            Assert.DoesNotThrow(level.Validate);
            ZoneById(level, "B").checkpoints.Clear();
            AssertRejected(level, "Zone 'B'", "no checkpoint");
        }

        [Test]
        public void CheckpointInRotatableRoom_IsRejected()
        {
            LevelLayout level = Level();
            RoomLayout a2 = RoomById(level, "Room_A2");
            a2.size = new Vector3(6f, 6f, 6f);
            a2.ceiling = true;
            a2.rotation = new RotationLayout { allowedAxes = new List<string> { "X" } };
            Assert.DoesNotThrow(level.Validate);
            ZoneById(level, "A").checkpoints[0].roomId = "Room_A2";
            AssertRejected(level, "cp_a", "zone 'A'", "Room_A2", "rotatable");
        }

        [Test]
        public void CheckpointInRoomWithOtherGravity_IsRejected()
        {
            LevelLayout level = Level();
            RoomLayout a2 = RoomById(level, "Room_A2");
            a2.gravity = Vector3.left;
            a2.ceiling = true;
            Assert.DoesNotThrow(level.Validate);
            ZoneById(level, "A").checkpoints[0].roomId = "Room_A2";
            AssertRejected(level, "cp_a", "zone 'A'", "Room_A2", "gravity -Y");
        }

        [Test]
        public void CheckpointNonPositiveSize_IsRejected()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").checkpoints[0].size = new Vector3(2f, 0f, 2f);
            AssertRejected(level, "cp_b", "zone 'B'", "size");
        }

        // ---- initial connections ----

        [Test]
        public void RedLinkAcrossZones_IsRejected()
        {
            LevelLayout level = Level();
            level.connections[0].b = "B1_R";
            AssertRejected(level, "A1_R", "B1_R", "zone 'A'", "zone 'B'", "Reconfigurable");
        }

        [Test]
        public void FoldAcrossZones_IsRejected()
        {
            LevelLayout level = Level();
            level.connections[3].b = "B1_F2";
            AssertRejected(level, "A1_F", "B1_F2", "zone 'A'", "zone 'B'", "Fold");
        }

        [Test]
        public void FixedLinkAcrossZones_WithObjectTraversal_MustBePlayerOnlyAtBothEnds()
        {
            LevelLayout level = Level();
            level.objectTraversal = true;
            AssertRejected(level, "A1_X", "B1_X", "PlayerOnly");
            Door(level, "A1_X").passes = nameof(DoorPasses.PlayerOnly);
            AssertRejected(level, "A1_X", "B1_X", "PlayerOnly");
            Door(level, "B1_X").passes = nameof(DoorPasses.PlayerOnly);
            Assert.DoesNotThrow(level.Validate);
        }

        [Test]
        public void FixedLinkAcrossZones_WithoutObjectTraversal_IsAllowed()
        {
            LevelLayout level = Level();
            Assert.IsFalse(level.objectTraversal);
            Assert.AreNotEqual(level.ZoneOf("Room_A1"), level.ZoneOf("Room_B1"));
            Assert.DoesNotThrow(level.Validate);
        }

        [Test]
        public void ZoneOnAConnection_IsRejected()
        {
            LevelLayout level = Level();
            level.connections[0].zone = "A";
            AssertRejected(level, "A1_R", "zone");
        }

        [Test]
        public void InitialFoldsPerZone_RespectTheZoneCap_NotTheLevelCap()
        {
            LevelLayout level = Level();
            level.connections.Add(new ConnectionLayout { a = "B1_F2", b = "B2_F2" });
            Assert.AreEqual(1, level.maxActiveFolds);
            Assert.DoesNotThrow(level.Validate, "3 initial folds level-wide, but at most 2 per zone");
            level.connections.Add(new ConnectionLayout { a = "A1_F2", b = "A2_F2" });
            AssertRejected(level, "zone 'A'", "maxActiveFolds 1");
        }

        // ---- cuts ----

        [Test]
        public void CutPairAcrossZones_MustNameOneOfItsZones()
        {
            LevelLayout level = Level();
            level.cuts[0].zone = null;
            AssertRejected(level, "A1_Cut", "B1_Cut", "'A' or 'B'");
            level.cuts[0].zone = "C";
            AssertRejected(level, "A1_Cut", "zone 'C'");
            level.cuts[0].zone = "B";
            Assert.DoesNotThrow(level.Validate);
            Assert.AreEqual("B", level.CutZoneOf(level.cuts[0]));
        }

        [Test]
        public void CutPairInsideOneZone_MayOmitZone_ButNotNameAnother()
        {
            LevelLayout level = Level();
            ZoneById(level, "B").rooms.Remove("Room_B1");
            ZoneById(level, "A").rooms.Add("Room_B1");
            ZoneById(level, "B").checkpoints[0].roomId = "Room_B2"; // zone B keeps a checkpoint (S3 rule)
            level.connections.RemoveAt(1); // the fixed A1_X <-> B1_X link would now be inside zone A anyway
            level.connections.RemoveAt(1); // B1_F <-> B2_F would now cross zones
            level.cuts[0].zone = null;
            Assert.DoesNotThrow(level.Validate);
            Assert.AreEqual("A", level.CutZoneOf(level.cuts[0]));
            level.cuts[0].zone = "B";
            AssertRejected(level, "A1_Cut", "zone 'B'", "zone 'A'");
        }

        [Test]
        public void ZoneOnACutPair_WithoutZones_IsRejected()
        {
            LevelLayout level = Level();
            level.zones.Clear();
            level.connections.RemoveAt(3); // two initial folds exceed the level-wide cap without zones
            level.cuts[0].zone = null;
            Assert.DoesNotThrow(level.Validate);
            level.cuts[0].zone = "A";
            AssertRejected(level, "A1_Cut", "no zones");
        }

        // ---- power ----

        [Test]
        public void PowerBetweenZones_MustBeAcyclic()
        {
            LevelLayout level = Level();
            RoomLayout b2 = RoomById(level, "Room_B2");
            b2.fixtures.Add(new FixtureLayout
            {
                id = "S_B", type = FixtureLayout.SensorType, face = "Floor", center = new Vector3(-1.5f, 0f, 1.5f),
                powers = new List<string> { "B1_X" }
            });
            Assert.DoesNotThrow(level.Validate, "B -> B is not a cycle between zones");
            b2.fixtures[0].powers.Add("A2_X");
            AssertRejected(level, "cycle", "A -> B -> A");
        }

        // ---- X3 room overlap ----

        [Test]
        public void TouchingRooms_AreAllowed_OverlappingRoomsAreRejected()
        {
            LevelLayout level = Level();
            Bounds a = LevelLayout.OuterBounds(RoomById(level, "Room_A1"));
            Bounds b = LevelLayout.OuterBounds(RoomById(level, "Room_B1"));
            Assert.AreEqual(a.max.x, b.min.x, 1e-5f, "the base level's rooms share faces");
            Assert.DoesNotThrow(level.Validate);
            RoomById(level, "Room_B2").position = new Vector3(6.49f, 0f, -6.5f);
            AssertRejected(level, "Room_A2", "Room_B2", "zone 'A'", "zone 'B'", "overlap");
        }

        [Test]
        public void OverlapWithinTolerance_IsTouching()
        {
            LevelLayout level = Level();
            RoomById(level, "Room_B2").position = new Vector3(6.5f - 0.0005f, 0f, -6.5f);
            Assert.DoesNotThrow(level.Validate);
        }

        [Test]
        public void OverlappingRooms_WithoutZones_AreNotChecked()
        {
            LevelLayout level = Level();
            level.zones.Clear();
            level.cuts[0].zone = null;
            level.connections.RemoveAt(3);
            RoomById(level, "Room_B2").position = new Vector3(5f, 0f, -6.5f);
            Assert.DoesNotThrow(level.Validate);
        }

        [Test]
        public void OuterBounds_FollowTheSolverShell()
        {
            var open = new RoomLayout { roomId = "R", position = new Vector3(1f, 2f, 3f), size = new Vector3(6f, 4f, 8f), wallThickness = 0.5f };
            Bounds b = LevelLayout.OuterBounds(open);
            Assert.AreEqual(new Vector3(1f - 3.5f, 2f - 0.5f, 3f - 4.5f), b.min);
            Assert.AreEqual(new Vector3(1f + 3.5f, 2f + 4f, 3f + 4.5f), b.max, "no ceiling slab");

            open.ceiling = true;
            Assert.AreEqual(2f + 4.5f, LevelLayout.OuterBounds(open).max.y, 1e-5f, "ceiling slab on top");

            // A rotatable room is a ceilinged cube: its box is the cube of edge s + 2t about the pivot, pose-independent.
            var cube = new RoomLayout { roomId = "C", position = Vector3.zero, size = Vector3.one * 8f, ceiling = true };
            cube.rotation.allowedAxes.Add("X");
            Bounds c = LevelLayout.OuterBounds(cube);
            Assert.AreEqual(cube.CellCenter, c.center);
            Assert.AreEqual(Vector3.one * 8.5f, c.size);

            // The bounds match the union of every solid box the solver builds (walls, floor, ceiling).
            var solved = new RoomLayout { roomId = "S", size = new Vector3(6f, 4f, 6f), ceiling = true };
            solved.doors.Add(new DoorLayout { socketId = "S_1", wall = "North" });
            Bounds union = default;
            bool first = true;
            foreach (BoxSpec box in GreyboxRoomSolver.SolveBoxes(solved))
            {
                if (box.Part != GreyboxPart.Wall && box.Part != GreyboxPart.Floor && box.Part != GreyboxPart.Ceiling) continue;
                var bb = new Bounds(box.Center, box.Size);
                if (first) { union = bb; first = false; } else union.Encapsulate(bb);
            }
            Bounds outer = LevelLayout.OuterBounds(solved);
            Assert.That(Vector3.Distance(union.min, outer.min), Is.LessThan(1e-4f), $"{union.min} vs {outer.min}");
            Assert.That(Vector3.Distance(union.max, outer.max), Is.LessThan(1e-4f), $"{union.max} vs {outer.max}");
        }

        [Test]
        public void OuterBounds_ExteriorRoom_IsTheVolumePlusTheGravitySlab()
        {
            var ext = new RoomLayout { roomId = "O", type = RoomTypes.Exterior, size = new Vector3(10f, 6f, 10f), wallThickness = 0.25f };
            Bounds b = LevelLayout.OuterBounds(ext);
            Assert.AreEqual(new Vector3(-5.25f, -0.25f, -5.25f), b.min);
            Assert.AreEqual(new Vector3(5.25f, 6f, 5.25f), b.max);
        }
    }
}
