using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class LevelMoodsTests
    {
        const string TestLevel = "Level_04_Gravity";
        const string BaselinePath = "Assets/_Project/ScriptableObjects/SO_LevelStyle_Art_v2.asset";
        static readonly string[] ExpectedIds =
        {
            "Level_02_Rotation", "Level_03_Connection", "Level_04_Gravity",
            "Level_05_Recursion", "Level_06_Outside",
            "Level_C1M_02_ShedHall", // 2026-12-04: the yard of #1 + #18 is daylight outdoors
        };

        static readonly FieldInfo[] StyleFields = typeof(LevelStyleSettings)
            .GetFields(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly);

        LevelStyleSettings m_Baseline;
        Dictionary<string, object> m_Original;
        readonly List<LevelStyleSettings> m_Copies = new List<LevelStyleSettings>();

        [SetUp]
        public void SetUp()
        {
            m_Baseline = ScriptableObject.CreateInstance<LevelStyleSettings>();
            m_Baseline.name = "LevelMoodsTests_Baseline";
            m_Baseline.warmMid = 0.2f;
            m_Baseline.warmHigh = 0.1f;
            m_Baseline.ambientUp = 0.25f;
            m_Baseline.wallWarmMid = 0.12f;
            m_Baseline.wallWarmShade = 0.08f;
            m_Baseline.ceilingWarmShade = 0.06f;
            m_Baseline.floorWarmShade = 0.04f;
            m_Baseline.floorWarmHigh = 0.15f;
            m_Baseline.floorAmbient = 0.2f;
            m_Baseline.architecture = true;
            m_Baseline.vista = true;
            m_Baseline.largeSkylights = true;
            m_Baseline.vignette = 0.27f;
            m_Original = Snapshot(m_Baseline);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (LevelStyleSettings copy in m_Copies)
                if (copy != null && copy != m_Baseline) UnityEngine.Object.DestroyImmediate(copy);
            m_Copies.Clear();
            if (m_Baseline != null) UnityEngine.Object.DestroyImmediate(m_Baseline);
        }

        static Dictionary<string, object> Snapshot(LevelStyleSettings settings) =>
            StyleFields.ToDictionary(field => field.Name, field => field.GetValue(settings));

        static Dictionary<string, LevelMood> ShippedTable() => LevelMoods.Parse(File.ReadAllText(LevelMoods.DefaultPath));

        static string Entry(string fields) => "{\"levels\":[{\"levelId\":\"" + TestLevel + "\"" +
            (string.IsNullOrEmpty(fields) ? "" : "," + fields) + "}]}";

        static string Pair(string key, float value) => "\"" + key + "\":" + value.ToString("R", CultureInfo.InvariantCulture);

        static float? Value(LevelMood mood, string key)
        {
            string fieldName = char.ToUpperInvariant(key[0]) + key.Substring(1);
            FieldInfo field = typeof(LevelMood).GetField(fieldName);
            Assert.IsNotNull(field, "LevelMood field for " + key);
            return (float?)field.GetValue(mood);
        }

        static void AssertInvalidField(string json, string key)
        {
            FormatException error = Assert.Throws<FormatException>(() => LevelMoods.Parse(json));
            StringAssert.Contains(TestLevel, error.Message);
            StringAssert.Contains(key, error.Message);
        }

        static IEnumerable<TestCaseData> RangeCases()
        {
            yield return new TestCaseData("sunElevation", 5f, 85f);
            yield return new TestCaseData("sunAzimuthFromEast", -180f, 360f);
            yield return new TestCaseData("sunIntensity", 0f, 12f);
            yield return new TestCaseData("warmMid", 0f, 0.6f);
            yield return new TestCaseData("warmHigh", 0f, 0.6f);
            yield return new TestCaseData("roomLampIntensity", 0f, 60f);
            yield return new TestCaseData("skylightIntensity", 0f, 40f);
            yield return new TestCaseData("vistaDensity", 0.3f, 1.2f);
            yield return new TestCaseData("skylightScale", 0.8f, 1.5f);
            yield return new TestCaseData("outlineWidth", 0.5f, 4f);
            yield return new TestCaseData("ambientUp", 0f, 1f);
            yield return new TestCaseData("filmSee", 0f, 1f);
        }

        // Adjacent IEEE-754 single, including the negative subnormal immediately below zero.
        static float AdjacentFloat(float value, bool up)
        {
            if (value == 0f) return up ? float.Epsilon : -float.Epsilon;
            int bits = BitConverter.ToInt32(BitConverter.GetBytes(value), 0);
            bits += (value > 0f) == up ? 1 : -1;
            return BitConverter.ToSingle(BitConverter.GetBytes(bits), 0);
        }

        [Test]
        public void ShippedTable_ContainsExactly02Through06_AndLoadMatchesParse()
        {
            Assert.IsTrue(File.Exists(LevelMoods.DefaultPath), "Missing shipped visual mood table");
            Dictionary<string, LevelMood> parsed = ShippedTable();
            Dictionary<string, LevelMood> loaded = LevelMoods.Load();
            Assert.AreEqual(ExpectedIds.Length, parsed.Count);
            CollectionAssert.AreEquivalent(ExpectedIds, parsed.Keys);
            CollectionAssert.AreEquivalent(parsed.Keys, loaded.Keys);
            foreach (string id in ExpectedIds)
            {
                Assert.AreEqual(id, parsed[id].LevelId);
                Assert.AreEqual(id, loaded[id].LevelId);
                foreach (string key in LevelMoods.Ranges.Keys)
                    Assert.AreEqual(Value(parsed[id], key), Value(loaded[id], key), id + "." + key);
            }
            Assert.IsFalse(parsed.ContainsKey("Level_01_Entry"), "01 keeps the v2 baseline");
        }

        [Test]
        public void ShippedTable_OnlyUsesSequenceLevels_AndExcludesPrototypeAndSandbox()
        {
            foreach (var entry in ShippedTable())
            {
                Assert.IsTrue(LevelSequence.Contains(entry.Key), entry.Key);
                StringAssert.DoesNotContain("prototype", entry.Key.ToLowerInvariant());
                StringAssert.DoesNotContain("sandbox", entry.Key.ToLowerInvariant());
            }
        }

        [Test]
        public void ShippedTable_AllPresentValuesAreWithinRanges()
        {
            foreach (LevelMood mood in ShippedTable().Values)
                foreach (var range in LevelMoods.Ranges)
                {
                    float? value = Value(mood, range.Key);
                    if (value.HasValue)
                        Assert.That(value.Value, Is.InRange(range.Value.x, range.Value.y), mood.LevelId + "." + range.Key);
                }
        }

        [Test]
        public void Ranges_ContainsExactlyTheContractKeys()
        {
            CollectionAssert.AreEquivalent(RangeCases().Select(test => (string)test.Arguments[0]), LevelMoods.Ranges.Keys);
        }

        [TestCaseSource(nameof(RangeCases))]
        public void Parse_InclusiveEndpoints_AcceptBothAndExposeContractRange(string key, float min, float max)
        {
            Assert.AreEqual(new Vector2(min, max), LevelMoods.Ranges[key], key);
            foreach (float endpoint in new[] { min, max })
            {
                LevelMood mood = LevelMoods.Parse(Entry(Pair(key, endpoint)))[TestLevel];
                Assert.AreEqual(endpoint, Value(mood, key), key + " endpoint must be preserved exactly");
            }
        }

        [TestCaseSource(nameof(RangeCases))]
        public void Parse_OneSinglePrecisionUlpOutsideEitherEndpoint_ReportsLevelAndKey(string key, float min, float max)
        {
            float below = AdjacentFloat(min, false);
            float above = AdjacentFloat(max, true);
            Assert.Less(below, min);
            Assert.Greater(above, max);
            AssertInvalidField(Entry(Pair(key, below)), key);
            AssertInvalidField(Entry(Pair(key, above)), key);
        }

        [Test]
        public void Parse_UnknownEntryKey_ReportsActualLevelEvenWhenIdComesLast()
        {
            AssertInvalidField("{\"levels\":[{\"levelId\":\"Level_02_Rotation\"}," +
                "{\"sunIntensitty\":3,\"levelId\":\"" + TestLevel + "\"}]}", "sunIntensitty");
        }

        [Test]
        public void Parse_UnknownTopLevelKey_ReportsKey()
        {
            FormatException error = Assert.Throws<FormatException>(() => LevelMoods.Parse("{\"levels\":[],\"weather\":1}"));
            StringAssert.Contains("weather", error.Message);
        }

        [TestCase("\"3\"")]
        [TestCase("\"dim\"")]
        [TestCase("true")]
        [TestCase("null")]
        [TestCase("{}")]
        [TestCase("[]")]
        public void Parse_NonNumber_ReportsLevelAndKey(string value)
        {
            AssertInvalidField(Entry("\"sunIntensity\":" + value), "sunIntensity");
        }

        [TestCase("{}")]
        [TestCase("{\"levelId\":\"\"}")]
        [TestCase("{\"levelId\":\"  \"}")]
        [TestCase("{\"levelId\":null}")]
        [TestCase("{\"levelId\":4}")]
        public void Parse_MissingOrUnusableLevelId_ReportsEntryPositionAndKey(string entry)
        {
            // No usable id exists; the array position identifies the offending entry.
            FormatException error = Assert.Throws<FormatException>(() => LevelMoods.Parse(
                "{\"levels\":[{\"levelId\":\"Level_02_Rotation\"}," + entry + "]}"));
            StringAssert.Contains("levelId", error.Message);
            StringAssert.Contains("levels[1]", error.Message);
        }

        [Test]
        public void Parse_DuplicateLevelIdAcrossEntries_ReportsLevelAndKey()
        {
            string entry = "{\"levelId\":\"" + TestLevel + "\"}";
            AssertInvalidField("{\"levels\":[" + entry + "," + entry + "]}", "levelId");
        }

        [TestCase(null, "unexpected end")]
        [TestCase("", "unexpected end")]
        [TestCase("{\"levels\":[", "unexpected end")]
        [TestCase("{\"levels\":[{\"levelId\":\"unterminated", "unterminated string")]
        [TestCase("{\"levels\":[]} trailing", "trailing characters")]
        [TestCase("{\"levels\":[],}", "expected a key")]
        public void Parse_MalformedJson_ReportsReadableReason(string json, string reason)
        {
            FormatException error = Assert.Throws<FormatException>(() => LevelMoods.Parse(json));
            StringAssert.Contains("JSON", error.Message);
            StringAssert.Contains(reason, error.Message);
        }

        [Test]
        public void Load_InvalidFile_PropagatesFormatExceptionWithPathLevelAndKey()
        {
            // Never replace the shipped table, including during test execution.
            string path = Path.Combine(Application.dataPath, "_Project/Tests", "LevelMoods_" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                File.WriteAllText(path, Entry("\"sunIntensity\":13"));
                FormatException error = Assert.Throws<FormatException>(() => LevelMoods.Load(path));
                StringAssert.Contains(path, error.Message);
                StringAssert.Contains(TestLevel, error.Message);
                StringAssert.Contains("sunIntensity", error.Message);
            }
            finally { File.Delete(path); }
        }

        LevelStyleSettings Apply(LevelMood mood, LevelStyleSettings baseline)
        {
            LevelStyleSettings copy = mood.Apply(baseline);
            Assert.AreNotSame(baseline, copy, "Apply must return an independent settings instance");
            m_Copies.Add(copy);
            return copy;
        }

        void AssertAppliedFields(LevelMood mood, Dictionary<string, float> overrides)
        {
            string originalName = m_Baseline.name;
            LevelStyleSettings copy = Apply(mood, m_Baseline);
            foreach (FieldInfo field in StyleFields)
            {
                Assert.AreEqual(m_Original[field.Name], field.GetValue(m_Baseline), "input changed: " + field.Name);
                object expected = overrides.TryGetValue(field.Name, out float value) ? (object)value : m_Original[field.Name];
                if (overrides.ContainsKey(field.Name))
                    Assert.That((float)field.GetValue(copy), Is.EqualTo((float)expected).Within(1e-6f), field.Name);
                else
                    Assert.AreEqual(expected, field.GetValue(copy), "unlisted field: " + field.Name);
            }
            Assert.AreEqual(originalName, m_Baseline.name);
            copy.vignette = 0.91f;
            Assert.AreEqual(m_Original["vignette"], m_Baseline.vignette, "later edits to the copy must remain isolated");
        }

        [Test]
        public void Apply_EmptyMood_ReturnsUnchangedIndependentCopy()
        {
            LevelMood mood = LevelMoods.Parse(Entry(""))[TestLevel];
            foreach (string key in LevelMoods.Ranges.Keys) Assert.IsNull(Value(mood, key), key);
            AssertAppliedFields(mood, new Dictionary<string, float>());
        }

        [Test]
        public void Apply_DirectOverrides_PreserveAllOtherFieldsAndOriginal()
        {
            LevelMood mood = LevelMoods.Parse(Entry("\"sunElevation\":63,\"sunAzimuthFromEast\":-25," +
                "\"sunIntensity\":3.25,\"roomLampIntensity\":31,\"skylightIntensity\":19,\"outlineWidth\":2.75"))[TestLevel];
            AssertAppliedFields(mood, new Dictionary<string, float>
            {
                { "sunElevation", 63f }, { "sunAzimuthFromEast", -25f }, { "sunIntensity", 3.25f },
                { "roomLampIntensity", 31f }, { "skylightIntensity", 19f }, { "outlineWidth", 2.75f }
            });
        }

        [TestCase("warmMid")]
        [TestCase("warmHigh")]
        [TestCase("ambientUp")]
        public void Apply_WarmthAndAmbient_ScaleOnlyMatchingMaterialOverridesAndPreserveOriginal(string key)
        {
            Dictionary<string, float> expected;
            float value;
            switch (key)
            {
                case "warmMid":
                    value = 0.3f; // 1.5 times the baseline; all four mid/shade overrides follow.
                    expected = new Dictionary<string, float>
                    {
                        { "warmMid", 0.3f }, { "wallWarmMid", 0.18f }, { "wallWarmShade", 0.12f },
                        { "ceilingWarmShade", 0.09f }, { "floorWarmShade", 0.06f }
                    };
                    break;
                case "warmHigh":
                    value = 0.2f;
                    expected = new Dictionary<string, float> { { "warmHigh", 0.2f }, { "floorWarmHigh", 0.3f } };
                    break;
                default:
                    value = 0.5f;
                    expected = new Dictionary<string, float> { { "ambientUp", 0.5f }, { "floorAmbient", 0.4f } };
                    break;
            }
            AssertAppliedFields(LevelMoods.Parse(Entry(Pair(key, value)))[TestLevel], expected);
        }

        [Test]
        public void ShippedMoods_PreserveEmotionalOrderingAfterApplyingV2Baseline()
        {
            LevelStyleSettings baseline = AssetDatabase.LoadAssetAtPath<LevelStyleSettings>(BaselinePath);
            Assert.IsNotNull(baseline, "Ordering includes omitted fields and 01's actual v2 baseline");
            Dictionary<string, object> before = Snapshot(baseline);
            Dictionary<string, LevelStyleSettings> effective = ShippedTable()
                .ToDictionary(entry => entry.Key, entry => Apply(entry.Value, baseline));
            effective.Add("Level_01_Entry", baseline);
            foreach (string id in new[] { "Level_02_Rotation", "Level_03_Connection", "Level_05_Recursion", "Level_06_Outside" })
                Assert.Less(effective[TestLevel].sunIntensity, effective[id].sunIntensity, "04 dimmer sun than " + id);
            foreach (string id in effective.Keys.Where(id => id != "Level_06_Outside"))
            {
                Assert.Greater(effective["Level_06_Outside"].warmMid, effective[id].warmMid, "06 warmMid > " + id);
                Assert.Greater(effective["Level_06_Outside"].warmHigh, effective[id].warmHigh, "06 warmHigh > " + id);
            }
            Assert.Greater(effective["Level_05_Recursion"].outlineWidth, baseline.outlineWidth, "05 stronger outline than baseline");
            Assert.IsTrue(ShippedTable()[TestLevel].VistaDensity.HasValue, "04 must explicitly limit vista density");
            Assert.LessOrEqual(ShippedTable()[TestLevel].VistaDensity.Value, 0.7f);
            foreach (FieldInfo field in StyleFields)
                Assert.AreEqual(before[field.Name], field.GetValue(baseline), "v2 asset changed: " + field.Name);
        }
    }
}
