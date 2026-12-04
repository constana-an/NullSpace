using System;
using System.IO;
using System.Text.RegularExpressions;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch6 P2 §6.3 footprints data: the sandbox parses; every rule has a failing example naming level + room + trail.</summary>
    public class Ch6FootprintsValidationTests
    {
        const string Path = "Assets/_Project/Data/Levels/Sandbox_SnowInn_Footprints_01.json";
        const string Prefix = "Level 'Sandbox_SnowInn_Footprints_01' room 'Room_Y' footprints 'FP_Y_1': ";

        static string Sandbox => File.ReadAllText(Path);

        static string With(string from, string to)
        {
            string json = Sandbox;
            Assert.AreEqual(1, Count(json, from), $"fixture text '{from}' must occur once");
            return json.Replace(from, to);
        }

        static string NoSnow()
        {
            string json = Regex.Replace(Sandbox, @",\s*" + Regex.Escape(Snow), "");
            Assert.AreNotEqual(Sandbox, json, "fixture snow line");
            return json;
        }

        static int Count(string s, string part)
        {
            int n = 0;
            for (int i = s.IndexOf(part, StringComparison.Ordinal); i >= 0; i = s.IndexOf(part, i + 1, StringComparison.Ordinal)) n++;
            return n;
        }

        static void AssertInvalid(string json, string expected)
        {
            var ex = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
            StringAssert.Contains(expected, ex.Message);
        }

        const string Lantern = @"""lantern"": { ""x"": -5, ""y"": 0, ""z"": -4 }";
        const string Snow = @"""snow"": { ""center"": { ""x"": 0, ""y"": 0, ""z"": -1 }, ""size"": { ""x"": 14, ""y"": 0, ""z"": 10 } }";
        const string TrayCenter = @"""center"": { ""x"": 5, ""y"": 0, ""z"": 2.8 }";

        [Test]
        public void Sandbox_ParsesAndValidates()
        {
            LevelLayout level = LevelLayout.FromJson(Sandbox);
            Assert.IsTrue(level.HasFootprints);
            Assert.IsTrue(level.HasCh6Data);
            Assert.AreEqual(3f, level.footprintSpeed);
            (RoomLayout room, FootprintLayout trail) = level.FindFootprints("FP_Y_1");
            Assert.AreEqual("Room_Y", room.roomId);
            Assert.AreEqual("Plate_Y_1", trail.plate);
            Assert.IsTrue(trail.HasSnow);
            Assert.AreEqual(-7f, trail.SnowRect(room).xMin, 1e-5f);
            Assert.AreEqual(4f, trail.SnowRect(room).yMax, 1e-5f);
        }

        [Test]
        public void EveryOtherLevel_HasNoFootprints_AndDefaultSpeed()
        {
            foreach (string path in Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
            {
                if (path.EndsWith("Sandbox_SnowInn_Footprints_01.json", StringComparison.Ordinal) || System.IO.Path.GetFileName(path).StartsWith("Level_C6_", StringComparison.Ordinal)) continue; // ch6 levels use it
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsFalse(level.HasFootprints, path);
                Assert.AreEqual(LevelLayout.DefaultFootprintSpeed, level.footprintSpeed, path);
            }
        }

        [Test]
        public void SnowMissing_IsTheWholeFloor()
        {
            LevelLayout level = LevelLayout.FromJson(NoSnow());
            (RoomLayout room, FootprintLayout trail) = level.FindFootprints("FP_Y_1");
            Assert.IsFalse(trail.HasSnow);
            Assert.AreEqual(-7f, trail.SnowRect(room).xMin, 1e-5f);
            Assert.AreEqual(6f, trail.SnowRect(room).yMax, 1e-5f);
        }

        [Test] public void UnknownKey_NamesTheTrail() =>
            AssertInvalid(With(Lantern, Lantern + @", ""speed"": 2"), "room 'Room_Y' footprints 'FP_Y_1' has unknown key 'speed'");

        [Test] public void UnknownSnowKey_NamesTheTrail() =>
            AssertInvalid(With(Snow, Snow.Replace("\"size\"", "\"width\": 1, \"size\"")), "footprints 'FP_Y_1' snow has unknown key 'width'");

        [Test] public void MissingId() =>
            AssertInvalid(With(@"""id"": ""FP_Y_1"",", ""), "Level 'Sandbox_SnowInn_Footprints_01' room 'Room_Y' footprints '#0': is missing 'id'.");

        [Test] public void SpeedOutOfRange() =>
            AssertInvalid(With(@"""footprintSpeed"": 3.0", @"""footprintSpeed"": 9"), "Level 'Sandbox_SnowInn_Footprints_01': footprintSpeed 9 must be in [1.5, 6].");

        [Test] public void LanternOffTheFloor() =>
            AssertInvalid(With(Lantern, @"""lantern"": { ""x"": -5, ""y"": 0.5, ""z"": -4 }"), Prefix + "lantern must stand on the floor (y 0, got 0.5).");

        [Test] public void LanternAtTheWall() =>
            AssertInvalid(With(Lantern, @"""lantern"": { ""x"": -6.8, ""y"": 0, ""z"": -4 }"),
                Prefix + "lantern at (-6.80, 0.00, -4.00) must be at least 0.3 m from the walls of room 'Room_Y'.");

        [Test] public void LanternOutsideTheSnow() =>
            AssertInvalid(With(Lantern, @"""lantern"": { ""x"": -5, ""y"": 0, ""z"": 5 }"), Prefix + "lantern must stand in the snow rectangle.");

        [Test] public void LanternOnAFixture() =>
            AssertInvalid(NoSnow().Replace(Lantern, @"""lantern"": { ""x"": -5, ""y"": 0, ""z"": 4.5 }"),
                Prefix + "lantern overlaps fixture 'Veranda_Y'.");

        [Test] public void LanternInADoorway() =>
            AssertInvalid(With(Lantern, @"""lantern"": { ""x"": 4, ""y"": 0, ""z"": -5.2 }"),
                Prefix + "lantern overlaps door 'Socket_Y_02' or its trigger zone.");

        [Test] public void SnowOffTheFloor() =>
            AssertInvalid(With(Snow, Snow.Replace(@"""z"": 10", @"""z"": 13")), Prefix + "snow rectangle must lie on the floor of room 'Room_Y'.");

        [Test] public void SnowNegativeSize() =>
            AssertInvalid(With(Snow, Snow.Replace(@"""x"": 14", @"""x"": -1")), Prefix + "snow size (-1.00, 0.00, 10.00) must be positive in x and z.");

        [Test] public void PlateUnknown() =>
            AssertInvalid(With(@"""plate"": ""Plate_Y_1""", @"""plate"": ""Plate_nope"""), Prefix + "plate 'Plate_nope' is not a pressure plate of room 'Room_Y'.");

        [Test] public void PlateMissing() =>
            AssertInvalid(With(@"""plate"": ""Plate_Y_1"",", ""), Prefix + "is missing 'plate'.");

        [Test] public void PlateOnAWall() =>
            AssertInvalid(With(@"""face"": ""Floor"",", @"""face"": ""North"",").Replace(TrayCenter, @"""center"": { ""x"": 5, ""y"": 2, ""z"": 0 }"),
                Prefix + "plate 'Plate_Y_1' must be on the floor (tray 'Tray_Y_1' is on the North).");

        [Test] public void PlateOffTheSnow() =>
            AssertInvalid(With(TrayCenter, @"""center"": { ""x"": 5, ""y"": 0, ""z"": 3.8 }"), Prefix + "plate 'Plate_Y_1' must lie inside the snow rectangle.");

        static string WithIce(float x, float z, float sx, float sz)
        {
            string ice = "\"iceFloors\": [ { \"id\": \"IceF_Y\", \"face\": \"Floor\", \"center\": { \"x\": " + F(x) + ", \"y\": 0, \"z\": " + F(z)
                         + " }, \"size\": { \"x\": " + F(sx) + ", \"y\": 0, \"z\": " + F(sz) + " } } ], ";
            return With("\"footprints\": [", ice + "\"footprints\": [");
        }

        static string F(float v) => v.ToString(System.Globalization.CultureInfo.InvariantCulture);

        [Test] public void IceInTheSnow_Parses() =>
            Assert.DoesNotThrow(() => LevelLayout.FromJson(WithIce(0, -1, 3, 3)));
        [Test] public void LanternOnIce() =>
            AssertInvalid(WithIce(-5, -4, 2, 2), Prefix + "lantern must not stand on ice");
        [Test] public void PlateOnIce() =>
            AssertInvalid(WithIce(5, 2.8f, 1, 1), Prefix + "plate 'Plate_Y_1' must not overlap ice");
        [Test] public void PlateTooCloseToTheLantern() =>
            AssertInvalid(With(Lantern, @"""lantern"": { ""x"": 3, ""y"": 0, ""z"": 1 }"),
                Prefix + "plate 'Plate_Y_1' is too close to the lantern (centre at least 2.8 m away).");

        const string Trail = @"{
          ""id"": ""FP_Y_1"",";

        [Test]
        public void DuplicateId()
        {
            string second = @"{ ""id"": ""FP_Y_1"", ""lantern"": { ""x"": 0, ""y"": 0, ""z"": -4 }, ""plate"": ""Plate_Y_1"" },
        " + Trail;
            AssertInvalid(With(Trail, second), "room 'Room_Y' footprints 'FP_Y_1': duplicate footprints id 'FP_Y_1'.");
        }

        [Test]
        public void PlateEndsTwoTrails()
        {
            string second = Trail + @" ""lantern"": { ""x"": 0, ""y"": 0, ""z"": -4 }, ""plate"": ""Plate_Y_1"" },
        {
          ""id"": ""FP_Y_0"",";
            AssertInvalid(With(Trail, second), "footprints 'FP_Y_0': plate 'Plate_Y_1' already ends footprints 'FP_Y_1'.");
        }

        [Test]
        public void StartCirclesOverlap()
        {
            string json = With(@"""plate"": { ""id"": ""Plate_Y_1"",", @"""plate"": { ""id"": ""Plate_Y_1"",")
                .Replace(@"{ ""id"": ""Veranda_Y""",
                    @"{ ""id"": ""Tray_Y_2"", ""type"": ""Tray"", ""face"": ""Floor"", ""center"": { ""x"": -3, ""y"": 0, ""z"": 2.8 }, ""inner"": 1.6, ""rim"": 0.1, ""depth"": 0.02, ""plate"": { ""id"": ""Plate_Y_2"", ""powers"": [] } },
        { ""id"": ""Veranda_Y""")
                .Replace(Trail, @"{ ""id"": ""FP_Y_2"", ""lantern"": { ""x"": -3, ""y"": 0, ""z"": -3 }, ""plate"": ""Plate_Y_2"" },
        " + Trail);
            AssertInvalid(json, "room 'Room_Y' footprints 'FP_Y_1': its start circle overlaps the one of 'FP_Y_2' (lanterns must be at least 3 m apart).");
        }

        [Test]
        public void RotatableRoom_Rejected()
        {
            // a cube room that can turn (the footprints need a fixed floor)
            string json = @"{
  ""levelId"": ""Ch6_FpRot"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": 20 } },
  ""rooms"": [ { ""roomId"": ""Room_S"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 20 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 }, ""ceiling"": true },
    { ""roomId"": ""Room_R"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 8, ""y"": 8, ""z"": 8 }, ""ceiling"": true,
    ""rotation"": { ""allowedAxes"": [""X""] },
    ""fixtures"": [ { ""id"": ""Tray_R"", ""type"": ""Tray"", ""face"": ""Floor"", ""center"": { ""x"": 2, ""y"": 0, ""z"": 2 }, ""inner"": 1.6, ""rim"": 0.1, ""depth"": 0.02, ""plate"": { ""id"": ""Plate_R"", ""powers"": [] } } ],
    ""footprints"": [ { ""id"": ""FP_R"", ""lantern"": { ""x"": -2.5, ""y"": 0, ""z"": -2.5 }, ""plate"": ""Plate_R"" } ] } ]
}";
            AssertInvalid(json, "Level 'Ch6_FpRot' room 'Room_R' footprints 'FP_R': footprints need a room that cannot rotate.");
        }
    }
}
