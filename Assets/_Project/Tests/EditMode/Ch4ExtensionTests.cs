using System;
using System.Collections.Generic;
using System.Linq;
using NullSpace.Player;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Ch4 big-level systems design §6: X1 always-open doorways (<c>cuts</c> pair with <c>"open": true</c>), X2 sun
    /// occlusion (<see cref="SunOcclusion"/>), and the zoned fall-out rule of <see cref="PlayerRespawn"/>.
    /// </summary>
    public class Ch4ExtensionTests
    {
        // ---------------- X1 ----------------

        /// <summary>Two touching 6×4×6 rooms, A at the origin and B east of it, a cut pair through the shared wall.</summary>
        static LevelLayout TwoRooms(bool open, float bOffset = -1.5f)
        {
            var a = new RoomLayout { roomId = "Room_A", position = Vector3.zero, size = new Vector3(6f, 4f, 6f) };
            var b = new RoomLayout { roomId = "Room_B", position = new Vector3(6.5f, 0f, 0f), size = new Vector3(6f, 4f, 6f) };
            a.doors.Add(new DoorLayout { socketId = "A_O", wall = "East", offset = -1.5f, kind = DoorKinds.Cut });
            b.doors.Add(new DoorLayout { socketId = "B_O", wall = "West", offset = bOffset, kind = DoorKinds.Cut });
            a.doors.Add(new DoorLayout { socketId = "A_R", wall = "South", kind = DoorKinds.Reconfigurable });
            b.doors.Add(new DoorLayout { socketId = "B_R", wall = "South", kind = DoorKinds.Reconfigurable });
            a.doors.Add(new DoorLayout { socketId = "A_F", wall = "North", kind = DoorKinds.Fold });
            b.doors.Add(new DoorLayout { socketId = "B_F", wall = "North", kind = DoorKinds.Fold });
            var level = new LevelLayout { levelId = "Test_Open", rooms = new List<RoomLayout> { a, b } };
            level.cuts.Add(new ConnectionLayout { a = "A_O", b = "B_O", open = open });
            return level;
        }

        static RoomGraph Graph(LevelLayout level)
        {
            level.Validate();
            RoomGraph graph = RoomGraph.FromLayout(level);
            foreach (RoomNode room in graph.Rooms) graph.DiscoverRoom(room.RoomId);
            return graph;
        }

        [Test]
        public void OpenDoorway_FlagsBothSockets_GraphStartsOpenAndLinked()
        {
            LevelLayout level = TwoRooms(open: true);
            RoomGraph g = Graph(level);
            Assert.IsTrue(ZoneTestLevels.Door(level, "A_O").IsOpenDoorway);
            Assert.IsTrue(ZoneTestLevels.Door(level, "B_O").IsOpenDoorway);
            foreach (string id in new[] { "A_O", "B_O" })
            {
                Assert.IsTrue(g.IsOpenDoorway(id), id);
                Assert.IsTrue(g.IsCut(id) && g.IsPhysical(id), id + " is a physical opening from the start");
            }
            Assert.AreEqual("B_O", g.PartnerOf("A_O"));
            Assert.AreEqual("A_O", g.PartnerOf("B_O"));
            int cuts = 0;
            g.CutsChanged += (x, y) => cuts++;
            Assert.AreEqual(CutRejection.AlreadyCut, g.Cut("A_O"));
            Assert.AreEqual(0, cuts);

            LevelLayout plain = TwoRooms(open: false);
            RoomGraph p = Graph(plain);
            Assert.IsFalse(ZoneTestLevels.Door(plain, "A_O").IsOpenDoorway);
            Assert.IsFalse(p.IsCut("A_O") || p.IsOpenDoorway("A_O"));
            Assert.IsNull(p.PartnerOf("A_O"));
        }

        [Test]
        public void OpenDoorway_IsNeverAConnectOrFoldTarget()
        {
            RoomGraph g = Graph(TwoRooms(open: true));
            Assert.AreEqual(ConnectRejection.NotReconfigurable, g.CheckConnect("A_R", "B_O"));
            Assert.AreEqual(ConnectRejection.NotReconfigurable, g.CheckConnect("A_O", "B_R"));
            Assert.AreEqual(FoldRejection.NotFoldPanel, g.CheckFold("A_F", "B_O"));
            Assert.AreEqual(FoldRejection.NotFoldPanel, g.CheckFold("A_O", "B_F"));
        }

        [Test]
        public void OpenDoorway_SurvivesRestoreResetAndImport()
        {
            RoomGraph g = Graph(TwoRooms(open: true));
            RoomGraph.Snapshot initial = g.TakeSnapshot();
            g.Restore(initial);
            Assert.IsTrue(g.IsCut("A_O") && g.PartnerOf("A_O") == "B_O", "Restore");
            g.ResetSockets(new[] { "A_O", "B_O", "A_R" }, initial);
            Assert.IsTrue(g.IsCut("B_O") && g.PartnerOf("B_O") == "A_O", "ResetSockets");

            RoomGraph.SnapshotData data = g.Export(initial);
            CollectionAssert.AreEqual(new[] { "A_O", "B_O" }, data.cut);
            // A snapshot that forgot the doorway still restores it open (the doorway is not state).
            var stale = new RoomGraph.SnapshotData();
            g.Restore(g.Import(stale));
            Assert.IsTrue(g.IsCut("A_O") && g.IsCut("B_O") && g.PartnerOf("A_O") == "B_O", "Import of a snapshot without it");
            var bad = new RoomGraph.SnapshotData();
            bad.links.Add(new RoomGraph.SnapshotLink { a = "A_O", b = "B_R" });
            Assert.Throws<FormatException>(() => g.Import(bad));
        }

        [Test]
        public void OpenDoorway_Validation_NamesLevelAndPair()
        {
            LevelLayout misaligned = TwoRooms(open: true, bOffset: 1.5f);
            var e = Assert.Throws<FormatException>(() => misaligned.Validate());
            StringAssert.Contains("Test_Open", e.Message);
            StringAssert.Contains("Open doorway", e.Message);
            StringAssert.Contains("'A_O' <-> 'B_O'", e.Message);

            LevelLayout onConnection = TwoRooms(open: false);
            onConnection.connections.Add(new ConnectionLayout { a = "A_R", b = "B_R", open = true });
            e = Assert.Throws<FormatException>(() => onConnection.Validate());
            StringAssert.Contains("Test_Open", e.Message);
            StringAssert.Contains("'A_R' <-> 'B_R'", e.Message);
            StringAssert.Contains("open", e.Message);

            // Zones: the shared-wall pair of the zone test level joins zone A and zone B: an open doorway may not.
            LevelLayout zoned = ZoneTestLevels.Level();
            zoned.cuts[0].open = true;
            e = Assert.Throws<FormatException>(() => zoned.Validate());
            StringAssert.Contains(ZoneTestLevels.LevelId, e.Message);
            StringAssert.Contains("Open doorway 'A1_Cut'", e.Message);
            StringAssert.Contains("crosses zones", e.Message);
        }

        [Test]
        public void OpenDoorway_Geometry_NoPanelNoEdges_VisualFrame_SameCollisionAsACutOpening()
        {
            LevelLayout openLevel = TwoRooms(open: true), cutLevel = TwoRooms(open: false);
            openLevel.Validate();
            cutLevel.Validate();
            RoomLayout Room(bool isOpen) => (isOpen ? openLevel : cutLevel).rooms[0];
            List<BoxSpec> open = GreyboxRoomSolver.SolveBoxes(Room(true)), cut = GreyboxRoomSolver.SolveBoxes(Room(false));
            Assert.IsFalse(open.Any(b => b.Name.StartsWith("CutPanel_A_O") || b.Name.StartsWith("CutEdge_A_O") || b.Name == "Membrane_A_O"));
            Assert.IsTrue(cut.Any(b => b.Name == "CutPanel_A_O"), "the plain cut pair still has its panel");
            List<BoxSpec> frame = open.Where(b => b.Name.StartsWith("OpenFrame_A_O_")).ToList();
            Assert.AreEqual(4, frame.Count);
            Assert.IsTrue(frame.All(b => !b.HasCollider && b.Part == GreyboxPart.BandLine));
            // Collision: exactly what a cut pair has after cutting (its panel collider switched off).
            string Describe(BoxSpec b) => $"{b.Name} {b.Center} {b.CollisionSize}";
            CollectionAssert.AreEqual(cut.Where(b => b.HasCollider && b.Part != GreyboxPart.CutPanel).Select(Describe),
                open.Where(b => b.HasCollider).Select(Describe));
        }

        // ---------------- X2 ----------------

        static RoomLayout Box(string id, Vector3 position, Vector3 size, bool ceiling = true) =>
            new RoomLayout { roomId = id, position = position, size = size, ceiling = ceiling };

        /// <summary>U (8×4×8) at the origin with a ceiling skylight at its centre, O (8×4×8) stacked on it (touching).</summary>
        static LevelLayout Stack(Action<RoomLayout> over, Vector3? sun = null)
        {
            RoomLayout u = Box("Room_U", Vector3.zero, new Vector3(8f, 4f, 8f));
            u.apertures.Add(new ApertureLayout { id = "Sky_U", wall = "Ceiling", size = 1.2f });
            RoomLayout o = Box("Room_O", new Vector3(0f, 4.5f, 0f), new Vector3(8f, 4f, 8f));
            over(o);
            var level = new LevelLayout { levelId = "Test_Sun", rooms = new List<RoomLayout> { u, o } };
            level.sun = new SunLayout { direction = sun ?? Vector3.down, occlusion = true };
            level.Validate();
            return level;
        }

        static Vector3 SkyU(LevelLayout level) =>
            GreyboxRoomSolver.ApertureCenter(level.rooms[0], level.rooms[0].apertures[0]) + level.rooms[0].position;

        static bool Occluded(LevelLayout level, Func<string, SunOpeningState> doors = null,
            Dictionary<string, Quaternion> poses = null)
        {
            SunOcclusion model = SunOcclusion.FromLayout(level);
            Matrix4x4 ToLocal(string id)
            {
                RoomLayout room = level.rooms.Find(r => r.roomId == id);
                Quaternion q = poses != null && poses.TryGetValue(id, out Quaternion p) ? p : Quaternion.identity;
                Vector3 root = RoomRotationMath.RootPositionFor(room.CellCenter, room.LocalPivot, q);
                return Matrix4x4.TRS(root, q, Vector3.one).inverse;
            }
            return model.IsOccluded("Room_U", SkyU(level), level.sun.direction.normalized, ToLocal,
                doors ?? (_ => SunOpeningState.Closed), out _);
        }

        [Test]
        public void Occlusion_SolidRoomAbove_Blocks_ApertureChainOrOpenTop_Passes()
        {
            Assert.IsTrue(Occluded(Stack(o => { })), "solid slab above");
            Assert.IsTrue(Occluded(Stack(o => o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", size = 1.2f }))),
                "a floor hole alone: the ceiling still blocks");
            Assert.IsFalse(Occluded(Stack(o =>
            {
                o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", size = 1.2f });
                o.apertures.Add(new ApertureLayout { id = "C", wall = "Ceiling", size = 0.6f });
            })), "floor and ceiling holes on the line");
            Assert.IsTrue(Occluded(Stack(o =>
            {
                o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", size = 1.2f });
                o.apertures.Add(new ApertureLayout { id = "C", wall = "Ceiling", offset = 1f, size = 0.6f });
            })), "ceiling hole off the line");
            Assert.IsFalse(Occluded(Stack(o =>
            {
                o.ceiling = false;
                o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", size = 1.2f });
            })), "open-top room");
        }

        [Test]
        public void Occlusion_Doors_ByState_ConnectedOnlyWhereTheLightComesIn()
        {
            // Floor hatch of O on the line + ceiling skylight: the line ENTERS O through the hatch (the light would
            // leave O through it, i.e. be mapped elsewhere): only a physical opening lets it through.
            LevelLayout hatchBelow = Stack(o =>
            {
                o.doors.Add(new DoorLayout { socketId = "O_H", wall = "Floor", up = "North" });
                o.apertures.Add(new ApertureLayout { id = "C", wall = "Ceiling", size = 0.6f });
            });
            Assert.IsTrue(Occluded(hatchBelow, _ => SunOpeningState.Closed));
            Assert.IsTrue(Occluded(hatchBelow, _ => SunOpeningState.LightInOnly));
            Assert.IsFalse(Occluded(hatchBelow, _ => SunOpeningState.Open));
            // Ceiling hatch of O + floor skylight: the line LEAVES O through the hatch, so the light comes in through
            // it from outside — a connected door is a plain hole that way (beam rule: only departures map).
            LevelLayout hatchAbove = Stack(o =>
            {
                o.doors.Add(new DoorLayout { socketId = "O_H", wall = "Ceiling", up = "North" });
                o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", size = 1.2f });
            });
            Assert.IsTrue(Occluded(hatchAbove, _ => SunOpeningState.Closed));
            Assert.IsFalse(Occluded(hatchAbove, _ => SunOpeningState.LightInOnly));
            Assert.IsFalse(Occluded(hatchAbove, _ => SunOpeningState.Open));
        }

        [Test]
        public void Occlusion_ObliqueSun_ThroughAWindowAndAWall()
        {
            // Sun (1,−1,0): the line from Sky_U (0, 4.125, 0) climbs toward −X. O is shifted west so the line enters its
            // floor at x = −0.125.. and (O 6 m tall) leaves through its west wall at y = 8.125..8.375 (local 3.625..3.875).
            Vector3 sun = new Vector3(1f, -1f, 0f);
            LevelLayout solid = Stack(o => { }, sun);
            Assert.IsTrue(Occluded(solid));
            LevelLayout holes = Stack(o =>
            {
                o.size = new Vector3(8f, 6f, 8f);
                o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", offset = -0.25f, size = 0.8f });
                o.windows.Add(new WindowLayout { wall = "West", offset = 0f, elevation = 3f, width = 2f, height = 1.2f });
            }, sun);
            Assert.IsFalse(Occluded(holes), "floor hole + window on the line (glass never blocks light)");
            LevelLayout lowWindow = Stack(o =>
            {
                o.size = new Vector3(8f, 6f, 8f);
                o.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", offset = -0.25f, size = 0.8f });
                o.windows.Add(new WindowLayout { wall = "West", offset = 0f, elevation = 0.5f, width = 2f, height = 1.2f });
            }, sun);
            Assert.IsTrue(Occluded(lowWindow), "window below the line");
            // A room beside the line, or behind the skylight, never blocks.
            RoomLayout u = Box("Room_U", Vector3.zero, new Vector3(8f, 4f, 8f));
            u.apertures.Add(new ApertureLayout { id = "Sky_U", wall = "Ceiling", size = 1.2f });
            var level = new LevelLayout
            {
                levelId = "Test_Sun", sun = new SunLayout { direction = sun, occlusion = true },
                rooms = new List<RoomLayout> { u, Box("Room_E", new Vector3(8.5f, 0f, 0f), new Vector3(8f, 6f, 8f)),
                    Box("Room_N", new Vector3(0f, 4.5f, 8.5f), new Vector3(8f, 4f, 8f)) }
            };
            level.Validate();
            Assert.IsFalse(Occluded(level));
        }

        [Test]
        public void Occlusion_RotatableRoom_FollowsItsPose()
        {
            // O is a 6 m rotatable cube on U; floor and ceiling skylights 1.5 m east of centre (local x = 1.5). The line
            // from Sky_U (at x = 1.5, sun straight down) passes only in poses that keep both holes over x = 1.5.
            LevelLayout level = Stack(o => { }, Vector3.down);
            RoomLayout u = level.rooms[0];
            u.apertures[0].offset = 1.5f;
            RoomLayout cube = Box("Room_O", new Vector3(0f, 4.5f, 0f), new Vector3(6f, 6f, 6f));
            cube.rotation = new RotationLayout { allowedAxes = new List<string> { "X", "Z" } };
            cube.apertures.Add(new ApertureLayout { id = "F", wall = "Floor", offset = 1.5f, size = 0.6f });
            cube.apertures.Add(new ApertureLayout { id = "C", wall = "Ceiling", offset = 1.5f, size = 0.6f });
            level.rooms[1] = cube;
            level.Validate();
            int open = 0;
            foreach (RoomPose pose in RoomPose.All24)
            {
                bool occluded = Occluded(level, null, new Dictionary<string, Quaternion> { ["Room_O"] = pose.Rotation });
                if (!occluded) open++;
                if (pose.Index == RoomPose.Identity.Index) Assert.IsFalse(occluded, "identity: both holes over the skylight");
            }
            // Identity, and the half turn about X (floor ↔ ceiling swap, x kept); every other pose moves a hole off x = 1.5.
            Assert.AreEqual(2, open);
        }

        /// <summary>2026-11-17 (chapter 4 playground): an exterior cell with gravity -Y is allowed and never blocks (its
        /// only solid part is the ground slab, under every skylight); a sideways-gravity exterior is still rejected.</summary>
        [Test]
        public void Occlusion_ExteriorRoom_GroundGravity_IsSkipped_SidewaysIsRejected()
        {
            LevelLayout level = Stack(o => { });
            level.rooms[1] = new RoomLayout
            {
                roomId = "Room_X", position = new Vector3(0f, 4.5f, 0f), size = new Vector3(8f, 10f, 8f),
                type = RoomTypes.Exterior, ceiling = false
            };
            Assert.DoesNotThrow(() => level.Validate(), "an exterior cell with gravity -Y");
            Assert.IsFalse(Occluded(level), "an exterior cell right above the skylight does not block it");
            level.rooms[1].gravity = Vector3.left;
            var e = Assert.Throws<FormatException>(() => level.Validate());
            StringAssert.Contains("sun.occlusion", e.Message);
            StringAssert.Contains("Room_X", e.Message);
            level.sun.occlusion = false;
            Assert.DoesNotThrow(() => level.Validate(), "the same level without occlusion is valid");
        }

        // ---------------- fall-out rule ----------------

        [Test]
        public void FallOut_WithoutArea_IsTheOldSpawnDistance_WithArea_IsDistanceOutsideTheLevel()
        {
            Vector3 spawn = Vector3.zero;
            Assert.IsFalse(PlayerRespawn.IsOutOfLevel(new Vector3(0f, -59f, 0f), spawn, 60f, false, default, 0f));
            Assert.IsTrue(PlayerRespawn.IsOutOfLevel(new Vector3(0f, -61f, 0f), spawn, 60f, false, default, 0f));
            var area = new Bounds();
            area.SetMinMax(new Vector3(-5f, -0.25f, -5f), new Vector3(100f, 24f, 5f));
            Assert.IsFalse(PlayerRespawn.IsOutOfLevel(new Vector3(90f, 1f, 0f), spawn, 60f, true, area, 20f),
                "inside a large level, far from the spawn");
            Assert.IsFalse(PlayerRespawn.IsOutOfLevel(new Vector3(90f, -20f, 0f), spawn, 60f, true, area, 20f));
            Assert.IsTrue(PlayerRespawn.IsOutOfLevel(new Vector3(90f, -20.5f, 0f), spawn, 60f, true, area, 20f));
        }
    }
}
