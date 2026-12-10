using System;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Ch5_Night_Amendment §3: night level fields, defaults, validation (one case per error) and key checks.</summary>
    public class Ch5NightLayoutTests
    {
        static FormatException Invalid(LevelLayout level) => Assert.Throws<FormatException>(level.Validate);

        static void AssertMentions(Exception e, params string[] parts)
        {
            foreach (string part in parts) StringAssert.Contains(part, e.Message);
        }

        static LevelLayout Night(Action<LevelLayout> change = null)
        {
            LevelLayout level = Ch5NightTestLevels.Unvalidated();
            change?.Invoke(level);
            return level;
        }

        static LevelLayout Day(Action<LevelLayout> change)
        {
            LevelLayout level = Ch5TestLevels.Unvalidated();
            change(level);
            return level;
        }

        static RoomLayout H(LevelLayout l) => l.Room("Room_H");
        static TimeSwitchRequiresLayout Requires(LevelLayout l) => l.timeSwitch.requires ??= new TimeSwitchRequiresLayout();

        // ---------------------------------------------------------------- parsing and defaults

        [Test]
        public void NightLevel_ParsesEveryField()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            Assert.IsTrue(level.HasNight);
            Assert.IsTrue(level.HasCh5Data);
            Assert.AreEqual(Ch5NightTestLevels.Moon, level.sun.night.direction);
            Assert.AreEqual(Vector3.down, level.LightDirection(TimeOfDay.Day));
            Assert.AreEqual(Ch5NightTestLevels.Moon.normalized, level.LightDirection(TimeOfDay.Night));

            Assert.IsTrue(level.HasTimeSwitch);
            Assert.AreEqual("Room_H", level.timeSwitch.roomId);
            Assert.IsTrue(level.timeSwitch.IsNightDoor("H_1"));
            Assert.IsFalse(level.timeSwitch.IsNightDoor("H_2"));

            Assert.AreEqual(2, level.nightStars.Count);
            NightStarLayout t = level.NightStar("Star_T"), s = level.NightStar("Star_S");
            Assert.IsTrue(t.HasTrigger);
            Assert.IsFalse(t.HasSensor);
            Assert.AreEqual(new Vector3(0f, 0f, -10f), t.trigger.center);
            Assert.IsTrue(s.HasSensor);
            Assert.IsFalse(s.HasTrigger, "a missing trigger arrives as an all-default instance and means none");
            Assert.IsTrue(s.WantsLit);

            Assert.IsTrue(level.HasNightGoal);
            Assert.AreEqual("Room_H", level.nightGoal.roomId);

            FigureLayout door = level.figures[0], bridge = level.figures[1];
            Assert.AreEqual("day", door.TimeText);
            Assert.IsFalse(door.IsNightFigure);
            Assert.IsFalse(door.HasRequires);
            Assert.IsTrue(door.PresentAt(TimeOfDay.Day) && door.PresentAt(TimeOfDay.Night));
            Assert.IsTrue(bridge.IsNightFigure);
            Assert.IsFalse(bridge.PresentAt(TimeOfDay.Day));
            Assert.IsTrue(bridge.PresentAt(TimeOfDay.Night));
            CollectionAssert.AreEqual(new[] { "Star_T" }, bridge.requires.nightStars);

            ShadowSurfaceLayout ss1 = level.shadowSurfaces[0], ssn = level.shadowSurfaces[1];
            Assert.IsTrue(ss1.PresentAt(TimeOfDay.Day));
            Assert.IsFalse(ss1.PresentAt(TimeOfDay.Night));
            Assert.IsFalse(ssn.PresentAt(TimeOfDay.Day));
            Assert.IsTrue(ssn.PresentAt(TimeOfDay.Night));

            Assert.IsTrue(H(level).fixtures[0].latch);
            CollectionAssert.AreEqual(new[] { "Sensor_H" }, level.LatchSourceIds());

            ApertureLayout sky = level.Room("Room_S").apertures[0];
            Assert.IsTrue(sky.occlusion);
            Assert.IsTrue(level.ApertureTestsOcclusion(sky));
            Assert.IsTrue(level.NeedsSunOcclusionModel);
            Assert.IsFalse(level.sun.occlusion);

            Assert.AreEqual(HintTrigger.NightFall, level.hints[0].Trigger);
            Assert.AreEqual(HintVerb.Night, level.hints[0].Verb);
        }

        [Test]
        public void MissingNightFields_DefaultToAbsent()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5TestLevels.Base);
            Assert.IsFalse(level.HasNight);
            Assert.IsNotNull(level.sun.night, "JsonUtility gives an all-default instance, never null");
            Assert.IsFalse(level.HasTimeSwitch);
            Assert.IsFalse(level.HasNightGoal);
            Assert.AreEqual(0, level.nightStars.Count);
            Assert.AreEqual(0, level.LatchSourceIds().Count);
            Assert.IsFalse(level.NeedsSunOcclusionModel);
            foreach (FigureLayout f in level.figures)
            {
                Assert.AreEqual("day", f.TimeText);
                Assert.IsFalse(f.HasRequires);
                Assert.IsTrue(f.PresentAt(TimeOfDay.Day));
            }
            Assert.AreEqual("both", level.shadowSurfaces[0].TimeText);
            Assert.Throws<InvalidOperationException>(() => level.LightDirection(TimeOfDay.Night));
        }

        [Test]
        public void ShippedLevels_StillValidate()
        {
            foreach (string file in System.IO.Directory.GetFiles("Assets/_Project/Data/Levels", "*.json"))
                Assert.DoesNotThrow(() => LevelLayout.FromJson(System.IO.File.ReadAllText(file)), file);
        }

        [Test]
        public void NewHintEnumValues_AreAppendedLast()
        {
            Assert.AreEqual(10, (int)HintTrigger.NightFall);
            Assert.AreEqual(9, (int)HintVerb.Night);
        }

        // ---------------------------------------------------------------- a level without sun.night

        static IEnumerable<TestCaseData> DayLevelNightFields()
        {
            yield return new TestCaseData((Action<LevelLayout>)(l => l.timeSwitch = new TimeSwitchLayout { roomId = "Room_H", nightDoors = { "H_1" } }), "timeSwitch needs sun.night").SetName("NoNight_TimeSwitch");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.nightStars.Add(new NightStarLayout { id = "S", sensor = "X", when = "lit" })), "nightStars needs sun.night").SetName("NoNight_NightStars");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.nightGoal = new RoomBoxLayout { roomId = "Room_H", size = Vector3.one }), "nightGoal needs sun.night").SetName("NoNight_NightGoal");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.figures[1].time = "night"), "figure 'F_2' time night needs sun.night").SetName("NoNight_FigureTime");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.figures[1].requires.nightStars.Add("S")), "figure 'F_2' requires needs sun.night").SetName("NoNight_FigureRequires");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.shadowSurfaces[0].time = "both"), "shadow surface 'SS_1' time both needs sun.night").SetName("NoNight_SurfaceTime");
            yield return new TestCaseData((Action<LevelLayout>)(l => H(l).fixtures.Add(new FixtureLayout
            {
                id = "Sensor_L", type = "Sensor", face = "North", center = new Vector3(0f, 2f, 16f), latch = true
            })), "source 'Sensor_L' latch needs sun.night").SetName("NoNight_SensorLatch");
            yield return new TestCaseData((Action<LevelLayout>)(l => H(l).fixtures.Add(new FixtureLayout
            {
                id = "Tray_L", type = "Tray", face = "North", center = new Vector3(0f, 2f, 0f),
                plate = new PlateLayout { id = "Plate_L", latch = true }
            })), "source 'Plate_L' latch needs sun.night").SetName("NoNight_PlateLatch");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.hints.Add(new LevelHint { on = "NightFall", show = "Scan" })), "hint on NightFall needs sun.night").SetName("NoNight_HintNightFall");
            yield return new TestCaseData((Action<LevelLayout>)(l => l.hints.Add(new LevelHint { on = "LevelStart", show = "Night" })), "hint on LevelStart needs sun.night").SetName("NoNight_HintNight");
        }

        /// <summary>Ch7_Stage_Machinery_Contract §8 (user 2026-12-09): a chapter 7 level latches without a night (the
        /// opera's pit lintel); the night rule still holds for every other level (NoNight_SensorLatch above).</summary>
        [Test]
        public void Ch7Level_MayLatchWithoutNight()
        {
            LevelLayout opera = LevelLayout.FromJson(System.IO.File.ReadAllText("Assets/_Project/Data/Levels/Level_C7_Opera.json"));
            Assert.IsTrue(opera.IsCh7Level);
            Assert.IsFalse(opera.HasTimeSwitch);
            CollectionAssert.Contains(opera.LatchSourceIds(), "Sensor_Pit");
            Assert.IsFalse(Day(l => { }).IsCh7Level, "the ch5 test level is not a chapter 7 level");
        }

        [TestCaseSource(nameof(DayLevelNightFields))]
        public void LevelWithoutNight_RejectsNightFields(Action<LevelLayout> change, string message)
        {
            AssertMentions(Invalid(Day(change)), "Ch5_T", message, "(a level without night may not use night fields)");
        }

        [Test]
        public void ApertureOcclusion_CannotCombineWithLevelOcclusion_EvenWithoutNight()
        {
            LevelLayout day = Day(l =>
            {
                l.sun.occlusion = true;
                l.Room("Room_S").apertures.Add(new ApertureLayout { id = "Sky", wall = "Ceiling", size = 1.2f, occlusion = true });
            });
            AssertMentions(Invalid(day), "Ch5_T", "aperture 'Sky' has occlusion, which cannot be combined with the level's sun.occlusion");
            LevelLayout alone = Day(l => l.Room("Room_S").apertures.Add(new ApertureLayout { id = "Sky", wall = "Ceiling", size = 1.2f, occlusion = true }));
            Assert.DoesNotThrow(alone.Validate, "per-aperture occlusion alone needs no night");
        }

        [Test]
        public void TimeSwitchRequires_ParsesAndGates()
        {
            LevelLayout plain = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            Assert.AreEqual(0, plain.timeSwitch.RequiredLatches.Count, "no requires = no gate (old behaviour)");
            Assert.IsTrue(plain.timeSwitch.NightAllowed(null));

            string json = Ch5NightTestLevels.Night.Replace(@"""nightDoors"": [""H_1""] }",
                @"""nightDoors"": [""H_1""], ""requires"": { ""latched"": [""Sensor_H""] } }");
            LevelLayout gated = LevelLayout.FromJson(json);
            CollectionAssert.AreEqual(new[] { "Sensor_H" }, gated.timeSwitch.RequiredLatches);
            Assert.IsFalse(gated.timeSwitch.NightAllowed(null));
            Assert.IsFalse(gated.timeSwitch.NightAllowed(_ => false));
            Assert.IsTrue(gated.timeSwitch.NightAllowed(id => id == "Sensor_H"));
        }

        [Test]
        public void TimeSwitchRequires_NeedsNight()
        {
            // a level without sun.night may not write a timeSwitch at all (requires included): the existing rule
            LevelLayout day = Day(l => l.timeSwitch = new TimeSwitchLayout { roomId = "Room_S", requires = new TimeSwitchRequiresLayout { latched = { "X" } } });
            AssertMentions(Invalid(day), "Ch5_T", "timeSwitch needs sun.night");
        }

        /// <summary>Rule C review §1.2: a timeSwitch with only <c>requires</c> is a written timeSwitch (check_ch5 parity).</summary>
        [Test]
        public void TimeSwitchRequiresOnly_IsATimeSwitch()
        {
            LevelLayout day = Day(l => l.timeSwitch = new TimeSwitchLayout { requires = new TimeSwitchRequiresLayout { latched = { "X" } } });
            AssertMentions(Invalid(day), "Ch5_T", "timeSwitch needs sun.night");
            LevelLayout night = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            night.timeSwitch = new TimeSwitchLayout { requires = new TimeSwitchRequiresLayout { latched = { "Sensor_H" } } };
            AssertMentions(Invalid(night), "Ch5_N", "timeSwitch names unknown room");
        }

        /// <summary>
        /// Rule C review §1.1 / §1.3 C: a written <c>requires</c> without a source is an error in Validate too, not only
        /// in the key check; an unwritten one (FromJson leaves <c>written</c> false) is no gate.
        /// </summary>
        [Test]
        public void TimeSwitchRequires_EmptyIsRejectedByValidate()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            Assert.IsFalse(level.timeSwitch.requires.written, "no requires written = no gate");
            Assert.DoesNotThrow(level.Validate);
            level.timeSwitch.requires = new TimeSwitchRequiresLayout { written = true };
            Assert.AreEqual("Level 'Ch5_N': timeSwitch.requires.latched must list at least one latch source.", Invalid(level).Message);
        }

        const string NightSunJson = @"""sun"": { ""night"": { ""direction"": { ""x"": -0.457, ""y"": -0.407, ""z"": 0.791 } } },";
        const string SwitchJson = @"""timeSwitch"": { ""roomId"": ""Room_H"", ""nightDoors"": [""H_1""] },";

        static string Json(string sun, string timeSwitch)
        {
            StringAssert.Contains(NightSunJson, Ch5NightTestLevels.Night);
            StringAssert.Contains(SwitchJson, Ch5NightTestLevels.Night);
            return Ch5NightTestLevels.Night.Replace(NightSunJson, sun).Replace(SwitchJson, timeSwitch);
        }

        static string FromJsonError(string json) => Assert.Throws<FormatException>(() => LevelLayout.FromJson(json)).Message;

        /// <summary>
        /// Rule C review §1.3 A / B: an empty written <c>requires</c> is reported after the errors check_ch5 reports
        /// first (no sun.night; an unknown room), not by the key check ahead of them.
        /// </summary>
        [Test]
        public void TimeSwitchRequires_Empty_ReportedInCheckCh5Order()
        {
            string day = Json(@"""sun"": { },", @"""timeSwitch"": { ""roomId"": ""Room_H"", ""nightDoors"": [""H_1""], ""requires"": { } },");
            StringAssert.Contains("Level 'Ch5_N': timeSwitch needs sun.night", FromJsonError(day));
            string unknownRoom = Json(NightSunJson, @"""timeSwitch"": { ""roomId"": ""Room_X"", ""nightDoors"": [""H_1""], ""requires"": { } },");
            Assert.AreEqual("Level 'Ch5_N': timeSwitch names unknown room 'Room_X'.", FromJsonError(unknownRoom));
        }

        /// <summary>Rule C review §1.2 / parity §3.2 item 4: a timeSwitch that writes only an empty <c>requires</c> is a timeSwitch.</summary>
        [Test]
        public void TimeSwitchWithOnlyEmptyRequires_IsATimeSwitch()
        {
            string day = Json(@"""sun"": { },", @"""timeSwitch"": { ""requires"": { } },");
            StringAssert.Contains("Level 'Ch5_N': timeSwitch needs sun.night", FromJsonError(day));
            string night = Json(NightSunJson, @"""timeSwitch"": { ""requires"": null },");
            StringAssert.Contains("Level 'Ch5_N': timeSwitch names unknown room", FromJsonError(night));
        }

        /// <summary>Parity §3.2 item 6: an unknown figure time is an error on a level without night too (check_ch5).</summary>
        [Test]
        public void UnknownFigureTime_OnADayLevel_IsAnError()
        {
            LevelLayout day = Day(l => l.figures[0].time = "dusk");
            Assert.AreEqual($"Level 'Ch5_T': figure '{day.figures[0].id}' has unknown time 'dusk' (day | night).", Invalid(day).Message);
        }

        /// <summary>Parity review §1 item 1: a night / aperture message names the level once.</summary>
        [Test]
        public void NightMessages_NameTheLevelOnce()
        {
            LevelLayout level = LevelLayout.FromJson(Ch5NightTestLevels.Night);
            level.timeSwitch.roomId = "Room_X";
            Assert.AreEqual("Level 'Ch5_N': timeSwitch names unknown room 'Room_X'.", Invalid(level).Message);
        }

        // ---------------------------------------------------------------- night validation, one case per error

        static IEnumerable<TestCaseData> NightErrors()
        {
            TestCaseData Case(string name, Action<LevelLayout> change, string message) =>
                new TestCaseData(change, message).SetName("Night_" + name);

            yield return Case("DirectionNotUnit", l => l.sun.night.direction = new Vector3(0f, -2f, 0f), "sun.night.direction (0.00, -2.00, 0.00) must be a unit vector pointing down (y < 0).");
            yield return Case("DirectionUp", l => l.sun.night.direction = Vector3.up, "sun.night.direction (0.00, 1.00, 0.00) must be a unit vector pointing down");
            yield return Case("NoTimeSwitch", l => l.timeSwitch = new TimeSwitchLayout(), "a level with sun.night needs timeSwitch.");
            yield return Case("SwitchUnknownRoom", l => l.timeSwitch.roomId = "Room_X", "timeSwitch names unknown room 'Room_X'.");
            yield return Case("SwitchScalableRoom", l => l.timeSwitch = new TimeSwitchLayout { roomId = "Room_S", nightDoors = { "S_1" } }, "timeSwitch room 'Room_S' must be neither rotatable nor scalable.");
            yield return Case("NoNightDoors", l => l.timeSwitch.nightDoors.Clear(), "timeSwitch.nightDoors must name at least one door of 'Room_H'.");
            yield return Case("ForeignNightDoor", l => l.timeSwitch.nightDoors.Add("S_1"), "timeSwitch night door 'S_1' is not a door of room 'Room_H'.");
            yield return Case("NightDoorTwice", l => l.timeSwitch.nightDoors.Add("H_1"), "timeSwitch.nightDoors lists a door twice.");
            // §10 rule C (check_ch5: timeSwitch.requires.latched); the empty list is a key-level check (see below)
            yield return Case("RequiresTwice", l => Requires(l).latched.AddRange(new[] { "Sensor_H", "Sensor_H" }), "timeSwitch.requires.latched lists a source twice.");
            yield return Case("RequiresUnknown", l => Requires(l).latched.Add("Nope"), "timeSwitch requires unknown source 'Nope'.");
            yield return Case("RequiresNotLatching", l =>
            {
                H(l).fixtures.Add(new FixtureLayout { id = "Sensor_Free", type = "Sensor", face = "North", center = new Vector3(2f, 2f, 16f) });
                Requires(l).latched.Add("Sensor_Free");
            }, "timeSwitch requires source 'Sensor_Free', which does not latch.");
            yield return Case("StarNoId", l => l.nightStars[1].id = "", "night star #1 is missing 'id'.");
            yield return Case("StarDuplicate", l => l.nightStars[1].id = "Star_T", "duplicate night star id 'Star_T'.");
            yield return Case("StarNeither", l => l.nightStars[1].sensor = null, "night star 'Star_S' needs exactly one of 'trigger' and 'sensor'.");
            yield return Case("StarBoth", l => l.nightStars[0].sensor = "Sensor_H", "night star 'Star_T' needs exactly one of 'trigger' and 'sensor'.");
            yield return Case("TriggerUnknownRoom", l => l.nightStars[0].trigger.roomId = "Room_X", "night star 'Star_T': trigger names unknown room 'Room_X'.");
            yield return Case("TriggerSize", l => l.nightStars[0].trigger.size = new Vector3(2f, 0f, 2f), "night star 'Star_T': trigger size must be positive.");
            yield return Case("TriggerWhen", l => l.nightStars[0].when = "lit", "night star 'Star_T': 'when' is only for sensor stars.");
            yield return Case("UnknownSensor", l => l.nightStars[1].sensor = "Sensor_X", "night star 'Star_S' names unknown sensor 'Sensor_X'.");
            yield return Case("WhenInvalid", l => l.nightStars[1].when = "bright", "night star 'Star_S': when must be 'lit' or 'dark'.");
            yield return Case("FigureUnknownTime", l => l.figures[0].time = "dusk", "figure 'F_1' has unknown time 'dusk' (day | night).");
            yield return Case("RequiresOnDayFigure", l => l.figures[0].requires.nightStars.Add("Star_T"), "figure 'F_1': requires is only for night figures.");
            yield return Case("RequiresUnknownStar", l => l.figures[1].requires.nightStars.Add("Star_X"), "figure 'F_2' requires unknown night star 'Star_X'.");
            yield return Case("SurfaceUnknownTime", l => l.shadowSurfaces[0].time = "dawn", "shadow surface 'SS_1' has unknown time 'dawn' (both | day | night).");
            yield return Case("GoalUnknownRoom", l => l.nightGoal.roomId = "Room_X", "nightGoal names unknown room 'Room_X'.");
            yield return Case("GoalSize", l => l.nightGoal.size = Vector3.zero, "nightGoal size must be positive.");
            yield return Case("ApertureMargin", l =>
            {
                l.sun.night.direction = new Vector3(Mathf.Sqrt(1f - 0.22f * 0.22f), -0.22f, 0f);
            }, "aperture 'Sky_S' of room 'Room_S' in pose 0 faces the moon at 0.220, within 0.05 of the 0.2 threshold; move it or explain it in APERTURE_MARGIN_ACCEPTED.");
        }

        [TestCaseSource(nameof(NightErrors))]
        public void NightLevel_RejectsInvalidData(Action<LevelLayout> change, string message)
        {
            Assert.DoesNotThrow(Night().Validate, "the fixture itself is valid");
            AssertMentions(Invalid(Night(change)), "Level 'Ch5_N'", message);
        }

        [Test]
        public void ApertureMargin_AcceptedEntrySilencesIt()
        {
            var key = ("Ch5_N", "Sky_S", 0, TimeOfDay.Night);
            LevelLayout level = Night(l => l.sun.night.direction = new Vector3(Mathf.Sqrt(1f - 0.22f * 0.22f), -0.22f, 0f));
            LevelLayout.ApertureMarginAccepted.Add(key);
            try { Assert.DoesNotThrow(level.Validate); }
            finally { LevelLayout.ApertureMarginAccepted.Remove(key); }
        }

        [Test]
        public void NightSurface_SkipsTheDayFlatSunRule()
        {
            // A day surface whose mirror sends the sun flat fails; the same surface marked night-only does not (§2.4).
            LevelLayout flat = Night(l =>
            {
                l.mirrors[0].tilt = 60f;
                l.shadowSurfaces[1].time = "both";
            });
            AssertMentions(Invalid(flat), "shadow surface 'SS_1'", "sends the sun (nearly) flat or upward");
            LevelLayout nightOnly = Night(l =>
            {
                l.mirrors[0].tilt = 60f;
                l.shadowSurfaces[0].time = "night";
            });
            Assert.DoesNotThrow(nightOnly.Validate);
        }

        // ---------------------------------------------------------------- zones

        /// <summary>Night fixture with two zones (one room each, a checkpoint each) and no cross-zone red link.</summary>
        static LevelLayout Zoned(Action<LevelLayout> change)
        {
            return Night(l =>
            {
                l.connections.Clear();
                l.zones.Add(new ZoneLayout
                {
                    id = "ZS", rooms = { "Room_S" },
                    checkpoints = { new CheckpointLayout { id = "cp_s", roomId = "Room_S", size = new Vector3(2f, 2f, 2f) } }
                });
                l.zones.Add(new ZoneLayout
                {
                    id = "ZH", rooms = { "Room_H" },
                    checkpoints = { new CheckpointLayout { id = "cp_h", roomId = "Room_H", center = new Vector3(0f, 0f, -6f), size = new Vector3(2f, 2f, 2f), spawn = new Vector3(0f, 0f, -6f) } }
                });
                l.nightStars[0].zone = "ZH";
                l.nightStars[1].zone = "ZH";
                l.nightStars.RemoveAt(1);
                change(l);
            });
        }

        [Test]
        public void Zones_StarRules()
        {
            Assert.DoesNotThrow(Zoned(l => { }).Validate);
            AssertMentions(Invalid(Zoned(l => l.nightStars[0].zone = "ZX")), "night star 'Star_T' names unknown zone 'ZX'.");
            AssertMentions(Invalid(Zoned(l => l.nightStars.Add(new NightStarLayout { id = "Star_S", zone = "ZH", sensor = "Sensor_H", when = "dark" }))),
                "night star 'Star_S': zone 'ZH' already has night star 'Star_T' (at most one per zone).");
            AssertMentions(Invalid(Zoned(l => l.nightStars[0].zone = "ZS")), "night star 'Star_T': trigger room 'Room_H' is not in zone 'ZS'.");
            AssertMentions(Invalid(Zoned(l =>
                {
                    l.nightStars.Clear();
                    l.nightStars.Add(new NightStarLayout { id = "Star_S", zone = "ZS", sensor = "Sensor_H", when = "dark" });
                    l.figures[1].requires.nightStars.Clear();
                })),
                "night star 'Star_S': sensor 'Sensor_H' is not in zone 'ZS'.");
        }

        // ---------------------------------------------------------------- unknown / duplicate keys

        static string With(string find, string replace)
        {
            StringAssert.Contains(find, Ch5NightTestLevels.Night);
            return Ch5NightTestLevels.Night.Replace(find, replace);
        }

        [TestCase(@"""when"": ""lit"" }", @"""when"": ""lit"", ""whne"": 1 }", "Level 'Ch5_N': night star 'Star_S' has unknown key 'whne'")]
        [TestCase(@"""size"": { ""x"": 2, ""y"": 2, ""z"": 2 } } }", @"""size"": { ""x"": 2, ""y"": 2, ""z"": 2 }, ""zone"": 1 } }", "Level 'Ch5_N': night star 'Star_T' trigger has unknown key 'zone'")]
        [TestCase(@"""z"": 0.791 } }", @"""z"": 0.791 }, ""dir"": 1 }", "Level 'Ch5_N': sun night has unknown key 'dir'")]
        [TestCase(@"""z"": 0.791 } }", @"""z"": 0.791, ""w"": 1 } }", "Level 'Ch5_N': sun night 'direction' has unknown key 'w'")]
        [TestCase(@"""nightDoors"": [""H_1""] }", @"""nightDoors"": [""H_1""], ""room"": ""X"" }", "Level 'Ch5_N': timeSwitch has unknown key 'room'")]
        [TestCase(@"""nightDoors"": [""H_1""] }", @"""nightDoors"": [""H_1""], ""nightDoors"": [] }", "Level 'Ch5_N': timeSwitch has duplicate key 'nightDoors'")]
        [TestCase(@"""z"": -12 }, ""size""", @"""z"": -12 }, ""ending"": true, ""size""", "Level 'Ch5_N': nightGoal has unknown key 'ending'")]
        [TestCase(@"""nightDoors"": [""H_1""] }", @"""nightDoors"": [""H_1""], ""requires"": { ""latchd"": [""Sensor_H""] } }", "Level 'Ch5_N': timeSwitch requires has unknown key 'latchd'")]
        [TestCase(@"""nightDoors"": [""H_1""] }", @"""nightDoors"": [""H_1""], ""requires"": { ""latched"": [] } }", "Level 'Ch5_N': timeSwitch.requires.latched must list at least one latch source.")]
        [TestCase(@"""nightDoors"": [""H_1""] }", @"""nightDoors"": [""H_1""], ""requires"": { } }", "Level 'Ch5_N': timeSwitch.requires.latched must list at least one latch source.")]
        [TestCase(@"""nightDoors"": [""H_1""] }", @"""nightDoors"": [""H_1""], ""requires"": null }", "Level 'Ch5_N': timeSwitch.requires.latched must list at least one latch source.")]
        [TestCase(@"""requires"": { ""nightStars"": [""Star_T""] }", @"""requires"": { ""stars"": [""Star_T""] }", "Level 'Ch5_N': figure 'F_2' requires has unknown key 'stars'")]
        public void UnknownOrDuplicateNightKeys_NameTheLevel(string find, string replace, string message)
        {
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(With(find, replace)));
            StringAssert.Contains(message, e.Message);
        }
    }
}
