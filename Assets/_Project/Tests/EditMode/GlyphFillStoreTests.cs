using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Action = NullSpace.EditorTools.GlyphFillStore.Action;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// The stored wall light of chapter 5's marks: used only with the current key; without a graphics device anything
    /// else is an error that names the mark. The generated scene's table equals the file, whichever way it was made
    /// (two real generations, with and without <c>-nographics</c>, are compared by <c>Tools/compare_glyph_fills.py</c>).
    /// </summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class GlyphFillStoreTests
    {
        static GlyphFillStore.Record Record(string glyph = "Mark", string key = "k1", string level = "L") => new GlyphFillStore.Record
        {
            level = level, glyph = glyph, room = "Room_A", hash = "h1", key = key, day = "1 2 3", night = "0.1 0.2 0.3",
        };

        static Action Decide(GlyphFillStore.Record stored, string hash, string key, bool graphics, out string problem, bool remeasure = false) =>
            GlyphFillStore.Decide(stored, "L", "Mark", hash, key, graphics, remeasure, out problem);

        [Test]
        public void CurrentKey_IsRead_WithAndWithoutGraphics()
        {
            foreach (bool graphics in new[] { true, false })
            {
                Assert.AreEqual(Action.Read, Decide(Record(), "h1", "k1", graphics, out string problem));
                Assert.IsNull(problem);
            }
        }

        [Test]
        public void StaleOrMissing_IsMeasured_OrFailsNamingTheMark()
        {
            Assert.AreEqual(Action.Measure, Decide(Record(), "h2", "k2", true, out _));
            Assert.AreEqual(Action.Measure, Decide(null, "h1", "k1", true, out _));

            Assert.AreEqual(Action.Fail, Decide(Record(), "h2", "k2", false, out string room));
            StringAssert.Contains("L Mark", room);
            StringAssert.Contains("h1 -> h2", room);
            Assert.AreEqual(Action.Fail, Decide(Record(), "h1", "k2", false, out string inputs));
            StringAssert.Contains("L Mark", inputs);
            StringAssert.Contains("out of date", inputs);
            Assert.AreEqual(Action.Fail, Decide(null, "h1", "k1", false, out string missing));
            StringAssert.Contains("L Mark", missing);
            StringAssert.Contains("no stored", missing);
        }

        [Test]
        public void Remeasure_IgnoresACurrentRecord_AndNeedsGraphics()
        {
            Assert.AreEqual(Action.Measure, Decide(Record(), "h1", "k1", true, out _, remeasure: true));
            Assert.AreEqual(Action.Fail, Decide(Record(), "h1", "k1", false, out string problem, remeasure: true));
            StringAssert.Contains("L Mark", problem);
        }

        [Test]
        public void Values_ReadBackExactly()
        {
            foreach (Color c in new[] { new Color(0.1f, 1f / 3f, 1.2345678f), new Color(1e-5f, 49.99999f, 0f), new Color(0.07000001f, 16777216f, 0.9f) })
            {
                GlyphFillStore.Record r = Record();
                r.day = GlyphFillStore.Format(c);
                GlyphFillStore.Record back = GlyphFillStore.Parse(GlyphFillStore.ToJson(new List<GlyphFillStore.Record> { r }), "test").Single();
                Color d = GlyphFillStore.ParseColor(back, night: false);
                Assert.IsTrue(c.r.Equals(d.r) && c.g.Equals(d.g) && c.b.Equals(d.b), r.day);
            }
        }

        [Test]
        public void BadValueOrDuplicate_NamesTheMark()
        {
            GlyphFillStore.Record bad = Record();
            bad.night = "0.1 oops 0.3";
            StringAssert.Contains("L Mark", Assert.Throws<FormatException>(() => GlyphFillStore.ParseColor(bad, night: true)).Message);
            string twice = GlyphFillStore.ToJson(new List<GlyphFillStore.Record> { Record(), Record() });
            StringAssert.Contains("L Mark", Assert.Throws<FormatException>(() => GlyphFillStore.Parse(twice, "test")).Message);
        }

        [Test]
        public void Merge_ReplacesMeasured_DropsRemovedMarks_KeepsTheRest()
        {
            var old = new[] { Record("Kept"), Record("Gone"), Record("Again"), Record("Gone", level: "Other") };
            List<GlyphFillStore.Record> merged = GlyphFillStore.Merge(old, "L", new[] { "Kept", "Again", "New" },
                new[] { Record("Again", "k2"), Record("New") });
            CollectionAssert.AreEqual(new[] { "L/Again/k2", "L/Kept/k1", "L/New/k1", "Other/Gone/k1" },
                merged.Select(r => $"{r.level}/{r.glyph}/{r.key}"));
        }

        static void InTempFile(System.Action<string> test)
        {
            string folder = Path.Combine(Path.GetTempPath(), "GlyphFillStoreTests_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            try { test(Path.Combine(folder, "GlyphFills.json")); }
            finally { Directory.Delete(folder, true); }
        }

        static bool Finish(string path, bool remeasure, string[] glyphs, GlyphFillStore.Record[] measured, params string[] problems) =>
            GlyphFillStore.Finish(remeasure, GlyphFillStore.Load(path), "L", glyphs, measured, problems, path);

        [Test]
        public void AnOrdinaryGeneration_NeverWritesTheFile() => InTempFile(path =>
        {
            Assert.IsFalse(Finish(path, false, new[] { "Mark" }, new[] { Record() }));
            Assert.IsFalse(File.Exists(path), "no file: none is made");

            string old = GlyphFillStore.ToJson(new List<GlyphFillStore.Record> { Record(), Record("Gone") });
            File.WriteAllText(path, old);
            Assert.IsFalse(Finish(path, false, new[] { "Mark" }, new[] { Record("Mark", "k2") }));
            Assert.AreEqual(old, File.ReadAllText(path), "a stale or removed mark: left alone");
        });

        [Test]
        public void ARemeasure_WritesTheFile_AndLeavesNoTempFile() => InTempFile(path =>
        {
            Assert.IsTrue(Finish(path, true, new[] { "Mark" }, new[] { Record() }), "a new file");
            Assert.IsTrue(Finish(path, true, new[] { "Mark", "New" }, new[] { Record("Mark", "k2"), Record("New") }), "replaced");
            Assert.IsFalse(Finish(path, true, new[] { "Mark", "New" }, new[] { Record("Mark", "k2"), Record("New") }), "unchanged");
            CollectionAssert.AreEqual(new[] { "Mark/k2", "New/k1" }, GlyphFillStore.Load(path).Select(r => $"{r.glyph}/{r.key}"));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(Path.GetDirectoryName(path)));
        });

        [Test]
        public void ARemeasureThatMissesAMark_WritesNothing() => InTempFile(path =>
        {
            string[] glyphs = { "Mark", "Other" };
            GlyphFillStore.Record[] half = { Record("Mark", "k2") };
            StringAssert.Contains("Other", Assert.Throws<InvalidOperationException>(() => Finish(path, true, glyphs, half)).Message);
            Assert.IsFalse(File.Exists(path));

            string old = GlyphFillStore.ToJson(new List<GlyphFillStore.Record> { Record(), Record("Other") });
            File.WriteAllText(path, old);
            StringAssert.Contains("Other", Assert.Throws<InvalidOperationException>(() => Finish(path, true, glyphs, half)).Message);
            StringAssert.Contains("L Other: failed",
                Assert.Throws<InvalidOperationException>(() => Finish(path, true, glyphs, half, "L Other: failed")).Message);
            Assert.AreEqual(old, File.ReadAllText(path));
            CollectionAssert.AreEqual(new[] { path }, Directory.GetFiles(Path.GetDirectoryName(path)));
        });

        [Test]
        public void ShaderPackages_AreReadFromTheirOwnLockEntry()
        {
            string Lock(string version, string hash) => "{ \"dependencies\": {"
                + " \"other\": { \"version\": \"9\", \"dependencies\": { \"com.unity.render-pipelines.core\": \"1.0.0\" } },"
                + string.Join(",", GlyphFillStore.ShaderPackages.Select(p => $" \"{p}\": {{ \"version\": \"{version}\","
                    + " \"source\": \"git\", \"dependencies\": { \"x\": \"5\" }, \"hash\": \"" + hash + "\" }")) + " } }";
            string now = GlyphFillStore.PackageVersions(Lock("17.3.0", "abc"));
            foreach (string p in GlyphFillStore.ShaderPackages) StringAssert.Contains($"{p} 17.3.0 git abc", now);
            Assert.AreNotEqual(now, GlyphFillStore.PackageVersions(Lock("17.3.1", "abc")));
            Assert.AreNotEqual(now, GlyphFillStore.PackageVersions(Lock("17.3.0", "abd")));
            StringAssert.Contains(GlyphFillStore.ShaderPackages[0],
                Assert.Throws<FormatException>(() => GlyphFillStore.PackageVersions("{ \"dependencies\": {} }")).Message);
            Assert.DoesNotThrow(() => GlyphFillStore.PackageVersions(File.ReadAllText(GlyphFillStore.PackagesLock)), "the project's own file");
        }

        [Test]
        public void GeneratedTable_IsTheStoredFile()
        {
            const string level = "Level_C5_Monument";
            string path = $"{LevelSceneGenerator.ScenesFolder}/{level}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                Assert.IsTrue(File.Exists(GlyphFillStore.DataPath), GlyphFillStore.DataPath);
                List<GlyphFillStore.Record> stored = GlyphFillStore.Load();
                GlyphFillTable table = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<GlyphFillTable>(true)).Single();
                CollectionAssert.AreEquivalent(stored.Where(r => r.level == level).Select(r => r.glyph), table.Entries.Select(e => e.glyph));
                foreach (GlyphFillTable.Entry e in table.Entries)
                {
                    Assert.AreNotEqual(GlyphFillTable.Source.Fallback, e.source, e.glyph);
                    GlyphFillStore.Record r = GlyphFillStore.Find(stored, level, e.glyph);
                    Assert.AreEqual((r.room, r.hash, r.key), (e.roomId, e.hash, e.key),
                        $"{e.glyph}: out of date, run {GlyphFillStore.RemeasureCommand} and commit the file");
                    Assert.AreEqual(r.day, GlyphFillStore.Format(e.day), e.glyph);
                    Assert.AreEqual(r.night, GlyphFillStore.Format(e.night), e.glyph);
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }
    }
}
