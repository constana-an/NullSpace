using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class FixtureLayoutTests
    {
        const float Eps = 1e-4f;

        // S7B Phase 1 data contract; geometry and initial positions from Levels_v0.2 §4.4 / §4.12.
        const string ObjectsJson = @"{
          ""levelId"": ""FixtureContract"",
          ""rooms"": [{
            ""roomId"": ""Room_R"", ""size"": {""x"":8,""y"":8,""z"":8},
            ""ceiling"": true, ""rotation"": {""allowedAxes"":[""X""]},
            ""doors"": [
              {""socketId"":""Socket_R_01"",""wall"":""South""},
              {""socketId"":""Socket_R_02"",""wall"":""Ceiling"",""offsetZ"":2.75,""up"":""South"",""powered"":false}
            ],
            ""fixtures"": [
              {""id"":""Ridge_R_01"",""type"":""Block"",""center"":{""y"":0.3,""z"":-0.5},""size"":{""x"":8,""y"":0.6,""z"":0.3}},
              {""id"":""Tray_R_01"",""type"":""Tray"",""face"":""North"",""center"":{""x"":1.5,""y"":2},
               ""inner"":1.6,""rim"":0.2,""depth"":0.6,""plate"":{""id"":""Plate_R_01"",""powers"":[""Socket_R_02"",""Socket_X_01""]}}
            ]
          },{
            ""roomId"":""Room_X"",""size"":{""x"":8,""y"":4,""z"":8},
            ""doors"":[{""socketId"":""Socket_X_01"",""wall"":""West""}]
          }],
          ""objects"":[{""id"":""Box_01"",""type"":""Box"",""roomId"":""Room_R"",""position"":{""x"":-2.5,""y"":0,""z"":2},""size"":1}]
        }";

        static LevelLayout ObjectsLevel() => LevelLayout.FromJson(ObjectsJson);

        static RoomLayout EmptyRoom(bool rotatable = true) => new RoomLayout
        {
            roomId = "Room_R", size = new Vector3(8f, 8f, 8f), ceiling = true,
            rotation = new RotationLayout { allowedAxes = rotatable ? new List<string> { "X" } : new List<string>() }
        };

        static FixtureLayout Block() => new FixtureLayout
        {
            id = "Block_01", type = "Block", center = new Vector3(0f, 0.5f, 0f), size = Vector3.one
        };

        static FixtureLayout Tray() => new FixtureLayout
        {
            id = "Tray_R_01", type = "Tray", face = "North", center = new Vector3(1.5f, 2f, 0f),
            inner = 1.6f, rim = 0.2f, depth = 0.6f,
            plate = new PlateLayout { id = "Plate_R_01" }
        };

        static void AssertVector(Vector3 expected, Vector3 actual, string message)
            => Assert.Less((expected - actual).magnitude, Eps, message);

        [Test]
        public void Json_ParsesBlockTrayPlatePowersAndObject()
        {
            LevelLayout level = ObjectsLevel();
            RoomLayout room = level.rooms[0];
            Assert.AreEqual(2, room.fixtures.Count);
            FixtureLayout block = room.fixtures[0];
            Assert.AreEqual("Ridge_R_01", block.id);
            Assert.AreEqual("Block", block.type);
            Assert.IsFalse(block.IsTray);
            AssertVector(new Vector3(0f, 0.3f, -0.5f), block.center, "Block center is its volume centre");
            AssertVector(new Vector3(8f, 0.6f, 0.3f), block.size, "Block side lengths");
            FixtureLayout tray = room.fixtures[1];
            Assert.AreEqual("Tray_R_01", tray.id);
            Assert.AreEqual("Tray", tray.type);
            Assert.IsTrue(tray.IsTray);
            Assert.AreEqual("North", tray.face);
            Assert.AreEqual(WallSide.North, tray.FaceSide);
            AssertVector(new Vector3(1.5f, 2f, 0f), tray.center, "Tray along-wall offset and inner centre height");
            Assert.AreEqual(1.6f, tray.inner, Eps);
            Assert.AreEqual(0.2f, tray.rim, Eps);
            Assert.AreEqual(0.6f, tray.depth, Eps);
            Assert.AreEqual("Plate_R_01", tray.plate.id);
            CollectionAssert.AreEqual(new[] { "Socket_R_02", "Socket_X_01" }, tray.plate.powers);
            Assert.AreEqual(1, level.objects.Count);
            ObjectLayout box = level.objects.Single();
            Assert.AreEqual("Box_01", box.id);
            Assert.AreEqual("Box", box.type);
            Assert.AreEqual("Room_R", box.roomId);
            AssertVector(new Vector3(-2.5f, 0f, 2f), box.position, "Object position is its bottom centre");
            Assert.AreEqual(1f, box.size, Eps);
        }

        [Test]
        public void Json_OmittedTrayDimensionsObjectSizeAndPlatePowersUseContractDefaults()
        {
            const string json = @"{
              ""levelId"":""Defaults"",
              ""rooms"":[{""roomId"":""Room_R"",""size"":{""x"":8,""y"":8,""z"":8},""ceiling"":true,
                ""rotation"":{""allowedAxes"":[""X""]},""fixtures"": [
                  {""id"":""Tray_01"",""type"":""Tray"",""face"":""North"",""center"":{""y"":2},""plate"":{""id"":""Plate_01""}},
                  {""id"":""Block_01"",""type"":""Block"",""center"":{""y"":0.5},""size"":{""x"":1,""y"":1,""z"":1}}
                ]}],
              ""objects"":[{""id"":""Box_01"",""type"":""Box"",""roomId"":""Room_R"",""position"":{""x"":-2}}]
            }";
            LevelLayout level = LevelLayout.FromJson(json);
            FixtureLayout tray = level.rooms[0].fixtures[0];
            Assert.AreEqual(1.6f, tray.inner, Eps);
            Assert.AreEqual(0.2f, tray.rim, Eps);
            Assert.AreEqual(0.6f, tray.depth, Eps);
            Assert.IsNotNull(tray.plate.powers);
            Assert.IsEmpty(tray.plate.powers);
            Assert.IsFalse(level.rooms[0].fixtures[1].HasPlate);
            Assert.AreEqual(1f, level.objects[0].size, Eps);
        }

        // Comic_v2 furniture: a Block's optional "look" is visual only (the collider is still the plain box).
        [Test]
        public void Json_BlockLookParsesAndDefaultsToNone()
        {
            const string json = @"{
              ""levelId"":""Looks"",
              ""rooms"":[{""roomId"":""Room_H"",""size"":{""x"":8,""y"":4,""z"":8},""ceiling"":true,""fixtures"": [
                  {""id"":""Bench_H"",""type"":""Block"",""look"":""bench"",""center"":{""x"":3,""y"":0.2},""size"":{""x"":0.5,""y"":0.4,""z"":2}},
                  {""id"":""Plain_H"",""type"":""Block"",""center"":{""x"":-3,""y"":0.5},""size"":{""x"":1,""y"":1,""z"":1}}
                ]}]
            }";
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.AreEqual("bench", level.rooms[0].fixtures[0].look);
            Assert.IsTrue(level.rooms[0].fixtures[0].HasLook);
            Assert.IsFalse(level.rooms[0].fixtures[1].HasLook);
        }

        [TestCase("sofa", false, "unknown look 'sofa'")]
        [TestCase("Bench", false, "unknown look 'Bench'")]
        [TestCase("bench", true, "not allowed in a rotatable room")]
        public void Json_RejectsBadLook_NamingLevelRoomAndFixture(string look, bool rotatable, string expected)
        {
            string json = @"{
              ""levelId"":""BadLook"",
              ""rooms"":[{""roomId"":""Room_Q"",""size"":{""x"":8,""y"":8,""z"":8},""ceiling"":true,"
                + (rotatable ? @"""rotation"":{""allowedAxes"":[""X""]}," : "") + @"""fixtures"": [
                  {""id"":""Thing_Q"",""type"":""Block"",""look"":""" + look + @""",""center"":{""x"":3,""y"":0.2},""size"":{""x"":0.5,""y"":0.4,""z"":2}}
                ]}]
            }";
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains("Level 'BadLook'", e.Message);
            StringAssert.Contains("Room_Q", e.Message);
            StringAssert.Contains("Thing_Q", e.Message);
            StringAssert.Contains(expected, e.Message);
        }

        [Test]
        public void Room_RejectsLookOnATray()
        {
            RoomLayout room = EmptyRoom(rotatable: false);
            FixtureLayout tray = Tray();
            tray.look = "crates";
            room.fixtures.Add(tray);
            var e = Assert.Throws<FormatException>(() => room.Validate());
            StringAssert.Contains("only Block fixtures", e.Message);
        }

        // S7B RoomLayout.Validate: the entire fixture, including Tray rims and depth, stays indoors.
        [TestCase(-4f, 0.5f, 0f)]
        [TestCase(4f, 0.5f, 0f)]
        [TestCase(0f, 0f, 0f)]
        [TestCase(0f, 8f, 0f)]
        [TestCase(0f, 0.5f, -4f)]
        [TestCase(0f, 0.5f, 4f)]
        public void Room_RejectsBlockOutsideInterior(float x, float y, float z)
        {
            RoomLayout room = EmptyRoom();
            FixtureLayout block = Block();
            block.center = new Vector3(x, y, z);
            room.fixtures.Add(block);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase(-3.1f, 2f, 0.6f)]
        [TestCase(3.1f, 2f, 0.6f)]
        [TestCase(1.5f, 0.9f, 0.6f)]
        [TestCase(1.5f, 7.1f, 0.6f)]
        [TestCase(1.5f, 2f, 8.1f)]
        public void Room_RejectsTrayRimOrDepthOutsideInterior(float offset, float height, float depth)
        {
            RoomLayout room = EmptyRoom();
            FixtureLayout tray = Tray();
            tray.center = new Vector3(offset, height, 0f);
            tray.depth = depth;
            room.fixtures.Add(tray);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase(0f, 3.95f)] // opening itself
        [TestCase(1.18f, 3.95f)] // only the 0.15 m jamb, outside the 2.2 m clear opening
        [TestCase(0f, 3.5f)] // indoor approach region, clear of the wall/frame volume
        public void Room_RejectsFixtureInDoorOpeningFrameOrApproach(float x, float z)
        {
            RoomLayout room = EmptyRoom();
            room.doors.Add(new DoorLayout { socketId = "Socket_R_01", wall = "North" });
            room.fixtures.Add(new FixtureLayout
            {
                id = "Block_01", type = "Block", center = new Vector3(x, 1f, z), size = Vector3.one * 0.08f
            });
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Room_RejectsTrayOverlappingDoor()
        {
            RoomLayout room = EmptyRoom();
            room.fixtures.Add(Tray());
            room.doors.Add(new DoorLayout { socketId = "Socket_R_01", wall = "North", offset = 1.5f, elevation = 1f });
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Room_AllowsFixtureTouchingDoorFrameAndApproachBounds()
        {
            RoomLayout room = EmptyRoom();
            room.doors.Add(new DoorLayout { socketId = "Socket_R_01", wall = "North" });
            FixtureLayout block = Block();
            // Door plus jamb ends at x=1.25; the Block starts there, inside the approach depth.
            block.center = new Vector3(1.75f, 0.5f, 3.5f);
            room.fixtures.Add(block);
            Assert.DoesNotThrow(() => room.Validate(), "a shared boundary face is not an overlap");
        }

        [TestCase("Floor", 0f, 0.1f)]
        [TestCase("Floor", 1.18f, 0.1f)]
        [TestCase("Ceiling", 0f, 7.9f)]
        [TestCase("Ceiling", 1.18f, 7.9f)]
        public void Room_RejectsFixtureInHatchFrameOrApproach(string wall, float x, float y)
        {
            RoomLayout room = EmptyRoom();
            room.doors.Add(new DoorLayout { socketId = "Socket_R_01", wall = wall, up = "South" });
            room.fixtures.Add(new FixtureLayout
            {
                id = "Block_01", type = "Block", center = new Vector3(x, y, 0f), size = Vector3.one * 0.08f
            });
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Room_RejectsDuplicateFixtureId()
        {
            RoomLayout room = EmptyRoom();
            room.fixtures.Add(Block());
            FixtureLayout other = Block();
            other.center = new Vector3(2f, 0.5f, 0f);
            room.fixtures.Add(other);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [TestCase("Unknown", "North")]
        [TestCase("Tray", null)]
        [TestCase("Tray", "")]
        public void Room_RejectsUnknownFixtureTypeOrMissingTrayFace(string type, string face)
        {
            RoomLayout room = EmptyRoom();
            FixtureLayout fixture = Tray();
            fixture.type = type;
            fixture.face = face;
            room.fixtures.Add(fixture);
            Assert.Throws<FormatException>(() => room.Validate());
        }

        [Test]
        public void Level_ResolvesPlatePowersAcrossRoomsAndRejectsUnknownSocket()
        {
            LevelLayout level = ObjectsLevel();
            Assert.DoesNotThrow(() => level.Validate(), "powers may target sockets in other rooms");
            level.rooms[0].fixtures[1].plate.powers.Add("Socket_Missing");
            Assert.DoesNotThrow(() => level.rooms[0].Validate(), "socket lookup belongs to LevelLayout");
            Assert.Throws<FormatException>(() => level.Validate());
            Assert.Throws<FormatException>(() => LevelLayout.FromJson(
                ObjectsJson.Replace("\"Socket_R_02\",\"Socket_X_01\"", "\"Socket_R_02\",\"Socket_Missing\"")));
        }

        [Test]
        public void Level_RejectsObjectInUnknownRoom()
        {
            LevelLayout level = ObjectsLevel();
            level.objects[0].roomId = "Room_Missing";
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [TestCase(0f)]
        [TestCase(-1f)]
        public void Level_RejectsNonPositiveObjectSize(float size)
        {
            LevelLayout level = ObjectsLevel();
            level.objects[0].size = size;
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [Test]
        public void Level_RejectsUnknownObjectType()
        {
            LevelLayout level = ObjectsLevel();
            level.objects[0].type = "Sphere";
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [TestCase(4f, 0f, 0f)]
        [TestCase(-4f, 0f, 0f)]
        [TestCase(0f, -0.1f, 0f)]
        [TestCase(0f, 7.5f, 0f)]
        [TestCase(0f, 0f, 4f)]
        [TestCase(0f, 0f, -4f)]
        public void Level_RejectsObjectOutsideInterior(float x, float y, float z)
        {
            LevelLayout level = ObjectsLevel();
            level.objects[0].position = new Vector3(x, y, z);
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [Test]
        public void Level_RejectsObjectOverlappingBlock()
        {
            LevelLayout level = ObjectsLevel();
            level.objects[0].position = new Vector3(0f, 0f, -0.5f);
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [Test]
        public void Level_AllowsObjectTouchingFixtureBounds()
        {
            LevelLayout level = ObjectsLevel();
            level.rooms[0].fixtures.Clear();
            level.rooms[0].fixtures.Add(Block());
            level.objects[0].position = new Vector3(1f, 0f, 0f);
            Assert.DoesNotThrow(() => level.Validate(), "object and Block share only the face at x=0.5");
        }

        [Test]
        public void Level_RejectsObjectOverlappingTrayRim()
        {
            LevelLayout level = ObjectsLevel();
            level.objects[0].size = 0.2f;
            level.objects[0].position = new Vector3(1.5f, 2.8f, 3.6f);
            Assert.Throws<FormatException>(() => level.Validate());
        }

        [Test]
        public void Solver_TrayR01HasExactlyFourRimsAroundSpecifiedInnerOpening()
        {
            RoomLayout room = EmptyRoom();
            room.fixtures.Add(Tray());
            BoxSpec[] bars = GreyboxRoomSolver.SolveBoxes(room).Where(b => b.Part == GreyboxPart.Fixture).ToArray();
            Assert.AreEqual(4, bars.Length);
            CollectionAssert.AreEquivalent(new[]
            {
                "Fixture_Tray_R_01_Top", "Fixture_Tray_R_01_Bottom", "Fixture_Tray_R_01_Left", "Fixture_Tray_R_01_Right"
            }, bars.Select(b => b.Name));
            AssertBar(bars, "Top", new Vector3(0.5f, 2.8f, 3.4f), new Vector3(2.5f, 3f, 4f));
            AssertBar(bars, "Bottom", new Vector3(0.5f, 1f, 3.4f), new Vector3(2.5f, 1.2f, 4f));
            AssertBar(bars, "Left", new Vector3(0.5f, 1.2f, 3.4f), new Vector3(0.7f, 2.8f, 4f));
            AssertBar(bars, "Right", new Vector3(2.3f, 1.2f, 3.4f), new Vector3(2.5f, 2.8f, 4f));
            Assert.IsFalse(bars.Any(b => b.Bounds.Contains(new Vector3(1.5f, 2f, 3.7f))), "inner opening stays empty");
            Assert.IsTrue(bars.All(b => b.HasCollider), "fixed rims collide");
        }

        static void AssertBar(IEnumerable<BoxSpec> bars, string suffix, Vector3 min, Vector3 max)
        {
            BoxSpec bar = bars.Single(b => b.Name == "Fixture_Tray_R_01_" + suffix);
            AssertVector(min, bar.Bounds.min, suffix + " minimum");
            AssertVector(max, bar.Bounds.max, suffix + " maximum");
        }

        [Test]
        public void Solver_BlockUsesVolumeCenterAndPlateSurfaceHasNoCollision()
        {
            RoomLayout room = ObjectsLevel().rooms[0];
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            BoxSpec block = boxes.Single(b => b.Name == "Fixture_Ridge_R_01");
            Assert.AreEqual(GreyboxPart.Fixture, block.Part);
            AssertVector(new Vector3(0f, 0.3f, -0.5f), block.Center, "Block volume centre");
            AssertVector(new Vector3(8f, 0.6f, 0.3f), block.Size, "Block dimensions");
            Assert.IsTrue(block.HasCollider);
            BoxSpec plate = boxes.Single(b => b.Part == GreyboxPart.PlateSurface);
            Assert.AreEqual("Plate_R_01_Surface", plate.Name, "Geometry surface uses <plateId>_Surface");
            Assert.IsFalse(plate.HasCollider);
        }

        [Test]
        public void Builder_FixturesHaveCollidersAndPlateSurfaceIsDecoration()
        {
            RoomLayout room = ObjectsLevel().rooms[0];
            var root = GreyboxRoomBuilder.Build(room, default);
            try
            {
                Transform collision = root.transform.Find(GreyboxRoomBuilder.CollisionName);
                Transform geometry = root.transform.Find(GreyboxRoomBuilder.GeometryName);
                var fixtures = GreyboxRoomSolver.SolveBoxes(room).Where(b => b.Part == GreyboxPart.Fixture).ToArray();
                Assert.AreEqual(5, fixtures.Length, "Block plus four Tray rims");
                foreach (BoxSpec fixture in fixtures)
                {
                    Transform solid = collision.Find(fixture.Name);
                    Assert.IsNotNull(solid, fixture.Name);
                    Assert.IsNotNull(solid.GetComponent<BoxCollider>(), fixture.Name);
                    AssertVector(fixture.Center, solid.localPosition, fixture.Name + " collision position");
                    AssertVector(fixture.Size, solid.GetComponent<BoxCollider>().size, fixture.Name + " collision size");
                    Assert.IsNotNull(geometry.Find(fixture.Name), fixture.Name + " visual");
                }
                Assert.IsEmpty(geometry.GetComponentsInChildren<Collider>(true));
                Assert.IsNotNull(geometry.Find("Plate_R_01_Surface"));
                Assert.IsNull(collision.Find("Plate_R_01_Surface"));
                Transform interaction = root.transform.Find(GreyboxRoomBuilder.InteractionPointsName);
                Assert.IsNotNull(interaction.Find("Plate_R_01"), "InteractionPoints uses plate.id unchanged");
                Assert.IsNull(interaction.Find("Plate_Plate_R_01"), "no duplicate Plate_ prefix");
            }
            finally { UnityEngine.Object.DestroyImmediate(root); }
        }

        [Test]
        public void NonRotatableRoom_AcceptsStaticBlockPlatform()
        {
            // Levels_v0.2 §5.2 / SYS-27: Ledge_P_01 spans x=[1.8,9], z=[-3,3], top y=3.
            RoomLayout room = EmptyRoom(false);
            room.size = new Vector3(18f, 16f, 6f);
            room.fixtures.Add(new FixtureLayout
            {
                id = "Ledge_P_01", type = "Block", center = new Vector3(5.4f, 1.5f, 0f), size = new Vector3(7.2f, 3f, 6f)
            });
            Assert.DoesNotThrow(() => room.Validate());
            BoxSpec block = GreyboxRoomSolver.SolveBoxes(room).Single(b => b.Part == GreyboxPart.Fixture);
            AssertVector(new Vector3(1.8f, 0f, -3f), block.Bounds.min, "platform minimum");
            AssertVector(new Vector3(9f, 3f, 3f), block.Bounds.max, "platform maximum");
        }

        [Test]
        public void NonRotatableRoom_AcceptsTray()
        {
            RoomLayout room = EmptyRoom(false);
            room.fixtures.Add(Tray());
            Assert.DoesNotThrow(() => room.Validate());
        }

        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void RotatableRoom_FixturesPreserveOuterBoundsAtEveryQuarterTurn(int turns)
        {
            RoomLayout room = ObjectsLevel().rooms[0];
            var withFixtures = GreyboxRoomSolver.SolveBoxes(room);
            room.fixtures.Clear();
            var withoutFixtures = GreyboxRoomSolver.SolveBoxes(room);
            Quaternion rotation = Quaternion.AngleAxis(90f * turns, Vector3.right);
            Bounds before = TurnedBounds(withoutFixtures, room.LocalPivot, rotation);
            Bounds after = TurnedBounds(withFixtures, room.LocalPivot, rotation);
            AssertVector(before.min, after.min, "outer bounds minimum");
            AssertVector(before.max, after.max, "outer bounds maximum");
        }

        static Bounds TurnedBounds(IEnumerable<BoxSpec> boxes, Vector3 pivot, Quaternion rotation)
        {
            Vector3[] corners = boxes.SelectMany(box =>
                from x in new[] { -1f, 1f }
                from y in new[] { -1f, 1f }
                from z in new[] { -1f, 1f }
                select pivot + rotation * (box.Center + box.Rotation * Vector3.Scale(box.Size * 0.5f, new Vector3(x, y, z)) - pivot))
                .ToArray();
            var bounds = new Bounds(corners[0], Vector3.zero);
            foreach (Vector3 corner in corners) bounds.Encapsulate(corner);
            return bounds;
        }

        // Frozen BoxSpec naming baseline from pre-S7B commit 7972e6c, not from the solver under test.
        // Only string expansion is shared here; topology, socket IDs, window offsets and counts are fixed data.
        const string SolidWall = "00";
        const string DoorWall = "00 02_Lintel 03";
        const string WindowWall = "00 01_Sill 02_Lintel 03";
        const string FourWindows = "00 01_Sill 02_Lintel 03 04_Sill 05_Lintel 06 07_Sill 08_Lintel 09 10_Sill 11_Lintel 12";

        static string LegacyWall(string side, string suffixes)
            => string.Join(" ", suffixes.Split(' ').Select(s => "Wall_" + side + "_" + s));

        static string[] LegacyNames(string walls, string doors, string windows)
        {
            var names = new List<string> { "Floor", "Ceiling" };
            names.AddRange(walls.Split(' '));
            foreach (string door in doors.Split(' '))
            {
                foreach (string suffix in new[] { "JambL", "JambR", "Head" }) names.Add($"DoorFrame_{door}_{suffix}");
                names.Add("Membrane_" + door);
            }
            if (!string.IsNullOrEmpty(windows))
                foreach (string window in windows.Split(' '))
                    foreach (string suffix in new[] { "FrameL", "FrameR", "FrameBottom", "FrameTop", "Glass" })
                        names.Add($"Window_{window}_{suffix}");
            return names.ToArray();
        }

        static string[] LegacyRotatingNames(string wallSocket, string hatchSocket)
        {
            var names = new List<string>(LegacyNames(
                LegacyWall("North", SolidWall) + " " + LegacyWall("South", DoorWall) + " " +
                LegacyWall("East", SolidWall) + " " + LegacyWall("West", SolidWall), wallSocket, ""));
            names.Remove("Ceiling");
            names.AddRange(new[] { "Ceiling_00", "Ceiling_01", "Ceiling_02", "Ceiling_03" });
            foreach (string suffix in new[] { "South", "North", "West", "East" }) names.Add($"DoorFrame_{hatchSocket}_{suffix}");
            names.Add("Membrane_" + hatchSocket);
            names.AddRange(@"Band_Floor BandLine_Floor_Neg BandLine_Floor_Axis BandLine_Floor_Pos
                Band_North BandLine_North_Neg BandLine_North_Axis BandLine_North_Pos
                Band_South_00 Band_South_01 Band_South_02 BandLine_South_Neg BandLine_South_Axis BandLine_South_Pos_00 BandLine_South_Pos_01
                Band_Ceiling_00 Band_Ceiling_01 Band_Ceiling_02 BandLine_Ceiling_Neg_00 BandLine_Ceiling_Neg_01 BandLine_Ceiling_Axis BandLine_Ceiling_Pos
                AxisDisc_Pos AxisDisc_Neg Lamp".Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            return names.ToArray();
        }

        static IEnumerable<TestCaseData> LegacyRoomCases()
        {
            yield return new TestCaseData("Prototype_01", "Room_A", 20, LegacyNames(
                LegacyWall("North", DoorWall) + " " + LegacyWall("South", SolidWall) + " " +
                LegacyWall("East", WindowWall) + " " + LegacyWall("West", SolidWall), "Socket_A_01", "East_0"));
            yield return new TestCaseData("Prototype_01", "Room_B", 45, LegacyRotatingNames("Socket_B_01", "Socket_B_02"));
            yield return new TestCaseData("Prototype_01", "Room_C", 20, LegacyNames(
                LegacyWall("North", SolidWall) + " " + LegacyWall("South", SolidWall) + " " +
                LegacyWall("East", DoorWall) + " " + LegacyWall("West", WindowWall), "Socket_C_01", "West_0"));
            yield return new TestCaseData("Level_01_Entry", "Room_A", 50, LegacyNames(
                LegacyWall("North", DoorWall) + " " + LegacyWall("South", DoorWall) + " " +
                LegacyWall("East", FourWindows) + " " + LegacyWall("West", SolidWall),
                "Socket_A_01 Socket_A_02", "East_-8 East_-3 East_2 East_7"));
            yield return new TestCaseData("Level_01_Entry", "Room_B", 44, LegacyNames(
                LegacyWall("North", SolidWall) + " " + LegacyWall("South", DoorWall) + " " +
                LegacyWall("East", SolidWall) + " " + LegacyWall("West", FourWindows),
                "Socket_B_01", "West_-8 West_-3 West_2 West_7"));
            yield return new TestCaseData("Level_02_Rotation", "Room_A", 12, LegacyNames(
                LegacyWall("North", DoorWall) + " " + LegacyWall("South", SolidWall) + " " +
                LegacyWall("East", SolidWall) + " " + LegacyWall("West", SolidWall), "Socket_A_01", ""));
            yield return new TestCaseData("Level_02_Rotation", "Room_R", 45, LegacyRotatingNames("Socket_R_01", "Socket_R_02"));
            yield return new TestCaseData("Level_02_Rotation", "Room_X", 12, LegacyNames(
                LegacyWall("North", SolidWall) + " " + LegacyWall("South", DoorWall) + " " +
                LegacyWall("East", SolidWall) + " " + LegacyWall("West", SolidWall), "Socket_X_01", ""));
            yield return new TestCaseData("Level_03_Connection", "Room_H", 28, LegacyNames(
                LegacyWall("North", DoorWall) + " " + LegacyWall("South", SolidWall) + " " +
                LegacyWall("East", WindowWall) + " " + LegacyWall("West", WindowWall), "Socket_H_01", "East_0 West_0"));
            yield return new TestCaseData("Level_03_Connection", "Room_L", 28, LegacyNames(
                LegacyWall("North", WindowWall) + " " + LegacyWall("South", SolidWall) + " " +
                LegacyWall("East", DoorWall) + " " + LegacyWall("West", WindowWall), "Socket_L_01", "North_0 West_0"));
            yield return new TestCaseData("Level_03_Connection", "Room_X", 20, LegacyNames(
                LegacyWall("North", DoorWall) + " " + LegacyWall("South", WindowWall) + " " +
                LegacyWall("East", SolidWall) + " " + LegacyWall("West", SolidWall), "Socket_X_01", "South_0"));
            yield return new TestCaseData("Level_03_Connection", "Room_D", 20, LegacyNames(
                LegacyWall("North", SolidWall) + " " + LegacyWall("South", SolidWall) + " " +
                LegacyWall("East", WindowWall) + " " + LegacyWall("West", DoorWall), "Socket_D_01", "East_0"));
        }

        [TestCaseSource(nameof(LegacyRoomCases))]
        public void LegacyJson_DefaultsAndBoxNamesMatchPreS7B(string levelId, string roomId, int count, string[] names)
        {
            LevelLayout level = LevelLayout.FromJson(File.ReadAllText(LevelSceneGenerator.LevelsFolder + "/" + levelId + ".json"));
            Assert.AreEqual(levelId, level.levelId);
            Assert.IsNotNull(level.objects);
            Assert.IsEmpty(level.objects);
            RoomLayout room = level.rooms.Single(r => r.roomId == roomId);
            Assert.IsNotNull(room.fixtures);
            Assert.IsEmpty(room.fixtures);
            foreach (DoorLayout door in room.doors)
            {
                Assert.AreEqual(0f, door.elevation, Eps, door.socketId + " default elevation");
                Assert.IsTrue(door.powered, door.socketId + " default power");
                if (!door.IsHatch) Assert.AreEqual(Vector3.up, door.LocalUp, door.socketId + " default wall up");
            }
            var boxes = GreyboxRoomSolver.SolveBoxes(room);
            Assert.AreEqual(count, boxes.Count, roomId + " BoxSpec count at 7972e6c");
            CollectionAssert.AreEquivalent(names, boxes.Select(b => b.Name), roomId + " BoxSpec names at 7972e6c");
        }
    }
}
