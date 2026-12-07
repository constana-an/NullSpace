using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using NullSpace.Audio;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class LevelAudioMoodTests
    {
        const string TestLevel = "Level_04_Gravity";
        // 2026-12-02: every chapter 1–3 level (chamber scores) plus the chapter 4 / 5 single levels.
        static readonly string[] ExpectedIds = NullSpace.Core.Chapters.ById("ch1").Levels
            .Concat(new[] { "Level_C2_T1_Parcel", "Level_C2_T2_Chute", "Level_C2_T3_Handoff", "Level_C2_A1_BoxOnly", "Level_C2_A2_TwoSizes",
                "Level_C2_B1_Dump", "Level_C2_C1_Conveyor", "Level_C2_C2_DoubleBack", "Level_C2_F1_Tipping",
                "Level_C2_F2_SortingOffice", "Level_C1_B2_TheRelay" }) // left the table 2026-12-02; files and moods stay
            .Concat(NullSpace.Core.Chapters.ById("ch3").Levels)
            .Concat(new[] { "Level_C4_School", "Level_C5_Monument", "Level_C6_SnowInn" }).ToArray();

        static Dictionary<string, LevelAudioMood> ShippedTable() => LevelAudioMoods.Parse(
            File.ReadAllText(Path.Combine(Application.dataPath, "_Project/Resources/LevelAudioMoods.json")));

        static string Entry(string fields) => "{\"levels\":[{\"levelId\":\"" + TestLevel + "\"," + fields + "}]}";

        static void AssertInvalidField(string json, string key)
        {
            FormatException error = Assert.Throws<FormatException>(() => LevelAudioMoods.Parse(json));
            StringAssert.Contains(TestLevel, error.Message, "diagnostic identifies the offending level");
            StringAssert.Contains(key, error.Message, "diagnostic identifies the offending key");
        }

        [Test]
        public void ShippedTable_ContainsExpectedLevelIds_AndMatchesResourceLookup()
        {
            Dictionary<string, LevelAudioMood> table = ShippedTable();
            Assert.AreEqual(ExpectedIds.Length, table.Count);
            CollectionAssert.AreEquivalent(ExpectedIds, table.Keys);
            CollectionAssert.AreEquivalent(ExpectedIds, LevelAudioMoods.LevelIds);
            foreach (string id in ExpectedIds)
            {
                Assert.AreEqual(id, table[id].LevelId);
                Assert.AreEqual(table[id], LevelAudioMoods.For(id), id + " resource lookup");
            }
        }

        [Test]
        public void Parse_OmittedFields_UseDefaultConstants()
        {
            LevelAudioMood mood = LevelAudioMoods.Parse("{\"levels\":[{\"levelId\":\"" + TestLevel + "\"}]}")[TestLevel];
            Assert.AreEqual(TestLevel, mood.LevelId);
            Assert.AreEqual(LevelAudioMoods.DefaultDroneGain, mood.DroneGain);
            Assert.AreEqual(LevelAudioMoods.DefaultDroneHz, mood.DroneHz);
            Assert.AreEqual(LevelAudioMoods.DefaultWindGain, mood.WindGain);
            Assert.AreEqual(LevelAudioMoods.DefaultWindCutoffHz, mood.WindCutoffHz);
            Assert.AreEqual(LevelAudioMoods.DefaultFadeInSeconds, mood.FadeInSeconds);
        }

        [TestCase("droneHz", "39")]
        [TestCase("droneHz", "71")]
        [TestCase("windCutoffHz", "399")]
        [TestCase("windCutoffHz", "2401")]
        [TestCase("fadeInSeconds", "0.5")]
        [TestCase("droneGain", "-0.1")]
        [TestCase("droneGain", "1.1")]
        [TestCase("windGain", "-0.1")]
        [TestCase("windGain", "1.1")]
        public void Parse_OutOfRangeValue_ReportsLevelAndKey(string key, string value)
        {
            AssertInvalidField(Entry("\"" + key + "\":" + value), key);
        }

        [TestCase("droneGain", "\"quiet\"")]
        [TestCase("droneHz", "\"52\"")]
        [TestCase("windGain", "\"0.22\"")]
        [TestCase("windCutoffHz", "\"420\"")]
        [TestCase("fadeInSeconds", "\"2.5\"")]
        [TestCase("droneGain", "true")]
        [TestCase("droneHz", "null")]
        public void Parse_NonNumericValue_ReportsLevelAndKey(string key, string value)
        {
            AssertInvalidField(Entry("\"" + key + "\":" + value), key);
        }

        [Test]
        public void Parse_UnknownKey_ReportsItsLevelAndKey()
        {
            // A different preceding level must not be reported as the owner of the bad field.
            AssertInvalidField("{\"levels\":[{\"levelId\":\"Level_01_Entry\"}," +
                "{\"droneHzz\":52,\"levelId\":\"" + TestLevel + "\"}]}", "droneHzz");
        }

        [TestCase("droneGain", "0.5")]
        [TestCase("droneHz", "52")]
        [TestCase("windGain", "0.22")]
        [TestCase("windCutoffHz", "420")]
        [TestCase("fadeInSeconds", "2.5")]
        public void Parse_DuplicateField_ReportsLevelAndKey(string key, string value)
        {
            string pair = "\"" + key + "\":" + value;
            AssertInvalidField(Entry(pair + "," + pair), key);
        }

        [Test]
        public void Parse_DuplicateLevelIdKeyInOneEntry_ReportsLevelAndKey()
        {
            AssertInvalidField(Entry("\"levelId\":\"" + TestLevel + "\""), "levelId");
        }

        [Test]
        public void Parse_DuplicateLevelIdAcrossEntries_ReportsLevelAndKey()
        {
            string entry = "{\"levelId\":\"" + TestLevel + "\"}";
            AssertInvalidField("{\"levels\":[" + entry + "," + entry + "]}", "levelId");
        }

        [TestCase("{}")]
        [TestCase("{\"levelId\":\"\"}")]
        [TestCase("{\"levelId\":null}")]
        [TestCase("{\"levelId\":4}")]
        public void Parse_MissingEmptyOrNonStringLevelId_ReportsLevelIdKey(string entry)
        {
            // There is no usable level id to quote in these diagnostics.
            FormatException error = Assert.Throws<FormatException>(() => LevelAudioMoods.Parse("{\"levels\":[" + entry + "]}"));
            StringAssert.Contains("levelId", error.Message);
        }

        [TestCase("{}")]
        [TestCase("{\"levels\":null}")]
        [TestCase("{\"levels\":{}}")]
        public void Parse_MissingLevelsArray_ReportsLevelsKey(string json)
        {
            FormatException error = Assert.Throws<FormatException>(() => LevelAudioMoods.Parse(json));
            StringAssert.Contains("levels", error.Message);
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" \n\t")]
        public void Parse_EmptyJson_ThrowsFormatException(string json)
        {
            Assert.Throws<FormatException>(() => LevelAudioMoods.Parse(json));
        }

        [TestCase(0f, 40f, 400f)]
        [TestCase(1f, 70f, 2400f)]
        public void Parse_InclusiveRangeEndpoints_AreAccepted(float gain, float droneHz, float cutoffHz)
        {
            string fields = FormattableString.Invariant($"\"droneGain\":{gain},\"windGain\":{gain},\"droneHz\":{droneHz},\"windCutoffHz\":{cutoffHz},\"fadeInSeconds\":1");
            LevelAudioMood mood = LevelAudioMoods.Parse(Entry(fields))[TestLevel];
            Assert.AreEqual(gain, mood.DroneGain);
            Assert.AreEqual(gain, mood.WindGain);
            Assert.AreEqual(droneHz, mood.DroneHz);
            Assert.AreEqual(cutoffHz, mood.WindCutoffHz);
            Assert.AreEqual(LevelAudioMoods.MinFadeInSeconds, mood.FadeInSeconds);
        }

        [TestCase(null)]
        [TestCase("Prototype_01")]
        public void For_UnlistedOrNullLevel_ReturnsBaseline(string id)
        {
            LevelAudioMood mood = LevelAudioMoods.For(id);
            Assert.AreEqual(LevelAudioMood.Baseline, mood);
            Assert.IsNull(mood.LevelId);
        }

        [Test]
        public void ShippedMoods_AllValuesAreWithinContractRanges()
        {
            foreach (LevelAudioMood mood in ShippedTable().Values)
            {
                Assert.That(mood.DroneGain, Is.InRange(0f, 1f), mood.LevelId + ".droneGain");
                Assert.That(mood.DroneHz, Is.InRange(LevelAudioMoods.MinDroneHz, LevelAudioMoods.MaxDroneHz), mood.LevelId + ".droneHz");
                Assert.That(mood.WindGain, Is.InRange(0f, 1f), mood.LevelId + ".windGain");
                Assert.That(mood.WindCutoffHz, Is.InRange(LevelAudioMoods.MinWindCutoffHz, LevelAudioMoods.MaxWindCutoffHz), mood.LevelId + ".windCutoffHz");
                Assert.GreaterOrEqual(mood.FadeInSeconds, LevelAudioMoods.MinFadeInSeconds, mood.LevelId + ".fadeInSeconds");
            }
        }

        [Test]
        public void ShippedMoods_KeepGravityRecursionAndOutsideEmotionalOrdering()
        {
            Dictionary<string, LevelAudioMood> moods = ShippedTable();
            Assert.Less(moods["Level_04_Gravity"].DroneHz, LevelAudioMoods.DefaultDroneHz, "04 lower drone");
            Assert.Less(moods["Level_05_Recursion"].DroneHz, LevelAudioMoods.DefaultDroneHz, "05 lower drone");
            Assert.Greater(moods["Level_05_Recursion"].WindGain, LevelAudioMoods.DefaultWindGain, "05 stronger wind");
            Assert.Less(moods["Level_06_Outside"].DroneGain, LevelAudioMoods.DefaultDroneGain, "06 weaker drone");
            Assert.Greater(moods["Level_06_Outside"].WindGain, LevelAudioMoods.DefaultWindGain, "06 stronger wind");
            Assert.AreEqual(44f, moods["Level_C5_Monument"].DroneHz, 0.01f, "C5 deep Monument drone");
            Assert.AreEqual(480f, moods["Level_C5_Monument"].WindCutoffHz, 0.01f, "C5 Monument wind cutoff");
        }
    }
}
