using System;
using System.Collections.Generic;
using System.IO;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class Ch3LayoutTests
    {
        static LevelLayout Level() => new LevelLayout
        {
            levelId = "Ch3Contract", rooms = new List<RoomLayout>
            {
                new RoomLayout { roomId = "Room_A", size = new Vector3(8f, 8f, 8f), ceiling = true }
            }
        };

        static DoorLayout Door(string id = "Panel_A", string kind = DoorKinds.Fold, string wall = "North") =>
            new DoorLayout { socketId = id, kind = kind, wall = wall, up = wall == "Floor" || wall == "Ceiling" ? "South" : null };

        static ApertureLayout Aperture(string wall = "Ceiling") => new ApertureLayout
        { id = "Sky_A", wall = wall, elevation = 4f };

        static FixtureLayout Sensor(string face = "Floor") => new FixtureLayout
        { id = "Sensor_A", type = FixtureLayout.SensorType, face = face, center = Vector3.zero };

        static void Bad(LevelLayout level, params string[] ids)
        {
            var error = Assert.Throws<FormatException>(() => level.Validate());
            StringAssert.Contains(level.levelId, error.Message);
            foreach (string id in ids) StringAssert.Contains(id, error.Message);
        }

        static LevelLayout CutLevel(string face = "East", float thicknessA = 0.25f, float thicknessB = 0.25f)
        {
            LevelLayout level = Level();
            RoomLayout a = level.rooms[0];
            a.wallThickness = thicknessA;
            string other = face == "East" ? "West" : face == "North" ? "South" : "Floor";
            Vector3 displacement = face == "East" ? Vector3.right * (8f + thicknessA + thicknessB)
                : face == "North" ? Vector3.forward * (8f + thicknessA + thicknessB)
                : Vector3.up * (8f + thicknessA + thicknessB);
            var b = new RoomLayout { roomId = "Room_B", size = a.size, position = displacement, ceiling = true, wallThickness = thicknessB };
            a.doors.Add(Door("Cut_A", DoorKinds.Cut, face));
            b.doors.Add(Door("Cut_B", DoorKinds.Cut, other));
            level.rooms.Add(b);
            level.cuts.Add(new ConnectionLayout { a = "Cut_A", b = "Cut_B" });
            return level;
        }

        [TestCase(DoorKinds.Fixed)]
        [TestCase(DoorKinds.Reconfigurable)]
        [TestCase(DoorKinds.Fold)]
        public void DoorKinds_Accepted(string kind)
        {
            LevelLayout level = Level();
            level.rooms[0].doors.Add(Door(kind: kind));
            Assert.DoesNotThrow(level.Validate);
            Assert.AreEqual(kind == DoorKinds.Fold, level.rooms[0].doors[0].IsFold);
            Assert.IsFalse(level.rooms[0].doors[0].IsCut);
        }

        [Test]
        public void UnknownKind_ListsAllFour_AndNamesLevelAndSocket()
        {
            LevelLayout level = Level();
            level.rooms[0].doors.Add(Door(kind: "Portal"));
            Bad(level, "Panel_A", "Fixed | Reconfigurable | Fold | Cut");
        }

        [TestCase(DoorKinds.Fold, "width")]
        [TestCase(DoorKinds.Fold, "height")]
        [TestCase(DoorKinds.Fold, "powered")]
        [TestCase(DoorKinds.Fold, "passes")]
        [TestCase(DoorKinds.Fold, "maxObjectSize")]
        [TestCase(DoorKinds.Cut, "width")]
        [TestCase(DoorKinds.Cut, "height")]
        [TestCase(DoorKinds.Cut, "powered")]
        [TestCase(DoorKinds.Cut, "passes")]
        [TestCase(DoorKinds.Cut, "maxObjectSize")]
        public void PanelRules_RejectEachInvalidField(string kind, string field)
        {
            LevelLayout level = kind == DoorKinds.Cut ? CutLevel() : Level();
            if (kind == DoorKinds.Fold) level.rooms[0].doors.Add(Door());
            DoorLayout door = level.rooms[0].doors[0];
            switch (field)
            {
                case "width": door.width = 2f; break;
                case "height": door.height = 2f; break;
                case "powered": door.powered = false; break;
                case "passes": door.passes = "PlayerOnly"; break;
                case "maxObjectSize": door.maxObjectSize = 1f; break;
            }
            Bad(level, door.socketId);
        }

        [TestCase(0)]
        [TestCase(5)]
        public void FoldLimit_OutOfRangeRejected(int limit)
        {
            LevelLayout level = Level();
            level.maxActiveFolds = limit;
            Bad(level, "maxActiveFolds");
        }

        [TestCase(1)]
        [TestCase(4)]
        public void FoldLimit_BoundariesAccepted(int limit)
        {
            LevelLayout level = Level();
            level.maxActiveFolds = limit;
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase(DoorKinds.Fixed, false)]
        [TestCase(DoorKinds.Reconfigurable, false)]
        [TestCase(DoorKinds.Fixed, true)]
        [TestCase(DoorKinds.Reconfigurable, true)]
        public void InitialConnections_RejectMixedFoldEnds_InBothOrders(string kind, bool reverse)
        {
            LevelLayout level = Level();
            level.rooms[0].doors.Add(Door("Panel_A"));
            level.rooms[0].doors.Add(Door("Panel_B", kind, "South"));
            level.connections.Add(new ConnectionLayout { a = reverse ? "Panel_B" : "Panel_A", b = reverse ? "Panel_A" : "Panel_B" });
            Bad(level, "Panel_A", "Panel_B");
        }

        [Test]
        public void InitialFolds_RespectLimit()
        {
            LevelLayout level = Level();
            foreach (string face in new[] { "North", "South", "East", "West" })
                level.rooms[0].doors.Add(Door(face, wall: face));
            level.connections.Add(new ConnectionLayout { a = "North", b = "South" });
            level.connections.Add(new ConnectionLayout { a = "East", b = "West" });
            Bad(level, "East", "West");
            level.maxActiveFolds = 2;
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase("East", 0.25f, 0.25f)]
        [TestCase("North", 0.2f, 0.4f)]
        [TestCase("Ceiling", 0.3f, 0.1f)]
        public void CutPairs_AdjacentWallsAndSlabsAccepted(string face, float a, float b)
        {
            LevelLayout level = CutLevel(face, a, b);
            Assert.DoesNotThrow(level.Validate);
            Assert.IsTrue(level.rooms[0].doors[0].IsCut);
        }

        [TestCase("unpaired")]
        [TestCase("duplicate")]
        [TestCase("self")]
        [TestCase("unknown")]
        [TestCase("nonCut")]
        [TestCase("rotatableA")]
        [TestCase("rotatableB")]
        [TestCase("gravity")]
        [TestCase("normal")]
        [TestCase("up")]
        [TestCase("tangent")]
        [TestCase("height")]
        [TestCase("gap")]
        [TestCase("penetrating")]
        public void CutPairs_RejectEachInvalidRule(string rule)
        {
            LevelLayout level = CutLevel();
            RoomLayout a = level.rooms[0], b = level.rooms[1];
            switch (rule)
            {
                case "unpaired": level.cuts.Clear(); break;
                case "duplicate": level.cuts.Add(new ConnectionLayout { a = "Cut_B", b = "Cut_A" }); break;
                case "self": level.cuts[0].b = "Cut_A"; break;
                case "unknown": level.cuts[0].b = "Missing"; break;
                case "nonCut": b.doors[0].kind = DoorKinds.Fixed; break;
                case "rotatableA": a.rotation.allowedAxes.Add("X"); break;
                case "rotatableB": b.rotation.allowedAxes.Add("Z"); break;
                case "gravity": b.gravity = Vector3.forward; break;
                case "normal": b.doors[0].wall = "East"; break;
                case "up": b.doors[0].up = "Floor"; b.doors[0].elevation = 1f; break;
                case "tangent": b.position += Vector3.forward * 0.01f; break;
                case "height": b.position += Vector3.up * 0.01f; break;
                case "gap": b.position += Vector3.right * 0.01f; break;
                case "penetrating": b.position -= Vector3.right * 0.01f; break;
            }
            Bad(level, "Cut_A");
        }

        [TestCase(false)]
        [TestCase(true)]
        public void CutSocket_CannotAppearInConnections(bool reverse)
        {
            LevelLayout level = CutLevel();
            level.connections.Add(new ConnectionLayout { a = reverse ? "Cut_B" : "Cut_A", b = reverse ? "Cut_A" : "Cut_B" });
            Bad(level, "Cut_A", "Cut_B");
        }

        [Test]
        public void CutGeometry_AllowsOneMillimetreTolerance()
        {
            LevelLayout level = CutLevel();
            level.rooms[1].position += Vector3.right * 0.0005f;
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase(DoorKinds.Fold, "bounds")]
        [TestCase(DoorKinds.Fold, "door")]
        [TestCase(DoorKinds.Fold, "window")]
        [TestCase(DoorKinds.Fold, "fixture")]
        [TestCase(DoorKinds.Cut, "bounds")]
        [TestCase(DoorKinds.Cut, "door")]
        [TestCase(DoorKinds.Cut, "window")]
        [TestCase(DoorKinds.Cut, "fixture")]
        public void PanelPlacement_UsesExistingDoorBoundsAndOverlapRules(string kind, string rule)
        {
            LevelLayout level = Level();
            RoomLayout room = level.rooms[0];
            DoorLayout panel = Door(kind: kind);
            room.doors.Add(panel);
            switch (rule)
            {
                case "bounds": panel.offset = 4f; break;
                case "door": room.doors.Add(Door("Other", DoorKinds.Fixed)); break;
                case "window": room.windows.Add(new WindowLayout { wall = "North" }); break;
                case "fixture": room.fixtures.Add(new FixtureLayout { id = "Block", type = "Block", center = new Vector3(0f, 1f, 3.5f), size = Vector3.one * 0.1f }); break;
            }
            Bad(level, "Panel_A");
        }

        [TestCase("aperture")]
        [TestCase("sensor")]
        public void MissingNewIds_NameTheirContainingRoom(string type)
        {
            LevelLayout level = Level();
            if (type == "aperture") { var a = Aperture(); a.id = null; level.rooms[0].apertures.Add(a); }
            else { var s = Sensor(); s.id = null; level.rooms[0].fixtures.Add(s); }
            Bad(level, "Room_A", "missing 'id'");
        }

        [TestCase("Sensor", DoorKinds.Fold)]
        [TestCase("Sensor", DoorKinds.Cut)]
        [TestCase("Plate", DoorKinds.Fold)]
        [TestCase("Plate", DoorKinds.Cut)]
        [TestCase("Sensor", "Missing")]
        [TestCase("Plate", "Missing")]
        public void PowerSources_RejectFoldCutAndUnknownTargets(string source, string kind)
        {
            LevelLayout level = kind == DoorKinds.Cut ? CutLevel() : Level();
            string target = kind == DoorKinds.Cut ? "Cut_A" : "Panel_A";
            if (kind == DoorKinds.Fold) level.rooms[0].doors.Add(Door());
            FixtureLayout fixture = source == "Sensor" ? Sensor() : new FixtureLayout
            {
                id = "Tray_A", type = FixtureLayout.TrayType, face = "South", center = new Vector3(0f, 4f, 0f),
                plate = new PlateLayout { id = "Plate_A", powers = new List<string> { target } }
            };
            fixture.powers.Add(target);
            level.rooms[0].fixtures.Add(fixture);
            Bad(level, source == "Sensor" ? "Sensor_A" : "Plate_A", target);
        }

        [Test]
        public void MultiplePowerSources_CanTargetSameExistingFixedOrRedSocketAcrossRooms()
        {
            LevelLayout level = Level();
            var targetRoom = new RoomLayout { roomId = "Other", size = new Vector3(8f, 8f, 8f) };
            targetRoom.doors.Add(Door("Fixed", DoorKinds.Fixed));
            targetRoom.doors.Add(Door("Red", DoorKinds.Reconfigurable, "South"));
            level.rooms.Add(targetRoom);
            FixtureLayout sensor = Sensor();
            sensor.powers.AddRange(new[] { "Fixed", "Red" });
            level.rooms[0].fixtures.Add(sensor);
            level.rooms[0].fixtures.Add(new FixtureLayout { id = "Tray", type = "Tray", face = "South", center = new Vector3(0f, 4f, 0f),
                plate = new PlateLayout { id = "Plate", powers = new List<string> { "Fixed", "Red" } } });
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase("North")]
        [TestCase("South")]
        [TestCase("East")]
        [TestCase("West")]
        [TestCase("Ceiling")]
        [TestCase("Floor")]
        public void Apertures_AllowedOnAllFaces_InRotatableRooms(string face)
        {
            LevelLayout level = Level();
            level.rooms[0].rotation.allowedAxes.AddRange(new[] { "X", "Z" });
            level.rooms[0].apertures.Add(Aperture(face));
            Assert.DoesNotThrow(level.Validate);
            level.rooms[0].windows.Add(new WindowLayout { wall = "North" });
            Bad(level, "Room_A", "windows");
        }

        [TestCase(0.6f)]
        [TestCase(2.2f)]
        public void ApertureSize_InclusiveBoundaries(float size)
        {
            LevelLayout level = Level();
            ApertureLayout aperture = Aperture();
            aperture.size = size;
            level.rooms[0].apertures.Add(aperture);
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase("small")]
        [TestCase("large")]
        [TestCase("face")]
        [TestCase("ceiling")]
        [TestCase("offset")]
        [TestCase("offsetZ")]
        [TestCase("wallHeight")]
        [TestCase("wallOffset")]
        [TestCase("door")]
        [TestCase("fold")]
        [TestCase("cut")]
        [TestCase("hatch")]
        [TestCase("window")]
        [TestCase("aperture")]
        [TestCase("duplicateId")]
        public void ApertureValidation_EachBadCaseNamesId(string rule)
        {
            LevelLayout level = Level();
            RoomLayout room = level.rooms[0];
            ApertureLayout aperture = Aperture();
            room.apertures.Add(aperture);
            switch (rule)
            {
                case "small": aperture.size = 0.59f; break;
                case "large": aperture.size = 2.21f; break;
                case "face": aperture.wall = "Outside"; break;
                case "ceiling": room.ceiling = false; break;
                case "offset": aperture.offset = 3.5f; break;
                case "offsetZ": aperture.offsetZ = 3.5f; break;
                case "wallHeight": aperture.wall = "West"; aperture.elevation = 0.5f; break;
                case "wallOffset": aperture.wall = "East"; aperture.offset = 3.5f; break;
                case "hatch": room.doors.Add(Door("Hatch", DoorKinds.Fixed, "Ceiling")); break;
                case "door": case "fold": case "cut":
                    aperture.wall = "North"; aperture.elevation = 1.1f;
                    room.doors.Add(Door("Door", rule == "fold" ? DoorKinds.Fold : rule == "cut" ? DoorKinds.Cut : DoorKinds.Fixed)); break;
                case "window": aperture.wall = "North"; room.windows.Add(new WindowLayout { wall = "North", elevation = 3.5f }); break;
                case "aperture": var other = Aperture(); other.id = "Sky_B"; room.apertures.Add(other); break;
                case "duplicateId": var second = new RoomLayout { roomId = "Other", ceiling = true, size = room.size };
                    second.apertures.Add(Aperture()); level.rooms.Add(second); break;
            }
            Bad(level, "Sky_A");
        }

        [Test]
        public void Apertures_SeparatedInSecondCoordinate_DoNotOverlap()
        {
            LevelLayout level = Level();
            level.rooms[0].apertures.Add(new ApertureLayout { id = "Low", wall = "North", elevation = 3f });
            level.rooms[0].apertures.Add(new ApertureLayout { id = "High", wall = "North", elevation = 5f });
            level.rooms[0].apertures.Add(new ApertureLayout { id = "Top1", wall = "Ceiling", offsetZ = -2f });
            level.rooms[0].apertures.Add(new ApertureLayout { id = "Top2", wall = "Ceiling", offsetZ = 2f });
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase("North", 0f, 4f, 4f)]
        [TestCase("South", 0f, 4f, -4f)]
        [TestCase("East", 4f, 4f, 0f)]
        [TestCase("West", -4f, 4f, 0f)]
        [TestCase("Ceiling", 0f, 8f, 0f)]
        [TestCase("Floor", 0f, 0f, 0f)]
        public void Sensor_AllFacesUseActualRoomLocalPoint(string face, float x, float y, float z)
        {
            LevelLayout level = Level();
            FixtureLayout sensor = Sensor(face);
            sensor.center = new Vector3(x, y, z);
            level.rooms[0].rotation.allowedAxes.Add("X");
            level.rooms[0].fixtures.Add(sensor);
            Assert.AreEqual(0.8f, FixtureLayout.SensorDiameter);
            Assert.DoesNotThrow(level.Validate);
            sensor.center += GreyboxRoomSolver.OutwardNormal(Door(wall: face)) * 0.0005f;
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase("offFace")]
        [TestCase("offFaceOutside")]
        [TestCase("overhang")]
        [TestCase("face")]
        [TestCase("ceiling")]
        [TestCase("door")]
        [TestCase("aperture")]
        [TestCase("duplicate")]
        public void SensorValidation_EachBadCaseNamesFixture(string rule)
        {
            LevelLayout level = Level();
            RoomLayout room = level.rooms[0];
            FixtureLayout sensor = Sensor();
            room.fixtures.Add(sensor);
            switch (rule)
            {
                case "offFace": sensor.center = Vector3.up * 0.002f; break;
                case "offFaceOutside": sensor.center = Vector3.down * 0.002f; break;
                case "overhang": sensor.center = Vector3.right * 3.7f; break;
                case "face": sensor.face = "Outside"; break;
                case "ceiling": sensor.face = "Ceiling"; sensor.center = Vector3.up * 8f; room.ceiling = false; break;
                case "door": room.doors.Add(Door("Hatch", DoorKinds.Fixed, "Floor")); break;
                case "aperture": room.apertures.Add(Aperture("Floor")); break;
                case "duplicate": room.fixtures.Add(Sensor()); break;
            }
            Bad(level, "Sensor_A");
        }

        [Test]
        public void Sun_MissingNullOrZeroUsesDown_AndSlantedDirectionsAreAccepted()
        {
            LevelLayout level = Level();
            level.sun = null;
            level.Validate();
            Assert.AreEqual(Vector3.down, level.sun.direction);
            level.sun.direction = Vector3.zero;
            level.Validate();
            Assert.AreEqual(Vector3.down, level.sun.direction);
            level.sun.direction = new Vector3(0.3f, -1f, 0.2f);
            Assert.DoesNotThrow(level.Validate);
        }

        [TestCase(1f, 0f, 0f)]
        [TestCase(0f, 0f, 1f)]
        [TestCase(1f, 0.1f, 0f)]
        [TestCase(0.000001f, 0f, 0f)]
        public void Sun_RejectsHorizontalAndNearlyHorizontal(float x, float y, float z)
        {
            LevelLayout level = Level();
            level.sun.direction = new Vector3(x, y, z);
            Bad(level, "Sun");
        }

        [TestCase("duplicate")]
        [TestCase("gravity")]
        [TestCase("unknown")]
        [TestCase("numeric")]
        [TestCase("three")]
        [TestCase("stepAxis")]
        [TestCase("stepFormat")]
        [TestCase("stepDirection")]
        [TestCase("exclusive")]
        [TestCase("noAxes")]
        public void Rotation_RejectsInvalidAxesAndInitialTurns(string rule)
        {
            LevelLayout level = Level();
            RotationLayout r = level.rooms[0].rotation;
            r.allowedAxes.AddRange(new[] { "X", "Z" });
            switch (rule)
            {
                case "duplicate": r.allowedAxes[1] = "X"; break;
                case "gravity": r.allowedAxes[1] = "Y"; break;
                case "unknown": r.allowedAxes[1] = "W"; break;
                case "numeric": r.allowedAxes[1] = "2"; break;
                case "three": r.allowedAxes.Add("Y"); break;
                case "stepAxis": r.initialTurns.Add("Y+"); break;
                case "stepFormat": r.initialTurns.Add("X++"); break;
                case "stepDirection": r.initialTurns.Add("X0"); break;
                case "exclusive": r.initialTurns.Add("X+"); r.initialQuarterTurns = 4; break;
                case "noAxes": r.allowedAxes.Clear(); r.initialTurns.Add("X+"); break;
            }
            Bad(level, "Room_A");
        }

        [Test]
        public void Rotation_InitialTurnsApplyInWorldAxisOrder_AndAxisRemainsFirst()
        {
            LevelLayout level = Level();
            RotationLayout r = level.rooms[0].rotation;
            r.allowedAxes.AddRange(new[] { "X", "Z" });
            r.initialTurns.AddRange(new[] { "X+", "Z-" });
            Assert.DoesNotThrow(level.Validate);
            CollectionAssert.AreEqual(new[] { RotationAxis.X, RotationAxis.Z }, r.Axes);
            Assert.AreEqual(RotationAxis.X, r.Axis);
            Assert.AreEqual(RoomPose.Identity.Turn(RotationAxis.X, 1).Turn(RotationAxis.Z, -1), r.InitialPose);
        }

        [Test]
        public void NewJsonFields_ParseAuthoredValuesAndOmittedDefaults()
        {
            const string json = @"{
              ""levelId"":""JsonCh3"", ""maxActiveFolds"":2, ""abilities"":{""fold"":true,""cut"":true},
              ""sun"":{""direction"":{""x"":0.3,""y"":-1,""z"":0.2}},
              ""rooms"":[{""roomId"":""R"",""size"":{""x"":8,""y"":8,""z"":8},""ceiling"":true,
                ""rotation"":{""allowedAxes"":[""X"",""Z""],""initialTurns"":[""X+"",""Z-""]},
                ""doors"":[{""socketId"":""F"",""wall"":""North"",""kind"":""Fold""},
                           {""socketId"":""D"",""wall"":""South"",""kind"":""Reconfigurable""}],
                ""apertures"":[{""id"":""Sky"",""wall"":""Ceiling"",""offset"":1.5,""offsetZ"":-1}],
                ""fixtures"":[{""id"":""S"",""type"":""Sensor"",""face"":""Floor"",""center"":{""x"":1},""powers"":[""D""]}]
              }], ""hints"":[{""on"":""FoldPanelSpotted"",""show"":""Fold""}]
            }";
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.AreEqual(2, level.maxActiveFolds);
            Assert.IsTrue(level.abilities.fold && level.abilities.cut);
            Assert.AreEqual(new Vector3(0.3f, -1f, 0.2f), level.sun.direction);
            Assert.AreEqual(1.2f, level.rooms[0].apertures[0].size);
            Assert.AreEqual(1.5f, level.rooms[0].apertures[0].offset);
            Assert.AreEqual(-1f, level.rooms[0].apertures[0].offsetZ);
            Assert.AreEqual(RoomPose.Identity.Turn(RotationAxis.X, 1).Turn(RotationAxis.Z, -1), level.rooms[0].rotation.InitialPose);
            Assert.IsTrue(level.rooms[0].fixtures[0].IsSensor);
            CollectionAssert.AreEqual(new[] { "D" }, level.rooms[0].fixtures[0].powers);
            LevelLayout paired = CutLevel();
            var roundTrip = LevelLayout.FromJson(JsonUtility.ToJson(paired));
            Assert.AreEqual("Cut_A", roundTrip.cuts[0].a);
            Assert.AreEqual("Cut_B", roundTrip.cuts[0].b);

            level = LevelLayout.FromJson(@"{""levelId"":""MissingCh3"",""rooms"":[{""roomId"":""R"",""size"":{""x"":8,""y"":8,""z"":8},
                ""fixtures"":[{""id"":""Sensor"",""type"":""Sensor"",""face"":""Floor""}]}]}");
            Assert.AreEqual(Vector3.down, level.sun.direction);
            Assert.AreEqual(1, level.maxActiveFolds);
            Assert.IsFalse(level.abilities.fold || level.abilities.cut);
            Assert.IsEmpty(level.rooms[0].rotation.initialTurns);
            Assert.IsEmpty(level.rooms[0].fixtures[0].powers);
        }

        [TestCase("FoldPanelSpotted", "Fold")]
        [TestCase("CutLineSpotted", "Cut")]
        public void NewHints_RequireEnabledAbility(string trigger, string verb)
        {
            LevelLayout level = Level();
            level.hints.Add(new LevelHint { on = trigger, show = verb });
            Bad(level, verb, "disable");
            level.abilities.fold = level.abilities.cut = true;
            Assert.DoesNotThrow(level.Validate);
            Assert.IsTrue(level.abilities.Allows(PlayerVerb.Fold));
            Assert.IsTrue(level.abilities.Allows(PlayerVerb.Cut));
        }

        static readonly string[] Ch3Sandboxes = { "Sandbox_Fold_01", "Sandbox_DualAxis_01", "Sandbox_Beam_01", "Sandbox_Cut_01", "Sandbox_Zones_01", "Sandbox_Scale_01", "Sandbox_Shaft_01",
            "Sandbox_Boullee_02" /* ch5 art sample: tilted sun for the mirror */,
            "Sandbox_Impossible_07" /* impossible #17: tilted sun through twin rooms (Impossible_Spaces_v0.1 §9.1) */,
            "Sandbox_Impossible_09" /* impossible #10: FOLD + skylight beam (§10.2) */,
            "Sandbox_Impossible_10" /* impossible #11: cut panels (§10.3) */ };

        [Test]
        public void ExistingLevels_ValidateAndKeepOriginalAbilities_NewFieldsStayInactive()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                string id = Path.GetFileNameWithoutExtension(path);
                if (Array.IndexOf(Ch3Sandboxes, id) >= 0 || id.StartsWith("Level_C3_") || id.StartsWith("Level_C4_") || id.StartsWith("Level_C5_")) continue; // chapter-3+ levels opt in
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsFalse(level.abilities.Allows(PlayerVerb.Fold), path);
                Assert.IsFalse(level.abilities.Allows(PlayerVerb.Cut), path);
                Assert.AreEqual(1, level.maxActiveFolds, path);
                Assert.AreEqual(Vector3.down, level.sun.direction, path);
                Assert.IsFalse(level.sun.occlusion, path);
                Assert.IsEmpty(level.cuts, path);
                foreach (RoomLayout room in level.rooms) Assert.IsEmpty(room.apertures, path);
            }
            var defaults = new LevelAbilities();
            Assert.IsTrue(defaults.scan && defaults.rotate && defaults.connect);
            Assert.IsFalse(defaults.fold || defaults.cut);
        }
    }
}
