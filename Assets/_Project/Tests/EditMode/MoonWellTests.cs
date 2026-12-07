using System;
using NullSpace.Core;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Chapter 5 zone D night "moon in the mirror" (Zone_D_Night_MoonRelay_v0.1.md scheme B) on the real level JSON:
    /// the grate rule and the fed mirror's light, cross-checked against <c>check_ch5.grate_lit</c> /
    /// <c>check_ch5.light_at(..., well_lit=True)</c>, and the validation messages (same as <c>_validate_wells</c>).
    /// </summary>
    public class MoonWellTests
    {
        const string LevelPath = "Assets/_Project/Data/Levels/Level_C5_Monument.json";

        static string Json() => AssetDatabase.LoadAssetAtPath<TextAsset>(LevelPath).text;

        static LevelLayout Level() => LevelLayout.FromJson(Json());

        static MirrorLayout Mirror(LevelLayout level, string id) => level.mirrors.Find(m => m.id == id);

        [TestCase(-114f, true)]
        [TestCase(57f, true)]
        [TestCase(50f, false)]      // the obelisk's shadow covers the grate
        [TestCase(-156.75f, false)] // M_H catches no moon
        [TestCase(3.75f, false)]
        public void Grate_MatchesPython(float yaw, bool lit)
        {
            LevelLayout level = Level();
            MoonWellLayout well = level.moonWells.Find(w => w.id == "Well_HD");
            Assert.IsNotNull(well);
            Assert.AreEqual(lit, level.WellLit(well, yaw, TimeOfDay.Night), $"M_H {yaw}");
            Assert.IsFalse(level.WellLit(well, yaw, TimeOfDay.Day), "the well is night-only");
        }

        [Test]
        public void FedMirror_HasLightOnlyWhileTheWellIsLit()
        {
            LevelLayout level = Level();
            MirrorLayout md = Mirror(level, "M_D");
            Assert.AreEqual("Well_HD", level.WellFeeding("M_D")?.id);
            Assert.IsNull(level.WellFeeding("M_H"));
            for (float yaw = 130f; yaw <= 230f; yaw += 0.25f)
                Assert.IsFalse(level.TryLightAt(md, yaw, TimeOfDay.Night, out _), $"dark well, M_D {yaw}");
            Assert.IsTrue(level.TryLightAt(md, 213.75f, TimeOfDay.Night, true, out Vector3 light));
            AssertClose(new Vector3(0.00166539f, -0.28755302f, -0.95776327f), light);
            Assert.IsTrue(level.TryLightAt(md, 177.5f, TimeOfDay.Night, true, out light));
            AssertClose(new Vector3(0.48622325f, -0.58614739f, -0.6480881f), light);
            Assert.IsFalse(level.TryLightAt(md, 230f, TimeOfDay.Night, true, out _));
            // the day is untouched by the well
            Assert.IsTrue(level.TryLightAt(md, 177.5f, TimeOfDay.Day, false, out Vector3 day));
            Assert.AreEqual(level.LightAt(md, 177.5f), day);
            AssertClose(level.moonWells[0].direction.normalized, level.IncomingLight(md, TimeOfDay.Night));
        }

        [Test]
        public void UpperMirror_StillUsesTheMoon()
        {
            LevelLayout level = Level();
            Assert.IsTrue(level.TryLightAt(Mirror(level, "M_H"), -114f, TimeOfDay.Night, out Vector3 light));
            AssertClose(new Vector3(-0.64771769f, -0.28640634f, 0.70599802f), light);
        }

        // ---------------------------------------------------------------- validation (check_ch5._validate_wells)

        static string Broken(string from, string to)
        {
            string json = Json();
            Assert.AreEqual(1, Count(json, from), from);
            var e = Assert.Throws<FormatException>(() => LevelLayout.FromJson(json.Replace(from, to)));
            StringAssert.Contains("Level 'Level_C5_Monument'", e.Message);
            return e.Message;
        }

        static int Count(string s, string part)
        {
            int n = 0;
            for (int i = s.IndexOf(part, StringComparison.Ordinal); i >= 0; i = s.IndexOf(part, i + part.Length, StringComparison.Ordinal)) n++;
            return n;
        }

        [Test]
        public void Validation_Time() =>
            StringAssert.Contains("time must be 'night'", Broken("\"id\": \"Well_HD\",\n      \"time\": \"night\"", "\"id\": \"Well_HD\",\n      \"time\": \"day\""));

        [Test]
        public void Validation_UnknownFedMirror() =>
            StringAssert.Contains("feeds unknown mirror 'Nope'", Broken("\"feeds\": \"M_D\"", "\"feeds\": \"Nope\""));

        [Test]
        public void Validation_FedInCatchRoom() =>
            StringAssert.Contains("is in the catch mirror's room", Broken("\"feeds\": \"M_D\"", "\"feeds\": \"M_H\""));

        [Test]
        public void Validation_Size() =>
            StringAssert.Contains("must be in [0.6, 2.2]", Broken("\"size\": 1.0,\n        \"planeY\"", "\"size\": 3.0,\n        \"planeY\""));

        static void AssertClose(Vector3 want, Vector3 got)
        {
            Assert.That(Vector3.Distance(want, got), Is.LessThan(1e-4f), $"want {want:F6} got {got:F6}");
        }
    }
}
