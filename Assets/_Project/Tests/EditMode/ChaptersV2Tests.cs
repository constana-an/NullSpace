using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class ChaptersV2Tests
    {
        static readonly string[] Levels = { "t1", "t2", "t3", "b1", "b2", "c1", "a1", "finale" };
        static readonly string[] CopyKeys = { "chapter.ch1.title", "chapter.ch1.subtitle", "wing.title", "wing.subtitle" };
        string m_Path, m_PreviousPath;

        static string List(params string[] values) => "[" + string.Join(",", values.Select(v => "\"" + v + "\"")) + "]";
        static string Wing(string id, string letter, params string[] levels) =>
            "{\"id\":\"" + id + "\",\"letter\":\"" + letter + "\",\"titleKey\":\"wing.title\",\"subtitleKey\":\"wing.subtitle\",\"levels\":" + List(levels) + "}";
        static string Structure(int required = 2, string teaching = null, string wings = null, string finale = "finale") =>
            "{\"teaching\":" + (teaching ?? List("t1", "t2", "t3")) + ",\"wings\":[" +
            (wings ?? string.Join(",", Wing("w_b", "B", "b1", "b2"), Wing("w_c", "C", "c1"), Wing("w_a", "A", "a1"))) +
            "],\"wingsRequired\":" + required + ",\"finale\":\"" + finale + "\"}";
        static string Chapter(string structure, string levels = null, string id = "ch1") =>
            "{\"id\":\"" + id + "\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"style\":\"Art_v2\",\"levels\":" +
            (levels ?? List(Levels)) + (structure == null ? "" : ",\"structure\":" + structure) + "}";
        static string Table(params string[] chapters) => "{\"chapters\":[" + string.Join(",", chapters) + "]}";
        static void Install(int required = 2) => Chapters.OverrideForTests(Table(Chapter(Structure(required))));

        [SetUp]
        public void SetUp()
        {
            m_PreviousPath = GameProgress.FilePathOverride;
            m_Path = Path.Combine(Path.GetTempPath(), $"nullspace-chapters-v2-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Path;
            GameProgress.Reload();
            Install();
        }

        [TearDown]
        public void TearDown()
        {
            Chapters.OverrideForTests(null);
            GameProgress.FilePathOverride = m_PreviousPath;
            GameProgress.Reload();
            if (File.Exists(m_Path)) File.Delete(m_Path);
            if (File.Exists(m_Path + ".tmp")) File.Delete(m_Path + ".tmp");
        }

        static TestCaseData Invalid(string name, string structure, string context, string key, string levels = null) =>
            new TestCaseData(Table(Chapter(structure, levels)), context, key).SetName("ParseTable_" + name);

        static IEnumerable<TestCaseData> InvalidStructures()
        {
            yield return Invalid("FinaleOutsideLevels", Structure(finale: "absent"), "finale", "absent");
            yield return Invalid("FinaleInTeaching", Structure(teaching: List("t1", "t2", "t3", "finale")), "teaching", "finale");
            yield return Invalid("FinaleInWing", Structure(0, wings: Wing("w_b", "B", "b1", "b2", "finale")), "w_b", "finale");
            yield return Invalid("TeachingRepeated", Structure(teaching: List("t1", "t2", "t3", "t3")), "teaching", "t3");
            yield return Invalid("TeachingAlsoInWing", Structure(wings: Wing("w_b", "B", "t3")), "w_b", "t3");
            yield return Invalid("LevelInTwoWings", Structure(wings: Wing("w_b", "B", "b1", "b2") + "," + Wing("w_c", "C", "b2")), "w_c", "b2");
            yield return Invalid("LevelRepeatedInWing", Structure(wings: Wing("w_b", "B", "b1", "b1")), "w_b", "b1");
            yield return Invalid("DuplicateWingId", Structure(wings: Wing("w_b", "B", "b1", "b2") + "," + Wing("w_b", "C", "c1")), "w_b", "id");
            yield return Invalid("DuplicateLetter", Structure(wings: Wing("w_b", "B", "b1", "b2") + "," + Wing("w_c", "B", "c1")), "w_c", "letter");
            foreach (string empty in new[] { "", "  " })
            {
                yield return Invalid("EmptyWingId_" + empty.Length, Structure(wings: Wing(empty, "B", "b1")), "wing", "id");
                yield return Invalid("EmptyLetter_" + empty.Length, Structure(wings: Wing("w_b", empty, "b1")), "w_b", "letter");
            }
            yield return Invalid("MissingWingId", Structure(wings: Wing("w_b", "B", "b1").Replace("\"id\":\"w_b\",", "")), "wing", "id");
            yield return Invalid("MissingLetter", Structure(wings: Wing("w_b", "B", "b1").Replace("\"letter\":\"B\",", "")), "w_b", "letter");
            yield return Invalid("InvalidLetter", Structure(wings: Wing("w_b", "D", "b1")), "w_b", "D");
            yield return Invalid("EmptyWing", Structure(wings: Wing("w_b", "B")), "w_b", "level");
            yield return Invalid("EmptyWingLevelId", Structure(wings: Wing("w_b", "B", "")), "w_b", "level");
            yield return Invalid("RequiredNegative", Structure(-1), "wingsRequired", "-1");
            yield return Invalid("RequiredAboveCount", Structure(4), "wingsRequired", "4");
            yield return Invalid("WingsWithoutTeaching", Structure(teaching: "[]"), "structure", "teaching");
            yield return Invalid("TeachingOutsideLevels", Structure(teaching: List("t1", "t2", "absent")), "teaching", "absent");
            yield return Invalid("WingOutsideLevels", Structure(wings: Wing("w_b", "B", "absent")), "w_b", "absent");
            yield return Invalid("FlatLevelOutsideStructure", Structure(), "levels", "extra", List(Levels.Concat(new[] { "extra" }).ToArray()));
            yield return Invalid("MissingFinale", Structure().Replace(",\"finale\":\"finale\"", ""), "structure", "finale");
            foreach (string key in new[] { "titleKey", "subtitleKey" })
            {
                string value = key == "titleKey" ? "wing.title" : "wing.subtitle";
                yield return Invalid("MissingWing_" + key, Structure().Replace("\"" + key + "\":\"" + value + "\",", ""), "w_b", key);
                yield return Invalid("UnknownCopy_" + key, Structure().Replace(value, "missing.copy"), "w_b", "missing.copy");
            }
            yield return Invalid("UnknownStructureKey", Structure().Replace("\"teaching\":", "\"structureTypo\":true,\"teaching\":"), "structure", "structureTypo");
            yield return Invalid("UnknownWingKey", Structure().Replace("\"id\":\"w_b\"", "\"id\":\"w_b\",\"wingTypo\":true"), "w_b", "wingTypo");
            yield return new TestCaseData(Table(Chapter(Structure()).Replace("\"style\":", "\"chapterTypo\":true,\"style\":")), "ch1", "chapterTypo").SetName("ParseTable_UnknownChapterKey");
        }

        [TestCaseSource(nameof(InvalidStructures))]
        public void ParseTable_RejectsStructureErrors_WithChapterWingAndKey(string json, string context, string key)
        {
            FormatException error = Assert.Throws<FormatException>(() => Chapters.ParseTable(json, Levels, new[] { "Art_v2" }, CopyKeys));
            StringAssert.Contains("ch1", error.Message);
            StringAssert.Contains(context, error.Message);
            StringAssert.Contains(key, error.Message);
        }

        [Test]
        public void ParseTable_PreservesStructureMetadataAndFlattenedLevels()
        {
            ChapterInfo chapter = Chapters.ParseTable(Table(Chapter(Structure())), Levels, new[] { "Art_v2" }, CopyKeys)["ch1"];
            Assert.IsTrue(chapter.HasStructure);
            CollectionAssert.AreEqual(new[] { "t1", "t2", "t3" }, chapter.Teaching);
            CollectionAssert.AreEqual(new[] { "w_b", "w_c", "w_a" }, chapter.Wings.Select(w => w.Id));
            WingInfo wing = chapter.Wings[0];
            Assert.AreEqual("B", wing.Letter);
            Assert.AreEqual("wing.title", wing.TitleKey);
            Assert.AreEqual("wing.subtitle", wing.SubtitleKey);
            CollectionAssert.AreEqual(new[] { "b1", "b2" }, wing.Levels);
            Assert.AreEqual(2, chapter.WingsRequired);
            Assert.AreEqual("finale", chapter.Finale);
            CollectionAssert.AreEqual(Levels, chapter.Levels);
        }

        [Test]
        public void RolesSuccessorsAndDisplayNumbers_FollowEachPath_WithoutChangingFlatLegacyApis()
        {
            var roles = new[] { LevelRole.Teaching, LevelRole.Teaching, LevelRole.Teaching, LevelRole.Wing, LevelRole.Wing, LevelRole.Wing, LevelRole.Wing, LevelRole.Finale };
            string[] next = { "t2", "t3", null, "b2", null, null, null, null };
            string[] numbers = { "1-01", "1-02", "1-03", "1-B1", "1-B2", "1-C1", "1-A1", "1-F" };
            for (int i = 0; i < Levels.Length; i++)
            {
                string id = Levels[i];
                Assert.AreEqual(roles[i], Chapters.RoleOf(id), id);
                Assert.AreEqual(next[i], Chapters.NextLevel(id), id);
                Assert.AreEqual(new[] { "t3", "b2", "c1", "a1" }.Contains(id), Chapters.NeedsWingSelect(id), id);
                Assert.AreEqual(numbers[i], LevelSequence.DisplayNumber(id), id);
                Assert.AreEqual((i + 1).ToString("00"), LevelSequence.Number(id), id);
                Assert.AreEqual("1-" + (i + 1).ToString("00"), LevelSequence.NumberInChapter(id), id);
                Assert.AreEqual(i == Levels.Length - 1 ? null : Levels[i + 1], Chapters.NextLevelInChapter(id), id);
                Assert.AreEqual(Chapters.NextLevelInChapter(id), LevelSequence.Next(id), id);
                Assert.AreEqual(roles[i] == LevelRole.Wing, Chapters.WingOf(id) != null, id);
            }
            Assert.AreSame(Chapters.ById("ch1").Wings[0], Chapters.WingOf("b2"));
            foreach (string id in new[] { null, "", "unknown", "Prototype_01" })
            {
                Assert.AreEqual("", LevelSequence.DisplayNumber(id));
                Assert.IsNull(Chapters.WingOf(id));
                Assert.IsNull(Chapters.NextLevel(id));
                Assert.IsFalse(Chapters.NeedsWingSelect(id));
                Assert.IsFalse(GameProgress.Current.IsLevelUnlocked(id));
            }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NoStructure_AndJsonUtilityDefaultStructure_KeepEveryV1Rule(bool defaultObject)
        {
            Chapters.OverrideForTests(Table(Chapter(defaultObject ? "{}" : null, List("t1", "t2", "t3")), Chapter(null, List("finale"), "ch2")));
            ChapterInfo chapter = Chapters.ById("ch1");
            Assert.IsFalse(chapter.HasStructure);
            Assert.IsEmpty(chapter.Teaching);
            Assert.IsEmpty(chapter.Wings);
            Assert.IsNull(chapter.Finale);
            Assert.AreEqual(0, chapter.WingsRequired);
            GameProgress progress = GameProgress.Current;
            Assert.IsTrue(progress.IsLevelUnlocked("t1"));
            Assert.IsFalse(progress.IsLevelUnlocked("t2"));
            Assert.IsFalse(progress.IsLevelUnlocked("finale"));
            for (int i = 0; i < 3; i++)
            {
                string id = Levels[i];
                Assert.AreEqual(LevelRole.Teaching, Chapters.RoleOf(id));
                Assert.IsNull(Chapters.WingOf(id));
                Assert.IsFalse(Chapters.NeedsWingSelect(id));
                Assert.AreEqual(Chapters.NextLevelInChapter(id), Chapters.NextLevel(id));
                Assert.AreEqual(LevelSequence.NumberInChapter(id), LevelSequence.DisplayNumber(id));
                Assert.AreEqual(progress.IsUnlocked(id), progress.IsLevelUnlocked(id));
                progress.MarkCompleted(id, 10f);
                Assert.AreEqual(i == 2 ? "finale" : Levels[i + 1], progress.CurrentLevel, "legacy Continue crosses chapter boundary");
            }
            Assert.IsFalse(progress.IsFinaleUnlocked("ch1"));
            Assert.IsFalse(progress.IsWingCompleted("ch1", "w_b"));
            Assert.AreEqual(0, progress.CompletedWingCount("ch1"));
            progress.MarkChapterCompleted("ch1");
            Assert.IsTrue(progress.IsLevelUnlocked("finale"));
            Assert.IsFalse(progress.GameCompleted);
        }

        static IEnumerable<TestCaseData> UnlockCases()
        {
            for (int required = 0; required <= 2; required++)
                for (int done = 0; done <= 3; done++)
                    yield return new TestCaseData(required, done, done >= required).SetName($"FinaleUnlock_Required{required}_Completed{done}");
        }

        [TestCaseSource(nameof(UnlockCases))]
        public void FinaleUnlock_TruthTable(int required, int done, bool expected)
        {
            Install(required);
            GameProgress progress = GameProgress.Current;
            Assert.IsFalse(progress.IsFinaleUnlocked("ch1"), "fresh save must finish teaching even when requirement is zero");
            foreach (string id in Chapters.ById("ch1").Teaching) progress.MarkCompleted(id, 1f);
            foreach (WingInfo wing in Chapters.ById("ch1").Wings.Take(done))
                foreach (string id in wing.Levels) progress.MarkCompleted(id, 1f);
            Assert.AreEqual(done, progress.CompletedWingCount("ch1"));
            for (int i = 0; i < 3; i++) Assert.AreEqual(i < done, progress.IsWingCompleted("ch1", Chapters.ById("ch1").Wings[i].Id));
            Assert.AreEqual(expected, progress.IsFinaleUnlocked("ch1"));
            Assert.AreEqual(expected, progress.IsLevelUnlocked("finale"));
            Assert.AreEqual(expected, progress.IsUnlocked("finale"));
            Assert.IsFalse(progress.IsChapterCompleted("ch1"), "wings do not finish the chapter");
            Assert.IsFalse(progress.GameCompleted);
        }

        [Test]
        public void TeachingAndWings_UnlockLinearly_AndAllWingEntrancesOpenTogether()
        {
            GameProgress p = GameProgress.Current;
            Assert.IsTrue(p.IsLevelUnlocked("t1"));
            foreach (string id in Levels.Skip(1)) Assert.IsFalse(p.IsLevelUnlocked(id), id);
            p.MarkCompleted("t1", 1f);
            Assert.IsTrue(p.IsLevelUnlocked("t2"));
            Assert.IsFalse(p.IsLevelUnlocked("t3"));
            p.MarkCompleted("t2", 1f);
            Assert.IsTrue(p.IsLevelUnlocked("t3"));
            Assert.IsFalse(p.IsLevelUnlocked("b1"));
            p.MarkCompleted("t3", 1f);
            Assert.AreEqual("t3", p.CurrentLevel, "Continue waits at selection point");
            foreach (string id in new[] { "b1", "c1", "a1" }) Assert.IsTrue(p.IsLevelUnlocked(id), id);
            Assert.IsFalse(p.IsLevelUnlocked("b2"));
            p.MarkReached("b1");
            Assert.AreEqual("b1", p.CurrentLevel, "selection corrects Continue");
            p.MarkCompleted("b1", 5f);
            Assert.AreEqual("b2", p.CurrentLevel);
            Assert.IsTrue(p.IsLevelUnlocked("b2"));
            Assert.IsFalse(p.IsWingCompleted("ch1", "w_b"));
            Assert.AreEqual(0, p.CompletedWingCount("ch1"));
            p.MarkCompleted("b2", 6f);
            Assert.AreEqual("b2", p.CurrentLevel);
            Assert.IsTrue(p.IsWingCompleted("ch1", "w_b"));
            Assert.IsTrue(p.IsLevelUnlocked("b1"), "finished wings remain replayable");
            Assert.IsFalse(p.IsWingCompleted("unknown", "w_b"));
            Assert.IsFalse(p.IsWingCompleted("ch1", "unknown"));
            Assert.AreEqual(0, p.CompletedWingCount("unknown"));
            Assert.IsFalse(p.IsFinaleUnlocked("unknown"));
            GameProgress.Reload();
            Assert.AreEqual("b2", GameProgress.Current.CurrentLevel);
            Assert.IsTrue(GameProgress.Current.IsWingCompleted("ch1", "w_b"));
        }

        [Test]
        public void StructuredChapterWithoutWings_AdvancesStraightToFinale()
        {
            Chapters.OverrideForTests(Table(Chapter(Structure(0, List("t1", "t2"), ""), List("t1", "t2", "finale"))));
            Assert.IsTrue(Chapters.ById("ch1").HasStructure);
            Assert.AreEqual("finale", Chapters.NextLevel("t2"));
            Assert.IsFalse(Chapters.NeedsWingSelect("t2"));
            GameProgress.Current.MarkCompleted("t1", 1f);
            Assert.IsFalse(GameProgress.Current.IsLevelUnlocked("finale"));
            GameProgress.Current.MarkCompleted("t2", 1f);
            Assert.AreEqual("finale", GameProgress.Current.CurrentLevel);
            Assert.IsTrue(GameProgress.Current.IsFinaleUnlocked("ch1"));
            Assert.IsTrue(GameProgress.Current.IsLevelUnlocked("finale"));
        }

        [Test]
        public void StructuredChapterTeaching_RespectsPreviousPublishedChapterGate()
        {
            Chapters.OverrideForTests(Table(Chapter(null, List("previous"), "previous_chapter"), Chapter(Structure())));
            GameProgress p = GameProgress.Current;
            Assert.IsTrue(p.IsLevelUnlocked("previous"));
            Assert.IsFalse(p.IsLevelUnlocked("t1"));
            Assert.IsFalse(p.IsLevelUnlocked("t2"));
            p.MarkCompleted("previous", 1f);
            Assert.IsFalse(p.IsLevelUnlocked("t1"), "completing a level alone does not finish the chapter presentation");
            p.MarkChapterCompleted("previous_chapter");
            Assert.IsTrue(p.IsLevelUnlocked("t1"));
            Assert.IsFalse(p.IsLevelUnlocked("t2"));
            Assert.AreEqual("2-03", LevelSequence.DisplayNumber("t3"));
            Assert.AreEqual("2-B2", LevelSequence.DisplayNumber("b2"));
            Assert.AreEqual("2-F", LevelSequence.DisplayNumber("finale"));
        }

        [Test]
        public void ChapterCompletion_PreservesOptionalWingCompletionCounts()
        {
            Install(required: 1);
            GameProgress p = GameProgress.Current;
            foreach (string id in Chapters.ById("ch1").Teaching) p.MarkCompleted(id, 1f);
            p.MarkCompleted("c1", 1f);
            Assert.IsTrue(p.IsLevelUnlocked("finale"));
            p.MarkCompleted("finale", 1f);
            p.MarkChapterCompleted("ch1"); // the ending/flow calls this after the chapter presentation
            Assert.IsTrue(p.IsChapterCompleted("ch1"));
            Assert.IsTrue(p.GameCompleted);
            Assert.AreEqual(1, p.CompletedWingCount("ch1"), "chapter-complete UI must retain actual wing progress");
            Assert.IsFalse(p.IsWingCompleted("ch1", "w_b"));
            Assert.IsFalse(p.IsWingCompleted("ch1", "w_a"));
            foreach (string id in new[] { "b1", "b2", "a1" }) Assert.IsFalse(p.IsCompleted(id), id + " remains optional unplayed content");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.GameCompleted);
            Assert.AreEqual(1, GameProgress.Current.CompletedWingCount("ch1"));
        }

        [Serializable] class LegacySave
        {
            public int version;
            public string currentLevel;
            public bool gameCompleted;
            public List<GameProgress.LevelRecord> levels;
        }

        void WriteLegacy(params string[] completed)
        {
            File.WriteAllText(m_Path, JsonUtility.ToJson(new LegacySave
            {
                version = 1, currentLevel = completed.Last(),
                levels = completed.Select(id => new GameProgress.LevelRecord { levelId = id, completed = true, completions = 2, bestSeconds = 12.5f }).ToList(),
            }));
            GameProgress.Reload();
        }

        [Test]
        public void LegacyFinaleCompleted_MigratesLosslessly_LeavesAllWingsUnplayed_AndOldSchemaReadsNewSave()
        {
            WriteLegacy("t1", "t2", "t3", "finale");
            string original = File.ReadAllText(m_Path);
            GameProgress p = GameProgress.Current;
            Assert.IsTrue(p.IsFinaleUnlocked("ch1"));
            Assert.IsTrue(p.IsLevelUnlocked("finale"));
            Assert.IsTrue(p.IsChapterCompleted("ch1"));
            Assert.IsTrue(p.GameCompleted);
            Assert.AreEqual("finale", p.CurrentLevel);
            Assert.AreEqual(original, File.ReadAllText(m_Path), "loading does not rewrite old saves");
            Assert.AreEqual(0, p.CompletedWingCount("ch1"));
            foreach (WingInfo wing in Chapters.ById("ch1").Wings)
            {
                Assert.IsFalse(p.IsWingCompleted("ch1", wing.Id));
                foreach (string id in wing.Levels)
                {
                    Assert.IsNull(p.Record(id), "optional content is not fabricated");
                    Assert.IsTrue(p.IsLevelUnlocked(id), "completed chapter permits optional replay");
                }
            }
            p.MarkReached("finale");
            LegacySave oldReader = null;
            Assert.DoesNotThrow(() => oldReader = JsonUtility.FromJson<LegacySave>(File.ReadAllText(m_Path)));
            Assert.AreEqual(1, oldReader.version);
            Assert.IsTrue(oldReader.gameCompleted);
            Assert.AreEqual("finale", oldReader.currentLevel);
            CollectionAssert.AreEqual(new[] { "t1", "t2", "t3", "finale" }, oldReader.levels.Select(r => r.levelId));
            foreach (var record in oldReader.levels)
            {
                Assert.IsTrue(record.completed);
                Assert.AreEqual(2, record.completions);
                Assert.AreEqual(12.5f, record.bestSeconds);
            }
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch1"));
            Assert.AreEqual(0, GameProgress.Current.CompletedWingCount("ch1"));
        }

        [Test]
        public void LegacyMidTeaching_PreservesRecordsContinueAndLocks()
        {
            WriteLegacy("t1");
            GameProgress p = GameProgress.Current;
            Assert.AreEqual("t1", p.CurrentLevel);
            Assert.AreEqual(1, p.Levels.Count);
            Assert.AreEqual(2, p.Record("t1").completions);
            Assert.AreEqual(12.5f, p.Record("t1").bestSeconds);
            Assert.IsTrue(p.IsLevelUnlocked("t2"));
            foreach (string id in Levels.Skip(2)) Assert.IsFalse(p.IsLevelUnlocked(id), id);
            Assert.IsFalse(p.IsChapterCompleted("ch1"));
            Assert.IsFalse(p.GameCompleted);
            Assert.IsFalse(p.IsFinaleUnlocked("ch1"));
        }

        [Test]
        public void GameCompleted_RemainsDerivedFromEveryPublishedChapter_RegardlessOfOptionalWings()
        {
            WriteLegacy("finale");
            GameProgress p = GameProgress.Current;
            Assert.IsTrue(p.GameCompleted);
            Chapters.OverrideForTests(Table(Chapter(Structure()), Chapter(null, List("second"), "ch2"), Chapter(null, "[]", "ch3")));
            Assert.IsFalse(p.GameCompleted, "newly published chapter counts immediately");
            Assert.IsTrue(p.IsLevelUnlocked("second"));
            Assert.AreEqual(0, p.CompletedWingCount("ch1"));
            p.MarkChapterCompleted("ch2");
            Assert.IsTrue(p.GameCompleted, "empty chapter and optional wings do not block completion");
            p.Clear();
            Assert.IsFalse(p.GameCompleted);
            Assert.IsFalse(p.IsLevelUnlocked("second"));
            Chapters.OverrideForTests(Table(Chapter(null, "[]")));
            Assert.IsFalse(p.GameCompleted, "no published chapters is not a completed game");
        }
    }
}
