using System;
using System.IO;
using NullSpace.Rooms;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    public class Ch6IceValidationTests
    {
        const string Base = @"{
  ""levelId"": ""Ch6_IceVal"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": -1.5 } },
  ""meltSeconds"": 1.5,
  ""objects"": [
    { ""id"": ""Box_R"", ""type"": ""Box"", ""roomId"": ""Room_R"", ""position"": { ""x"": -1.8, ""y"": 0.6, ""z"": 1.8 }, ""size"": 1.0 }
  ],
  ""rooms"": [
    { ""roomId"": ""Room_P"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 }, ""ceiling"": true,
      ""doors"": [
        { ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true },
        { ""socketId"": ""P_2"", ""wall"": ""North"", ""offset"": -1.6, ""kind"": ""Fixed"" }
      ]
    },
    { ""roomId"": ""Room_R"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 10 }, ""size"": { ""x"": 6, ""y"": 4, ""z"": 6 }, ""ceiling"": true,
      ""windows"": [ { ""wall"": ""South"", ""offset"": 1.4, ""elevation"": 1.0, ""width"": 1.8, ""height"": 1.4 } ],
      ""doors"": [
        { ""socketId"": ""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable"" },
        { ""socketId"": ""R_2"", ""wall"": ""Floor"", ""offset"": 0, ""offsetZ"": 1.0, ""up"": ""North"", ""kind"": ""Fixed"" },
        { ""socketId"": ""R_4"", ""wall"": ""South"", ""offset"": -1.6, ""kind"": ""Fixed"" }
      ],
      ""ice"": [
        { ""id"": ""Ice_R_1"", ""seal"": ""R_2"", ""meltFrom"": [""R_1""] },
        { ""id"": ""Ice_R_2"", ""center"": { ""x"": -1.8, ""y"": 0, ""z"": 1.8 }, ""size"": { ""x"": 1.2, ""y"": 0.6, ""z"": 1.2 }, ""meltFrom"": [""R_1""] }
      ]
    },
    { ""roomId"": ""Room_L"", ""position"": { ""x"": 0, ""y"": -4, ""z"": 10 }, ""size"": { ""x"": 6, ""y"": 3.5, ""z"": 6 }, ""ceiling"": true,
      ""doors"": [ { ""socketId"": ""L_1"", ""wall"": ""Ceiling"", ""offset"": 0, ""offsetZ"": 1.0, ""up"": ""North"", ""kind"": ""Fixed"" } ]
    }
  ],
  ""connections"": [
    { ""a"": ""P_2"", ""b"": ""R_4"" },
    { ""a"": ""R_2"", ""b"": ""L_1"" }
  ]
}";

        static LevelLayout Parse(string json) => LevelLayout.FromJson(json);

        static void AssertInvalid(string json, params string[] expected)
        {
            var ex = Assert.Throws<FormatException>(() => Parse(json));
            foreach (string part in expected)
                StringAssert.Contains(part, ex.Message);
        }

        [Test]
        public void SandboxSnowInnMelt01_ParsesAndValidates()
        {
            string json = File.ReadAllText("Assets/_Project/Data/Levels/Sandbox_SnowInn_Melt_01.json");
            LevelLayout level = LevelLayout.FromJson(json);
            Assert.IsTrue(level.HasCh6Data);
            Assert.AreEqual("Sandbox_SnowInn_Melt_01", level.levelId);
        }

        [Test]
        public void ExistingLevels_AllParseAndValidateUnchanged()
        {
            string[] paths = Directory.GetFiles("Assets/_Project/Data/Levels", "*.json");
            Assert.IsNotEmpty(paths);
            foreach (string path in paths)
            {
                LevelLayout level = LevelLayout.FromJson(File.ReadAllText(path));
                Assert.IsNotNull(level, path);
            }
        }

        [Test]
        public void Base_Validates()
        {
            LevelLayout level = Parse(Base);
            Assert.AreEqual(1.5f, level.meltSeconds);
        }

        // Rule 1: meltSeconds in [0.25, 5]
        [Test]
        public void MeltSeconds_BoundaryPositive_AndOutOfRangeNegative()
        {
            Parse(Base.Replace(@"""meltSeconds"": 1.5", @"""meltSeconds"": 0.25"));
            Parse(Base.Replace(@"""meltSeconds"": 1.5", @"""meltSeconds"": 5.0"));
            AssertInvalid(Base.Replace(@"""meltSeconds"": 1.5", @"""meltSeconds"": 0.2"), "Ch6_IceVal", "meltSeconds");
            AssertInvalid(Base.Replace(@"""meltSeconds"": 1.5", @"""meltSeconds"": 5.5"), "Ch6_IceVal", "meltSeconds");
        }

        // Rule 2: steam door must be Fixed/Reconfigurable and not concealed
        [Test]
        public void SteamDoor_FixedPositive_AndFoldCutConcealedNegative()
        {
            string fixedSteam = Base.Replace(
                @"{ ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true }",
                @"{ ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Fixed"", ""steam"": true }")
                .Replace(@"{ ""socketId"": ""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable"" }",
                @"{ ""socketId"": ""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Fixed"" }")
                .Replace(@"{ ""a"": ""R_2"", ""b"": ""L_1"" }",
                @"{ ""a"": ""R_2"", ""b"": ""L_1"" }, { ""a"": ""P_1"", ""b"": ""R_1"" }");
            Parse(fixedSteam);

            AssertInvalid(Base.Replace(
                @"{ ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true }",
                @"{ ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Fold"", ""steam"": true }"),
                "Ch6_IceVal", "Room_P", "P_1");

            AssertInvalid(Base.Replace(
                @"{ ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true }",
                @"{ ""socketId"": ""P_1"", ""wall"": ""West"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true, ""concealed"": true }"),
                "Ch6_IceVal", "Room_P", "P_1");
        }

        // Rule 3: ice id non-empty & unique; exactly one of seal or box size
        [Test]
        public void IceIdAndShape_NegativeCases()
        {
            AssertInvalid(Base.Replace(@"""id"": ""Ice_R_1"", ", ""), "Ch6_IceVal", "Room_R", "#0");
            AssertInvalid(Base.Replace(@"""id"": ""Ice_R_2""", @"""id"": ""Ice_R_1"""), "Ch6_IceVal", "Room_R", "Ice_R_1");
            AssertInvalid(Base.Replace(@"""seal"": ""R_2""", @"""seal"": ""R_2"", ""size"": { ""x"": 1, ""y"": 1, ""z"": 1 }"),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            AssertInvalid(Base.Replace(@"""seal"": ""R_2"", ", ""), "Ch6_IceVal", "Room_R", "Ice_R_1");
        }

        // Rule 4: seal rules
        [Test]
        public void Seal_Rules_NegativeCases()
        {
            AssertInvalid(Base.Replace(@"""seal"": ""R_2""", @"""seal"": ""P_2"""), "Ch6_IceVal", "Room_R", "Ice_R_1");
            AssertInvalid(Base.Replace(@"""seal"": ""R_2""", @"""seal"": ""R_1""")
                .Replace(@"""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable""",
                    @"""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true"),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            AssertInvalid(Base.Replace(
                @"""socketId"": ""R_2"", ""wall"": ""Floor"", ""offset"": 0, ""offsetZ"": 1.0, ""up"": ""North"", ""kind"": ""Fixed""",
                @"""socketId"": ""R_2"", ""wall"": ""Floor"", ""offset"": 0, ""offsetZ"": 1.0, ""up"": ""North"", ""kind"": ""Fold""")
                .Replace(@",
    { ""a"": ""R_2"", ""b"": ""L_1"" }", ""),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            AssertInvalid(Base.Replace(
                @"{ ""id"": ""Ice_R_2"", ""center"": { ""x"": -1.8, ""y"": 0, ""z"": 1.8 }, ""size"": { ""x"": 1.2, ""y"": 0.6, ""z"": 1.2 }, ""meltFrom"": [""R_1""] }",
                @"{ ""id"": ""Ice_R_2"", ""seal"": ""R_2"", ""meltFrom"": [""R_1""] }"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");
        }

        // Rule 5: box ice size, interior, and overlaps (touching allowed, strict overlap rejected)
        [Test]
        public void BoxIce_SizeAndInterior_NegativeCases()
        {
            AssertInvalid(Base.Replace(@"""size"": { ""x"": 1.2, ""y"": 0.6, ""z"": 1.2 }", @"""size"": { ""x"": 0.15, ""y"": 0.6, ""z"": 1.2 }"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");
            AssertInvalid(Base.Replace(@"""size"": { ""x"": 1.2, ""y"": 0.6, ""z"": 1.2 }", @"""size"": { ""x"": 6.5, ""y"": 0.6, ""z"": 1.2 }"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");
            AssertInvalid(Base.Replace(@"""center"": { ""x"": -1.8, ""y"": 0, ""z"": 1.8 }", @"""center"": { ""x"": -2.6, ""y"": 0, ""z"": 1.8 }"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");
        }

        [Test]
        public void BoxIce_Overlaps_DoorWindowApertureFixtureObject()
        {
            // Touching door opening (R_1 is on East wall x=3, z in [-1.1, 1.1], y in [0, 2.2], extruded to x=2.5)
            Parse(Base.Replace(@"""x"": -1.8, ""y"": 0, ""z"": 1.8", @"""x"": 1.9, ""y"": 0, ""z"": 0")); // x in [1.3, 2.5], touching x=2.5
            // Overlapping door opening (x=2.0 -> max.x = 2.6 > 2.5)
            AssertInvalid(Base.Replace(@"""x"": -1.8, ""y"": 0, ""z"": 1.8", @"""x"": 2.0, ""y"": 0, ""z"": 0"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");

            // Overlapping window opening (South wall z=-3, offset=1.4, width=1.8, elevation=1.0, height=1.4 -> extruded z in [-3, -2.5])
            AssertInvalid(Base.Replace(@"""x"": -1.8, ""y"": 0, ""z"": 1.8", @"""x"": 1.4, ""y"": 0.8, ""z"": -2.2"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");

            // Overlapping aperture (Ceiling skylight at offset=2.0, offsetZ=2.0, size=1.2 -> extruded y in [3.5, 4.0])
            string withAp = Base.Replace(@"""ice"": [",
                @"""apertures"": [ { ""id"": ""Ap_1"", ""wall"": ""Ceiling"", ""offset"": 2.0, ""offsetZ"": 2.0, ""size"": 1.2 } ], ""ice"": [");
            Parse(withAp);
            AssertInvalid(withAp.Replace(@"""x"": -1.8, ""y"": 0, ""z"": 1.8", @"""x"": 2.0, ""y"": 3.0, ""z"": 2.0"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");

            // Overlapping fixture (Block at center (2, 0.5, 2), size (1, 1, 1))
            string withFix = Base.Replace(@"""ice"": [",
                @"""fixtures"": [ { ""id"": ""Blk_1"", ""type"": ""Block"", ""center"": { ""x"": 2.0, ""y"": 0.5, ""z"": 2.0 }, ""size"": { ""x"": 1, ""y"": 1, ""z"": 1 } } ], ""ice"": [");
            Parse(withFix);
            AssertInvalid(withFix.Replace(@"""x"": -1.8, ""y"": 0, ""z"": 1.8", @"""x"": 2.0, ""y"": 0, ""z"": 2.0"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");

            // Box sitting on ice (y=0.6) is already valid in Base; overlapping box (y=0.4) is rejected
            AssertInvalid(Base.Replace(@"""x"": -1.8, ""y"": 0.6, ""z"": 1.8", @"""x"": -1.8, ""y"": 0.4, ""z"": 1.8"),
                "Ch6_IceVal", "Room_R", "Ice_R_2");
        }

        // Rule 6: meltFrom
        [Test]
        public void MeltFrom_Rules_PositiveAndNegative()
        {
            // Empty meltFrom
            AssertInvalid(Base.Replace(@"""meltFrom"": [""R_1""]", @"""meltFrom"": []"),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            // Entry not in this room
            AssertInvalid(Base.Replace(@"""meltFrom"": [""R_1""]", @"""meltFrom"": [""P_1""]"),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            // Entry is Fold/Cut
            AssertInvalid(Base.Replace(@"""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable""",
                @"""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Fold"""),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            // Cannot ever get steam: type mismatch
            AssertInvalid(Base.Replace(@"""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable""",
                @"""R_1"", ""wall"": ""East"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""type"": ""Alt"""),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            // Cannot ever get steam: Fixed R_4 connected to P_2 (no steam)
            AssertInvalid(Base.Replace(@"""meltFrom"": [""R_1""]", @"""meltFrom"": [""R_4""]"),
                "Ch6_IceVal", "Room_R", "Ice_R_1");
            // Zoned: different zones cannot link Reconfigurable doors
            string zoned = Base.Replace(@"""connections"": [",
                @"""zones"": [
    { ""id"": ""Z1"", ""rooms"": [""Room_P""], ""checkpoints"": [{ ""id"": ""CP1"", ""roomId"": ""Room_P"", ""center"": {""x"":0,""y"":0,""z"":0}, ""size"": {""x"":2,""y"":2,""z"":2}, ""spawn"": {""x"":0,""y"":0,""z"":0} }] },
    { ""id"": ""Z2"", ""rooms"": [""Room_R"", ""Room_L""], ""checkpoints"": [{ ""id"": ""CP2"", ""roomId"": ""Room_R"", ""center"": {""x"":0,""y"":0,""z"":0}, ""size"": {""x"":2,""y"":2,""z"":2}, ""spawn"": {""x"":0,""y"":0,""z"":-2} }] }
  ],
  ""connections"": [");
            AssertInvalid(zoned, "Ch6_IceVal", "Room_R", "Ice_R_1");
        }

        [Test]
        public void RotatableAndExteriorRooms_MayHoldIce()
        {
            const string json = @"{
  ""levelId"": ""Ch6_RotExt"",
  ""playerSpawn"": { ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 } },
  ""rooms"": [
    { ""roomId"": ""Ext"", ""type"": ""Exterior"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 8, ""y"": 4, ""z"": 8 },
      ""doors"": [ { ""socketId"": ""E_1"", ""wall"": ""North"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true } ],
      ""ice"": [ { ""id"": ""Ice_Ext"", ""center"": { ""x"": 0, ""y"": 0, ""z"": 0 }, ""size"": { ""x"": 1, ""y"": 1, ""z"": 1 }, ""meltFrom"": [""E_1""] } ]
    },
    { ""roomId"": ""Rot"", ""position"": { ""x"": 0, ""y"": 0, ""z"": 20 }, ""size"": { ""x"": 6, ""y"": 6, ""z"": 6 }, ""ceiling"": true,
      ""rotation"": { ""allowedAxes"": [""X""] },
      ""doors"": [
        { ""socketId"": ""Rot_1"", ""wall"": ""South"", ""offset"": 0, ""kind"": ""Reconfigurable"" },
        { ""socketId"": ""Rot_2"", ""wall"": ""Floor"", ""offset"": 0, ""offsetZ"": 0, ""up"": ""North"", ""kind"": ""Fixed"" }
      ],
      ""ice"": [ { ""id"": ""Ice_Rot"", ""seal"": ""Rot_2"", ""meltFrom"": [""Rot_1""] } ]
    }
  ]
}";
            // Note: Ext has E_1 as steam and Ice_Ext has meltFrom E_1 -> wait: S != entry! So add a second door in Ext for steam!
            string valid = json.Replace(
                @"{ ""socketId"": ""E_1"", ""wall"": ""North"", ""offset"": 0, ""kind"": ""Reconfigurable"", ""steam"": true }",
                @"{ ""socketId"": ""E_1"", ""wall"": ""North"", ""offset"": -2, ""kind"": ""Reconfigurable"" }, { ""socketId"": ""E_2"", ""wall"": ""North"", ""offset"": 2, ""kind"": ""Reconfigurable"", ""steam"": true }");
            LevelLayout level = Parse(valid);
            Assert.IsTrue(level.HasCh6Data);
        }
    }
}
