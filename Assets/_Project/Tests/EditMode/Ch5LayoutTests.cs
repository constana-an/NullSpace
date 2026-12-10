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
    /// <summary>Ch5 §1.2 / §2.2 / §3.2 / §5: level data fields, defaults and validation (P1).</summary>
    public class Ch5LayoutTests
    {
        static FormatException Invalid(LevelLayout level) => Assert.Throws<FormatException>(level.Validate);

        static void AssertMentions(Exception e, params string[] parts)
        {
            foreach (string part in parts) StringAssert.Contains(part, e.Message);
        }

        [Test]
        public void BaseLevel_ParsesWithEveryField()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5TestLevels.Base);
            Assert.IsTrue(level.HasCh5Data);
            RoomLayout s = level.Room("Room_S");
            Assert.IsTrue(s.IsScalable);
            CollectionAssert.AreEqual(new[] { ScaleLevel.Half, ScaleLevel.One, ScaleLevel.Double }, s.scale.Levels);
            Assert.AreEqual(ScaleLevel.One, s.scale.Initial);
            Assert.AreEqual(2f, s.scale.MaxFactor);
            Assert.AreEqual(0.5f, s.scale.MinFactor);
            Assert.IsFalse(level.Room("Room_H").IsScalable);
            Assert.IsTrue(level.Room("Room_H").doors.Find(d => d.socketId == "H_2").concealed);
            Assert.IsTrue(level.abilities.scale);
            Assert.IsTrue(level.abilities.Allows(PlayerVerb.Scale));

            FigureLayout door = level.figures[0], bridge = level.figures[1];
            Assert.IsTrue(door.IsDoor);
            Assert.AreEqual(AnamorphMath.DefaultPosTolerance, door.posTolerance);
            Assert.AreEqual(AnamorphMath.DefaultAngleTolerance, door.angleTolerance);
            Assert.AreEqual(AnamorphMath.DefaultHold, door.hold);
            Assert.IsFalse(door.HasPose, "an absent pose arrives as an all-default instance and means no pose");
            Assert.IsFalse(door.timed);
            Assert.IsTrue(bridge.IsBridge);
            Assert.AreEqual("Room_H", level.FigureRoomId(door));
            Assert.AreEqual("Room_H", level.FigureRoomId(bridge));
            Assert.AreEqual("M_1", level.MirrorOf(level.shadowSurfaces[0]).id);
            Assert.IsTrue(level.shadowSurfaces[0].IsShadowRule);
        }

        [Test]
        public void MissingFields_DefaultToAbsent()
        {
            const string json = "{\"levelId\":\"Old\",\"rooms\":[{\"roomId\":\"Room_A\",\"size\":{\"x\":6,\"y\":4,\"z\":6}," +
                                "\"doors\":[{\"socketId\":\"A_1\",\"wall\":\"North\"}]}]}";
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.IsFalse(level.HasCh5Data);
            Assert.IsFalse(level.rooms[0].IsScalable);
            Assert.IsNotNull(level.rooms[0].scale, "JsonUtility gives an all-default instance, never null");
            Assert.IsFalse(level.rooms[0].doors[0].concealed);
            Assert.IsFalse(level.abilities.scale);
            Assert.IsFalse(level.abilities.Allows(PlayerVerb.Scale));
            Assert.IsFalse(new LevelAbilities().scale);
            Assert.AreEqual(0, level.figures.Count + level.pits.Count + level.mirrors.Count + level.shadowSurfaces.Count + level.casters.Count);
        }

        /// <summary>Levels added for chapter 5 (P2+); they are expected to use chapter 5 data.</summary>
        static readonly string[] Ch5Sandboxes = { "Sandbox_Shadow_01", "Sandbox_Shadow_02", "Sandbox_Anamorph_02", "Sandbox_Scale_02", "Sandbox_Boullee_02", "Sandbox_Night_01" };

        /// <summary>Every shipped level (chapters 1–4, sandboxes, Prototype_01) still validates and uses no chapter 5 data.</summary>
        [Test]
        public void ExistingLevels_AreUnaffected()
        {
            string[] files = Directory.GetFiles("Assets/_Project/Data/Levels", "*.json");
            Assert.That(files.Length, Is.GreaterThan(40));
            foreach (string file in files)
            {
                string name = Path.GetFileNameWithoutExtension(file);
                if (Array.IndexOf(Ch5Sandboxes, name) >= 0 || name.StartsWith("Level_C5_")) continue; // chapter 5's own levels
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(file));
                Assert.IsFalse(level.HasCh5Data, file);
                Assert.IsFalse(level.abilities.scale, file);
                foreach (RoomLayout room in level.rooms)
                    foreach (DoorLayout door in room.doors)
                        Assert.IsFalse(door.concealed && !name.StartsWith("Sandbox_Opera_") && name != "Level_C7_Opera", $"{file} {door.socketId}"); // ch7: a cue reveals the painted door
            }
        }

        // ------------------------------------------------------------ §1.2 scale

        [TestCase("[\"One\"]", "One", "at least two")]
        [TestCase("[\"One\",\"One\"]", "One", "twice")]
        [TestCase("[\"One\",\"Triple\"]", "One", "Triple")]
        [TestCase("[\"Half\",\"One\"]", "Double", "not one of")]
        public void Scale_LevelsAndInitialAreChecked(string levels, string initial, string expected)
        {
            string json = Ch5TestLevels.Base.Replace("\"levels\": [\"Half\", \"One\", \"Double\"], \"initial\": \"One\"",
                $"\"levels\": {levels}, \"initial\": \"{initial}\"");
            Assert.AreNotEqual(Ch5TestLevels.Base, json);
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            AssertMentions(e, "Ch5_T", "Room_S", expected);
        }

        [Test]
        public void Scale_InitialWithoutLevels_IsAnError()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.Room("Room_S").scale = new RoomScaleLayout { initial = "Half" };
            AssertMentions(Invalid(level), "Room_S", "needs scale.levels");
        }

        [Test]
        public void Scale_ExcludesRotationWindowsCutsAndExterior()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            RoomLayout s = level.Room("Room_S");
            s.size = new Vector3(8f, 8f, 8f); // a valid rotatable cube, so only the scale rule can object
            s.rotation.allowedAxes.Add("X");
            AssertMentions(Invalid(level), "Room_S", "rotation");

            level = Ch5TestLevels.Unvalidated();
            level.Room("Room_S").windows.Add(new WindowLayout { wall = "South", width = 2f, height = 1f });
            AssertMentions(Invalid(level), "Room_S", "windows");

            level = Ch5TestLevels.Unvalidated();
            level.Room("Room_S").doors.Add(new DoorLayout { socketId = "S_cut", wall = "East", kind = DoorKinds.Cut });
            AssertMentions(Invalid(level), "Room_S", "Cut");

            level = Ch5TestLevels.Unvalidated();
            s = level.Room("Room_S");
            s.type = RoomTypes.Exterior;
            s.ceiling = false;
            AssertMentions(Invalid(level), "Room_S", "exterior");
        }

        [Test]
        public void Scale_DoubleEnvelopeMustBeClear()
        {
            // A small room at x = 8: clear of Room_S at ×1 (outer x ≤ 4.25) but inside its ×2 envelope (x ≤ 8.5).
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.rooms.Add(new RoomLayout { roomId = "Room_N", position = new Vector3(8f, 0f, 0f), size = new Vector3(4f, 4f, 4f) });
            AssertMentions(Invalid(level), "Room_S", "envelope", "Room_N");

            level.Room("Room_S").scale.levels = new List<string> { "Half", "One" };
            Assert.DoesNotThrow(level.Validate, "without Double the envelope is the ×1 shell");

            level.Room("Room_N").position = new Vector3(8.5f + 2.25f, 0f, 0f);
            level.Room("Room_S").scale.levels = new List<string> { "Half", "One", "Double" };
            Assert.DoesNotThrow(level.Validate, "touching the ×2 envelope is fine");
        }

        [Test]
        public void Scale_EnvelopeTreatsOtherScalableRoomsAtTheirLargest()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.Room("Room_S").scale.levels = new List<string> { "Half", "One" };
            level.rooms.Add(new RoomLayout
            {
                roomId = "Room_T", position = new Vector3(10f, 0f, 0f) /* ×1 outer x ≥ 5.75; ×2 ≥ 1.5 */, size = new Vector3(8f, 4f, 8f),
                scale = new RoomScaleLayout { levels = new List<string> { "One", "Double" } }
            });
            AssertMentions(Invalid(level), "Room_T", "envelope", "Room_S");
        }

        [Test]
        public void Scale_FloorHatchNeedsExitClearanceAtEveryLevel()
        {
            // Room_U sits right under Room_S's ×2 envelope (touching: allowed), so the floor hatch has no room to leave by.
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.Room("Room_S").doors.Add(new DoorLayout { socketId = "S_hatch", wall = "Floor", up = "North" });
            level.rooms.Add(new RoomLayout
            {
                roomId = "Room_U", position = new Vector3(0f, -4.75f, 0f), size = new Vector3(8f, 4f, 8f), ceiling = true,
                doors = new List<DoorLayout> { new DoorLayout { socketId = "U_hatch", wall = "Ceiling", up = "North" } }
            });
            AssertMentions(Invalid(level), "Room_S", "S_hatch", "exit clearance", "Room_U");

            // A permanent Fixed ↔ Fixed partner is the door's own other side.
            level.connections.Add(new ConnectionLayout { a = "S_hatch", b = "U_hatch" });
            Assert.DoesNotThrow(level.Validate);
        }

        [Test]
        public void ClearanceBox_ScalesWithTheRoom()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            RoomLayout s = level.Room("Room_S");
            DoorLayout door = s.doors[0];
            Bounds one = LevelLayout.DoorClearanceBox(s, door, 1f), two = LevelLayout.DoorClearanceBox(s, door, 2f);
            Assert.AreEqual(4.25f, one.min.z, 1e-4f, "starts at the outer face");
            Assert.AreEqual(0.225f + 0.01f, one.size.z, 1e-4f, "r − t/2 + skin past it");
            Assert.AreEqual(2.2f, one.size.x, 1e-4f);
            Assert.AreEqual(8.5f, two.min.z, 1e-4f);
            Assert.AreEqual(4.4f, two.size.x, 1e-4f);
            Assert.AreEqual(new Vector3(0f, 1.1f, 0f).y, one.center.y, 1e-4f);
        }

        // ------------------------------------------------------------ §2.2 figures, pits, concealed sockets

        [Test]
        public void Figures_SocketMustBeConcealedAndEveryConcealedSocketNeedsAFigure()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.Room("Room_H").doors.Find(d => d.socketId == "H_2").concealed = false;
            AssertMentions(Invalid(level), "figure 'F_1'", "H_2", "concealed");

            level = Ch5TestLevels.Unvalidated();
            level.figures.RemoveAt(0);
            AssertMentions(Invalid(level), "concealed socket 'H_2'", "no door figure");

            level = Ch5TestLevels.Unvalidated();
            level.figures[0].socket = "Nope";
            AssertMentions(Invalid(level), "figure 'F_1'", "unknown socket 'Nope'");

            level = Ch5TestLevels.Unvalidated();
            level.figures.Add(new FigureLayout { id = "F_3", shape = "Door", socket = "H_2", eye = level.figures[0].eye, lookAt = level.figures[0].lookAt });
            AssertMentions(Invalid(level), "figure 'F_3'", "already revealed by figure 'F_1'");
        }

        [Test]
        public void Figures_ConcealedOnlyOnFixedOrRedDoors()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            DoorLayout h2 = level.Room("Room_H").doors.Find(d => d.socketId == "H_2");
            h2.kind = DoorKinds.Fold;
            AssertMentions(Invalid(level), "H_2", "Fixed / Reconfigurable");
        }

        [TestCase("posTolerance", 0.1f, "posTolerance")]
        [TestCase("posTolerance", 0.7f, "posTolerance")]
        [TestCase("angleTolerance", 3f, "angleTolerance")]
        [TestCase("angleTolerance", 21f, "angleTolerance")]
        [TestCase("hold", 0f, "hold")]
        public void Figures_TolerancesAreRanged(string field, float value, string expected)
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            FigureLayout f = level.figures[0];
            if (field == "posTolerance") f.posTolerance = value;
            else if (field == "angleTolerance") f.angleTolerance = value;
            else f.hold = value;
            AssertMentions(Invalid(level), "figure 'F_1'", expected);
        }

        [Test]
        public void Figures_ShapeStandpointAndBridgeAreChecked()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.figures[0].shape = "Arch";
            AssertMentions(Invalid(level), "figure 'F_1'", "unknown shape 'Arch'");

            level = Ch5TestLevels.Unvalidated();
            level.figures[0].eye = new Vector3(20f, 1.65f, 0f); // between the rooms
            AssertMentions(Invalid(level), "figure 'F_1'", "not inside any room");

            level = Ch5TestLevels.Unvalidated();
            level.figures[0].eye = new Vector3(40f, 1.65f, -15.6f); // standing in H_1's doorway zone
            AssertMentions(Invalid(level), "figure 'F_1'", "doorway zone", "H_1");

            level = Ch5TestLevels.Unvalidated();
            level.figures[1].pit = "Nope";
            AssertMentions(Invalid(level), "figure 'F_2'", "unknown pit 'Nope'");

            level = Ch5TestLevels.Unvalidated();
            level.figures[1].to = level.figures[1].from;
            AssertMentions(Invalid(level), "figure 'F_2'", "apart");

            level = Ch5TestLevels.Unvalidated();
            level.figures[1].socket = "H_2";
            AssertMentions(Invalid(level), "figure 'F_2'", "cannot name a socket");
        }

        [Test]
        public void Figures_PoseMustBeAReachablePoseOfARotatableRoom()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.figures[1].pose = new FigurePoseLayout { roomId = "Room_H", pose = 0 };
            AssertMentions(Invalid(level), "figure 'F_2'", "not rotatable");

            level = Ch5TestLevels.Unvalidated();
            level.rooms.Add(new RoomLayout
            {
                roomId = "Room_R", position = new Vector3(80f, 0f, 0f), size = new Vector3(8f, 8f, 8f), ceiling = true,
                rotation = new RotationLayout { allowedAxes = new List<string> { "X" } }
            });
            RoomPose quarter = RoomPose.Identity.Turn(RotationAxis.X, 1);
            level.figures[1].pose = new FigurePoseLayout { roomId = "Room_R", pose = quarter.Index };
            Assert.DoesNotThrow(level.Validate);
            level.figures[1].pose.pose = RoomPose.Identity.Turn(RotationAxis.Y, 1).Index;
            AssertMentions(Invalid(level), "figure 'F_2'", "cannot be reached", "Room_R");
            level.figures[1].pose.pose = 24;
            AssertMentions(Invalid(level), "figure 'F_2'", "out of range");

            level.Room("Room_R").rotation.allowedAxes.Add("Z");
            level.figures[1].pose.pose = RoomPose.Identity.Turn(RotationAxis.Y, 1).Index;
            Assert.DoesNotThrow(level.Validate, "two axes reach all 24 poses");
        }

        [Test]
        public void Figures_DoNotCombineWithScale()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.figures[1].eye = new Vector3(0f, 1.65f, -2f);  // standing in Room_S (scalable)
            level.figures[1].lookAt = new Vector3(0f, 1.65f, 3f);
            AssertMentions(Invalid(level), "figure 'F_2'", "scalable room 'Room_S'");
        }

        [Test]
        public void Pits_AreChecked()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.pits[0].roomId = "Room_S";
            AssertMentions(Invalid(level), "pit 'Pit_B'", "neither rotatable nor scalable");

            level = Ch5TestLevels.Unvalidated();
            level.pits[0].returnTo = new Vector3(0f, 0f, 0f);
            AssertMentions(Invalid(level), "pit 'Pit_B'", "returnTo");

            level = Ch5TestLevels.Unvalidated();
            level.pits.Add(new PitLayout { id = "Pit_B", roomId = "Room_H", center = new Vector3(40, 0, 0), size = Vector3.one, returnTo = new Vector3(40, 0, 0) });
            AssertMentions(Invalid(level), "duplicate pit id 'Pit_B'");
        }

        // ------------------------------------------------------------ §3.2 mirrors, surfaces, casters

        [Test]
        public void Mirrors_AreChecked()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.mirrors[0].yawRange = new List<float> { 10f };
            AssertMentions(Invalid(level), "mirror 'M_1'", "yawRange must be [min, max]");

            level = Ch5TestLevels.Unvalidated();
            level.mirrors[0].initialYaw = 50f;
            AssertMentions(Invalid(level), "mirror 'M_1'", "initialYaw 50", "outside yawRange");

            level = Ch5TestLevels.Unvalidated();
            level.mirrors[0].cranks.Clear();
            AssertMentions(Invalid(level), "mirror 'M_1'", "crank");

            level = Ch5TestLevels.Unvalidated();
            level.mirrors[0].cranks.Add(new CrankLayout { id = "C_1", position = new Vector3(41, 0.5f, -12) });
            AssertMentions(Invalid(level), "mirror 'M_1'", "duplicate crank id 'C_1'");

            level = Ch5TestLevels.Unvalidated();
            level.mirrors[0].roomId = "Room_S";
            level.mirrors[0].position = new Vector3(0, 2, 0);
            AssertMentions(Invalid(level), "mirror 'M_1'", "neither rotatable nor scalable");
        }

        [Test]
        public void Mirrors_RejectYawSteps()
        {
            string json = Ch5TestLevels.Base.Replace(
                @"""yawRange"": [-37.5, 37.5], ""initialYaw"": -37.5,",
                @"""yawSteps"": [-37.5, -12.5, 12.5, 37.5], ""initial"": 0,");
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            AssertMentions(e, "Level 'Ch5_T'", "mirror 'M_1'", "yawSteps is no longer supported; use yawRange + initialYaw.");
        }

        [Test]
        public void ShadowSurfaces_AreChecked()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].rule = "Dark";
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "unknown rule 'Dark'");

            level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].area.xMax = 48.03f;
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "grid");

            level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].area.xMax = 51f;
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "inside room 'Room_H'");

            level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].y = 12f;
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "between the floor and the top");

            level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].pitReturn = "Nope";
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "unknown pit 'Nope'");

            level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].mirror = "M_9";
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "unknown mirror 'M_9'");

            level = Ch5TestLevels.Unvalidated();
            level.mirrors.Add(new MirrorLayout
            {
                id = "M_2", roomId = "Room_H", position = new Vector3(45, 8, -14),
                yawRange = new List<float> { 0, 10 }, initialYaw = 0,
                cranks = new List<CrankLayout> { new CrankLayout { id = "C_2", position = new Vector3(44, 0.5f, -12) } }
            });
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "exactly one mirror");
            level.shadowSurfaces[0].mirror = "M_2";
            Assert.DoesNotThrow(level.Validate, "naming the mirror resolves the ambiguity");

            level = Ch5TestLevels.Unvalidated();
            level.sun.direction = new Vector3(0f, 1f, 0.2f); // reflected upward by a 25° mirror
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "upward");
        }

        [Test]
        public void ShadowSurfaceRoom_MustNotScaleOrRotate()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.shadowSurfaces[0].roomId = "Room_S";
            AssertMentions(Invalid(level), "shadow surface 'SS_1'", "neither rotatable nor scalable");
        }

        [Test]
        public void Casters_AreChecked()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.casters[0].roomId = "Room_S";
            level.casters[0].center = new Vector3(0, 1, 0);
            AssertMentions(Invalid(level), "caster 'P1'", "no shadow surface");

            level = Ch5TestLevels.Unvalidated();
            level.casters[0].size = new Vector3(1, 0, 1);
            AssertMentions(Invalid(level), "caster 'P1'", "non-positive size");

            level = Ch5TestLevels.Unvalidated();
            level.casters[0].center = new Vector3(37, 9, -2);
            AssertMentions(Invalid(level), "caster 'P1'", "inside room 'Room_H'");
        }

        // ------------------------------------------------------------ unknown / duplicate keys, abilities, hints

        [TestCase("\"id\": \"F_1\", \"shape\"", "\"id\": \"F_1\", \"widht\": 2, \"shape\"", "figure 'F_1'", "widht")]
        [TestCase("\"eye\": { \"x\": 40, \"y\": 1.65, \"z\": -8 }", "\"eye\": { \"w\": 1, \"x\": 40, \"y\": 1.65, \"z\": -8 }", "figure 'F_1' 'eye'", "'w'")]
        [TestCase("\"id\": \"Pit_B\",", "\"id\": \"Pit_B\", \"depth\": 3,", "pit 'Pit_B'", "depth")]
        [TestCase("\"id\": \"M_1\",", "\"id\": \"M_1\", \"tiltDegrees\": 3,", "mirror 'M_1'", "tiltDegrees")]
        [TestCase("{ \"id\": \"C_1\",", "{ \"id\": \"C_1\", \"kind\": \"Mirror\",", "crank 'C_1'", "kind")]
        [TestCase("\"id\": \"SS_1\",", "\"id\": \"SS_1\", \"cellSize\": 0.1,", "shadow surface 'SS_1'", "cellSize")]
        [TestCase("\"xMin\": 31,", "\"xMin\": 31, \"xMin\": 32,", "shadow surface 'SS_1' area", "duplicate key 'xMin'")]
        [TestCase("\"id\": \"P1\",", "\"id\": \"P1\", \"half\": 1,", "caster 'P1'", "half")]
        [TestCase("\"initial\": \"One\" }", "\"initial\": \"One\", \"anchor\": \"Center\" }", "room 'Room_S' scale", "anchor")]
        public void UnknownKeys_NameTheLevelAndTheItem(string find, string replace, string where, string key)
        {
            Assert.AreEqual(1, CountOf(Ch5TestLevels.Base, find), find);
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(Ch5TestLevels.Base.Replace(find, replace)));
            AssertMentions(e, "Level 'Ch5_T'", where, key);
        }

        static int CountOf(string text, string part)
        {
            int count = 0;
            for (int i = text.IndexOf(part, StringComparison.Ordinal); i >= 0; i = text.IndexOf(part, i + 1, StringComparison.Ordinal)) count++;
            return count;
        }

        [Test]
        public void ScaleHint_NeedsTheScaleAbility_NewTriggersParse()
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            level.hints.Add(new LevelHint { on = "EnterScalableRoom", show = "Scale" });
            level.hints.Add(new LevelHint { on = "FigureSpotted", show = "Scan" });
            level.hints.Add(new LevelHint { on = "MirrorSpotted", show = "Scan" });
            Assert.DoesNotThrow(level.Validate);
            Assert.AreEqual(HintTrigger.EnterScalableRoom, level.hints[0].Trigger);
            Assert.AreEqual(HintVerb.Scale, level.hints[0].Verb);
            Assert.AreEqual(HintTrigger.FigureSpotted, level.hints[1].Trigger);
            Assert.AreEqual(HintTrigger.MirrorSpotted, level.hints[2].Trigger);
            level.abilities.scale = false;
            AssertMentions(Invalid(level), "Ch5_T", "hints Scale");
        }

        [Test]
        public void NewEnumValues_AreAppendedLast()
        {
            // Numeric values of existing members never shift (serialized scenes / saves store some of these).
            Assert.AreEqual(5, (int)PlayerVerb.Scale);
            Assert.AreEqual(6, (int)HintVerb.Scale);
            Assert.AreEqual(7, (int)HintTrigger.EnterScalableRoom);
            Assert.AreEqual(9, (int)HintTrigger.MirrorSpotted);
            Assert.AreEqual(10, (int)ConnectRejection.Concealed);
        }
    }
}
