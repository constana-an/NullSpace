using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class ChaptersDataTests
    {
        static readonly string[] OriginalLevels =
        {
            "Level_01_Entry", "Level_02_Rotation", "Level_03_Connection",
            "Level_04_Gravity", "Level_05_Recursion", "Level_06_Outside",
        };
        static readonly string[] OriginalNames =
        {
            "THE ENTRY", "THE ROTATION", "THE CONNECTION", "THE GRAVITY", "THE RECURSION", "THE OUTSIDE",
        };
        const string ValidChapter = "{\"id\":\"ch1\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"style\":\"Art_v2\",\"levels\":[\"Level_01_Entry\"]}";
        static string Table(params string[] chapters) => "{\"chapters\":[" + string.Join(",", chapters) + "]}";
        string m_Path, m_PreviousPath;
        UiLanguage m_Language;

        [SetUp]
        public void SetUp()
        {
            // v1 regressions use a fixed legacy table; shipped wings may be added concurrently.
            Chapters.OverrideForTests(Table(ValidChapter.Replace("[\"Level_01_Entry\"]", "[\"" + string.Join("\",\"", OriginalLevels) + "\"]"),
                ValidChapter.Replace("ch1", "ch2").Replace("\"Level_01_Entry\"", ""),
                ValidChapter.Replace("ch1", "ch3").Replace("\"Level_01_Entry\"", "")));
            m_Language = UiText.Language;
            m_PreviousPath = GameProgress.FilePathOverride;
            m_Path = Path.Combine(Path.GetTempPath(), $"nullspace-chapters-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Path;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            Chapters.OverrideForTests(null);
            UiText.Language = m_Language;
            GameProgress.FilePathOverride = m_PreviousPath;
            GameProgress.Reload();
            if (File.Exists(m_Path)) File.Delete(m_Path);
            if (File.Exists(m_Path + ".tmp")) File.Delete(m_Path + ".tmp");
        }

        static IEnumerable<TestCaseData> InvalidStructures()
        {
            yield return new TestCaseData(Table(ValidChapter, ValidChapter), "ch1", "ids").SetName("Parse_DuplicateChapterId");
            yield return new TestCaseData(Table(ValidChapter.Replace("\"id\":\"ch1\"", "\"id\":\"\"")), "chapter", "id").SetName("Parse_EmptyChapterId");
            yield return new TestCaseData(Table(ValidChapter.Replace("\"id\":\"ch1\"", "\"id\":\"  \"")), "chapter", "id").SetName("Parse_WhitespaceChapterId");
            yield return new TestCaseData(Table(ValidChapter.Replace("\"id\":\"ch1\",", "")), "chapter", "id").SetName("Parse_MissingChapterId");
            yield return new TestCaseData(Table(ValidChapter, ValidChapter.Replace("\"id\":\"ch1\"", "\"id\":\"ch2\"")), "ch2", "Level_01_Entry").SetName("Parse_LevelInTwoChapters");
            foreach (string key in new[] { "titleKey", "subtitleKey", "style" })
            {
                string value = key == "style" ? "Art_v2" : "chapter.ch1." + (key == "titleKey" ? "title" : "subtitle");
                yield return new TestCaseData(Table(ValidChapter.Replace("\"" + key + "\":\"" + value + "\",", "")), "ch1", key).SetName("Parse_Missing_" + key);
            }
            yield return new TestCaseData(Table(ValidChapter.Replace("\"Level_01_Entry\"", "\"\"")), "ch1", "level").SetName("Parse_EmptyLevelId");
            yield return new TestCaseData(Table(ValidChapter.Replace("\"Level_01_Entry\"", "\"Level_01_Entry\",\"Level_01_Entry\"")), "ch1", "Level_01_Entry").SetName("Parse_DuplicateLevelInSameChapter");
            yield return new TestCaseData(Table(ValidChapter.Replace("\"style\":", "\"typo\":true,\"style\":")), "ch1", "typo").SetName("Parse_UnknownChapterKey");
            yield return new TestCaseData(Table(ValidChapter).Replace("{\"chapters\":", "{\"typo\":true,\"chapters\":"), "root", "typo").SetName("Parse_UnknownRootKey");
        }

        [TestCaseSource(nameof(InvalidStructures))]
        public void Parse_RejectsInvalidStructure_WithContext(string json, string context, string key)
        {
            // Both public entry points must enforce structural validation.
            foreach (bool full in new[] { false, true })
            {
                FormatException error = Assert.Throws<FormatException>(() =>
                {
                    if (full) Chapters.ParseTable(json, OriginalLevels, LevelStyleResolver.StyleNames, UiText.Keys);
                    else Chapters.Parse(json);
                });
                StringAssert.Contains(context, error.Message);
                StringAssert.Contains(key, error.Message);
            }
        }

        [TestCase(null)]
        [TestCase("")]
        [TestCase(" ")]
        [TestCase("not json")]
        [TestCase("{\"chapters\":[")]
        [TestCase("{\"chapters\":[{\"id\":\"ch1\"")]
        [TestCase("[]")]
        public void ParseAndParseTable_RejectBadJson(string json)
        {
            Assert.Throws<FormatException>(() => Chapters.Parse(json));
            Assert.Throws<FormatException>(() => Chapters.ParseTable(json, OriginalLevels, LevelStyleResolver.StyleNames, UiText.Keys));
        }

        [TestCase("titleKey", "chapter.ch1.title")]
        [TestCase("subtitleKey", "chapter.ch1.subtitle")]
        [TestCase("style", "Art_v2")]
        [TestCase("level", "Level_01_Entry")]
        public void ParseTable_RejectsMissingExternalReferences_WithChapterAndKey(string field, string value)
        {
            var levels = OriginalLevels.Where(x => field != "level" || x != value).ToArray();
            var styles = LevelStyleResolver.StyleNames.Where(x => field != "style" || x != value).ToArray();
            var copy = UiText.Keys.Where(x => (field != "titleKey" && field != "subtitleKey") || x != value).ToArray();
            FormatException error = Assert.Throws<FormatException>(() => Chapters.ParseTable(Table(ValidChapter), levels, styles, copy));
            StringAssert.Contains("ch1", error.Message);
            StringAssert.Contains(field, error.Message);
            StringAssert.Contains(value, error.Message);
        }

        [Test]
        public void ParseAndParseTable_AcceptUnpublishedChapter_AndPreserveMetadata()
        {
            string json = Table(ValidChapter.Replace("\"Level_01_Entry\"", ""));
            foreach (var table in new[] { Chapters.Parse(json), Chapters.ParseTable(json, OriginalLevels, LevelStyleResolver.StyleNames, UiText.Keys) })
            {
                Assert.AreEqual(1, table.Count);
                ChapterInfo chapter = table["ch1"];
                Assert.AreEqual("ch1", chapter.Id);
                Assert.AreEqual("chapter.ch1.title", chapter.TitleKey);
                Assert.AreEqual("chapter.ch1.subtitle", chapter.SubtitleKey);
                Assert.AreEqual("Art_v2", chapter.Style);
                Assert.IsEmpty(chapter.Levels);
                Assert.IsFalse(chapter.IsPlayable);
            }
            Assert.IsFalse(new ChapterInfo("empty", "title", "subtitle", "Art_v2", Array.Empty<string>()).IsPlayable);
        }

        [Test]
        public void ShippedChapters_Validate_ContainLegacyLevels_AndFlattenPublishedChapters()
        {
            Chapters.OverrideForTests(null);
            Assert.DoesNotThrow(ChaptersValidation.Validate);
            var table = Chapters.Parse(File.ReadAllText(ChaptersValidation.ChaptersPath));
            // ch2 merged into ch1 on 2026-12-02 (Ch1_Redo_Proposal §1.2); chapter ids stay, displayed numbers shift
            CollectionAssert.AreEquivalent(new[] { "ch1", "ch3", "ch4", "ch5", "ch6", "ch7", "chSanctuary", "ch8", "ch9" }, table.Keys);
            CollectionAssert.AreEqual(new[] { "ch1", "ch3", "ch4", "ch5", "ch6", "ch7", "chSanctuary", "ch8", "ch9" }, Chapters.All.Select(c => c.Id));
            CollectionAssert.AreEqual(OriginalLevels, table["ch1"].Levels.Where(OriginalLevels.Contains));
            CollectionAssert.AreEqual(Chapters.All.Where(c => c.IsPlayable).SelectMany(c => c.Levels), LevelSequence.Levels);
            Assert.AreEqual(LevelSequence.Levels.Count, LevelSequence.Levels.Distinct().Count());
            Assert.IsTrue(table["ch1"].IsPlayable);
            Assert.AreEqual(16, table["ch1"].Levels.Count, "merged chapter 1 (Impossible_Spaces §6.1): teaching 9, wings 2 + 2 + 2, finale");
            Assert.AreEqual(2, table["ch1"].WingsRequired);
            Assert.AreEqual(2, Chapters.NumberOf(table["ch3"]), "the comic chapter is shown as chapter 2");
            // ch3 published 2026-11-13 as a linear list; structured 2026-11-14 once its finale F1-F3 existed
            Assert.IsTrue(table["ch3"].IsPlayable, "ch3 published 2026-11-13");
            Assert.IsTrue(table["ch3"].HasStructure, "ch3 = teaching, wings A / B / C, 3-level finale");
            CollectionAssert.AreEqual(new[]
            {
                "Level_C3_T1_FirstCrease", "Level_C3_T2_SelfFold", "Level_C3_T3_TwoTickets", "Level_C3_A1_Crosswise",
                "Level_C3_A2_Gimbal", "Level_C3_B1_LightRoute", "Level_C3_B2_ShadowPlay", "Level_C3_C1_MeasureTwice",
                "Level_C3_C2_PaperWeight", "Level_C3_F1_SunTumbler", "Level_C3_F2_LightCut", "Level_C3_F3_Origami",
            }, table["ch3"].Levels);
            Assert.AreEqual("Comic_v2", table["ch3"].Style);
            // ch4 published 2026-11-17: one level, the whole school (Level_C4_School_v0.3)
            Assert.IsTrue(table["ch4"].IsPlayable, "ch4 published 2026-11-17");
            Assert.IsFalse(table["ch4"].HasStructure, "ch4 is a single big level");
            CollectionAssert.AreEqual(new[] { "Level_C4_School" }, table["ch4"].Levels);
            Assert.AreEqual("School_v1", table["ch4"].Style);
            // ch5 published 2026-11-24 (whole-level stage): one level, the monument; Boullée style from the art merge (2026-11-27, user)
            Assert.IsTrue(table["ch5"].IsPlayable, "ch5 published 2026-11-24");
            Assert.IsFalse(table["ch5"].HasStructure, "ch5 is a single big level");
            CollectionAssert.AreEqual(new[] { "Level_C5_Monument" }, table["ch5"].Levels);
            Assert.AreEqual("Boullee_v1", table["ch5"].Style);
            // ch6 published 2026-12-04: one level in three acts, the snow inn (walk-down outro, no chapter after it yet)
            Assert.IsTrue(table["ch6"].IsPlayable, "ch6 published 2026-12-04");
            Assert.IsFalse(table["ch6"].HasStructure, "ch6 is a single big level");
            CollectionAssert.AreEqual(new[] { "Level_C6_SnowInn" }, table["ch6"].Levels);
            Assert.AreEqual("SnowInn_v1", table["ch6"].Style);
            CollectionAssert.AreEqual(new[] { "Level_C7_Opera" }, table["ch7"].Levels);
            Assert.AreEqual(6, Chapters.NumberOf(table["ch7"]));
            Assert.AreEqual(7, Chapters.NumberOf(table["chSanctuary"]));
            Assert.AreEqual(9, Chapters.NumberOf(table["ch9"]));
            Assert.AreEqual(TideCampaign.LevelId, LevelSequence.Next("Level_C8_BorrowedScenery"));
            Assert.AreEqual(8, Chapters.NumberOf(table["ch8"]));
            CollectionAssert.AreEqual(new[] { "Level_C8_BorrowedScenery" }, table["ch8"].Levels);
            Assert.AreEqual(OperaSanctuaryProgress.Street, LevelSequence.Next("Level_C7_Opera"));
            Assert.AreEqual("Level_C8_BorrowedScenery", LevelSequence.Next(OperaSanctuaryProgress.Street));
            Assert.AreEqual("Level_C7_Opera", LevelSequence.Next("Level_C6_SnowInn"));
        }

        [Test]
        public void Sequence_LegacyFixture_AllApisAndChapterNumbers_KeepTheirContract()
        {
            UiText.Language = UiLanguage.English;
            CollectionAssert.AreEqual(OriginalLevels, LevelSequence.Levels);
            Assert.AreEqual(OriginalLevels[0], LevelSequence.First);
            for (int i = 0; i < OriginalLevels.Length; i++)
            {
                string id = OriginalLevels[i];
                Assert.AreEqual(i, LevelSequence.IndexOf(id), id);
                Assert.IsTrue(LevelSequence.Contains(id), id);
                Assert.AreEqual(i == OriginalLevels.Length - 1 ? null : OriginalLevels[i + 1], LevelSequence.Next(id), id);
                Assert.AreEqual(i == OriginalLevels.Length - 1, LevelSequence.IsLast(id), id);
                Assert.AreEqual((i + 1).ToString("00"), LevelSequence.Number(id), id);
                Assert.AreEqual("1-" + (i + 1).ToString("00"), LevelSequence.NumberInChapter(id), id);
                Assert.AreEqual(OriginalNames[i], LevelSequence.DisplayName(id), id);
                Assert.AreSame(Chapters.ById("ch1"), Chapters.Of(id));
                Assert.AreEqual(i, Chapters.IndexInChapter(id));
                Assert.AreEqual(LevelSequence.Next(id), Chapters.NextLevelInChapter(id));
            }
            foreach (string id in new[] { "Prototype_01", "Sandbox_Greybox_01", "unknown", "", null })
            {
                Assert.AreEqual(-1, LevelSequence.IndexOf(id));
                Assert.IsFalse(LevelSequence.Contains(id));
                Assert.IsFalse(LevelSequence.IsLast(id));
                Assert.IsNull(LevelSequence.Next(id));
                Assert.AreEqual("", LevelSequence.Number(id));
                Assert.AreEqual("", LevelSequence.NumberInChapter(id));
                Assert.IsNull(Chapters.Of(id));
                Assert.AreEqual(-1, Chapters.IndexInChapter(id));
                Assert.IsNull(Chapters.NextLevelInChapter(id));
            }
            Assert.IsNull(Chapters.NextChapter(Chapters.ById("ch1")));
        }

        [Test]
        public void Override_RebuildsSequence_SkipsEmptyChapters_AndNullRestoresShippedData()
        {
            Chapters.OverrideForTests(null);
            string[] shippedLevels = LevelSequence.Levels.ToArray();
            Chapters.OverrideForTests(Table(ValidChapter,
                ValidChapter.Replace("ch1", "ch2").Replace("\"Level_01_Entry\"", ""),
                ValidChapter.Replace("ch1", "ch3").Replace("Level_01_Entry", "Level_02_Rotation")));
            CollectionAssert.AreEqual(OriginalLevels.Take(2), LevelSequence.Levels);
            Assert.AreEqual("ch3", Chapters.NextChapter(Chapters.ById("ch1")).Id);
            Assert.AreEqual(3, Chapters.NumberOf(Chapters.ById("ch3")));
            Assert.AreEqual("3-01", LevelSequence.NumberInChapter(OriginalLevels[1]));
            Assert.IsNull(Chapters.NextLevelInChapter(OriginalLevels[0]));
            Assert.AreEqual(OriginalLevels[1], LevelSequence.Next(OriginalLevels[0]));
            Assert.IsNull(Chapters.NextChapter(Chapters.ById("ch3")));
            Assert.IsNull(Chapters.ById("unknown"));
            Assert.IsNull(Chapters.NextChapter(null));
            Assert.AreEqual(0, Chapters.NumberOf(null));
            Chapters.OverrideForTests(null);
            CollectionAssert.AreEqual(shippedLevels, LevelSequence.Levels);
        }

        [TestCase("Greybox")]
        [TestCase("Art_v1")]
        [TestCase("Art_v2")]
        public void Styles_ChapterWinsOverTable_WhilePrototypeAndSandboxKeepTableRules(string style)
        {
            CollectionAssert.Contains(LevelStyleResolver.StyleNames, style);
            Chapters.OverrideForTests(Table(ValidChapter.Replace("Art_v2", style)));
            Assert.AreEqual(style, LevelStyleResolver.StyleNameFor("Level_01_Entry"), "chapter beats the shipped Art_v2 entry");
            Assert.AreEqual("Art_v2", LevelStyleResolver.StyleNameFor("Level_02_Rotation"), "outside chapter: explicit table entry beats Greybox default");
            Assert.AreEqual("Art_v2", LevelStyleResolver.StyleNameFor("Prototype_01"), "prototype remains controlled by table");
            Assert.AreEqual("Greybox", LevelStyleResolver.StyleNameFor("Sandbox_Greybox_01"), "sandbox has no entry: table default");
            Assert.AreEqual("Greybox", LevelStyleResolver.StyleNameFor("unknown"), "no owner or entry: default");
            Chapters.OverrideForTests(Table(ValidChapter.Replace("Art_v2", "Art_v1")));
            Assert.AreEqual("Art_v1", LevelStyleResolver.StyleNameFor("Level_01_Entry"), "editing chapter to the supported alias updates resolution");
        }

        // The pre-chapter save schema intentionally has no chaptersCompleted field.
        [Serializable]
        class LegacySave
        {
            public int version;
            public string currentLevel;
            public bool gameCompleted;
            public List<LegacyLevel> levels;
        }

        [Serializable]
        class LegacyLevel
        {
            public string levelId;
            public bool completed;
            public int completions;
            public float bestSeconds;
        }

        void WriteLegacy(int completed, bool gameCompleted)
        {
            var legacy = new LegacySave
            {
                version = 1, currentLevel = OriginalLevels[Math.Min(completed, OriginalLevels.Length - 1)], gameCompleted = gameCompleted,
                levels = OriginalLevels.Take(completed).Select((id, i) => new LegacyLevel
                {
                    levelId = id, completed = true, completions = 2, bestSeconds = 20.5f + i,
                }).ToList(),
            };
            File.WriteAllText(m_Path, JsonUtility.ToJson(legacy));
            StringAssert.DoesNotContain("chaptersCompleted", File.ReadAllText(m_Path));
            GameProgress.Reload();
        }

        [TestCase(6, false, true)]
        [TestCase(4, true, true)]
        [TestCase(0, true, true)]
        [TestCase(4, false, false)]
        public void LegacySave_MigratesCompletedLevelsOrEndingFlag_WithoutLosingRecords(int count, bool flag, bool chapterDone)
        {
            WriteLegacy(count, flag);
            GameProgress progress = GameProgress.Current;
            Assert.AreEqual(chapterDone, progress.IsChapterCompleted("ch1"));
            Assert.AreEqual(chapterDone, progress.GameCompleted);
            CollectionAssert.AreEqual(chapterDone ? new[] { "ch1" } : Array.Empty<string>(), progress.ChaptersCompleted);
            Assert.AreEqual(OriginalLevels[Math.Min(count, OriginalLevels.Length - 1)], progress.CurrentLevel);
            Assert.AreEqual(count, progress.Levels.Count, "migration keeps the original records");
            for (int i = 0; i < count; i++)
            {
                Assert.IsTrue(progress.IsCompleted(OriginalLevels[i]));
                Assert.AreEqual(2, progress.Record(OriginalLevels[i]).completions);
                Assert.AreEqual(20.5f + i, progress.Record(OriginalLevels[i]).bestSeconds);
            }
            progress.MarkReached(progress.CurrentLevel); // persist the additive field
            GameProgress.Reload();
            Assert.AreEqual(chapterDone, GameProgress.Current.IsChapterCompleted("ch1"));
        }

        [Test]
        public void ChapterAwareSave_StaleGameCompletedFlag_DoesNotCompleteAChapterPublishedLater()
        {
            // Written by a build that had only ch1 published: ch1 done, so it stored the mirror gameCompleted = true.
            Chapters.OverrideForTests(Table(ValidChapter));
            GameProgress progress = GameProgress.Current;
            progress.MarkCompleted("Level_01_Entry", 30f);
            progress.MarkChapterCompleted("ch1");
            Assert.IsTrue(progress.GameCompleted);
            StringAssert.Contains("\"gameCompleted\": true", File.ReadAllText(m_Path));
            // The next build publishes ch2: the old flag must not complete it.
            Chapters.OverrideForTests(Table(ValidChapter,
                ValidChapter.Replace("ch1", "ch2").Replace("Level_01_Entry", "Level_02_Rotation")));
            GameProgress.Reload();
            progress = GameProgress.Current;
            Assert.IsTrue(progress.IsChapterCompleted("ch1"));
            Assert.IsFalse(progress.IsChapterCompleted("ch2"), "a chapter published later stays open");
            Assert.IsFalse(progress.GameCompleted);
        }

        [Test]
        public void SafeFile_ReplacesWithoutDeletingFirst_AndFallsBackToACompleteTempFile()
        {
            SafeFile.WriteAtomic(m_Path, "first");
            SafeFile.WriteAtomic(m_Path, "second");
            Assert.AreEqual("second", File.ReadAllText(m_Path));
            Assert.IsFalse(File.Exists(m_Path + SafeFile.TempSuffix), "the temp file is consumed by the swap");
            // A crash between writing the temp file and the swap on a platform without an atomic replace.
            File.Move(m_Path, m_Path + SafeFile.TempSuffix);
            Assert.AreEqual(m_Path + SafeFile.TempSuffix, SafeFile.ReadablePath(m_Path));
            File.Delete(m_Path + SafeFile.TempSuffix);
            Assert.IsNull(SafeFile.ReadablePath(m_Path));
        }

        [Test]
        public void Progress_MainFileMissing_LoadsTheCompleteTempFile()
        {
            GameProgress.Current.MarkCompleted(OriginalLevels[0], 12f);
            File.Move(m_Path, m_Path + SafeFile.TempSuffix);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted(OriginalLevels[0]));
        }

        [Test]
        public void CheckpointStore_FailedWrite_ReportsFalse_AndKeepsTheOldFile()
        {
            string path = CheckpointStore.FilePath;
            try
            {
                Assert.IsTrue(CheckpointStore.Save("{\"old\":1}"));
                // Make the swap impossible: the temp path is a directory.
                Directory.CreateDirectory(path + SafeFile.TempSuffix);
                UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"\[Checkpoint\] Could not save"));
                Assert.IsFalse(CheckpointStore.Save("{\"new\":1}"));
                Assert.AreEqual("{\"old\":1}", File.ReadAllText(path));
            }
            finally
            {
                if (Directory.Exists(path + SafeFile.TempSuffix)) Directory.Delete(path + SafeFile.TempSuffix);
                if (File.Exists(path)) File.Delete(path);
            }
        }

        [Test]
        public void NewSave_OldSchemaIgnoresChapterField_AndRetainsLegacyProgress()
        {
            GameProgress progress = GameProgress.Current;
            progress.MarkCompleted(OriginalLevels[0], 42.5f);
            progress.MarkChapterCompleted("ch1");
            string json = File.ReadAllText(m_Path);
            StringAssert.Contains("chaptersCompleted", json);
            LegacySave legacy = null;
            Assert.DoesNotThrow(() => legacy = JsonUtility.FromJson<LegacySave>(json));
            Assert.AreEqual(GameProgress.Version, legacy.version);
            Assert.AreEqual(progress.CurrentLevel, legacy.currentLevel);
            Assert.IsTrue(legacy.gameCompleted);
            CollectionAssert.AreEqual(OriginalLevels, legacy.levels.Select(r => r.levelId));
            Assert.IsTrue(legacy.levels.All(r => r.completed));
            Assert.AreEqual(1, legacy.levels[0].completions);
            Assert.AreEqual(42.5f, legacy.levels[0].bestSeconds);
        }

        [Test]
        public void GameCompleted_IsDerivedFromEveryPublishedChapter_EmptyChaptersDoNotBlockIt()
        {
            GameProgress progress = GameProgress.Current;
            Assert.IsFalse(progress.GameCompleted);
            progress.MarkChapterCompleted("ch1");
            progress.MarkChapterCompleted("ch1");
            CollectionAssert.AreEqual(new[] { "ch1" }, progress.ChaptersCompleted, "idempotent");
            Assert.IsTrue(progress.GameCompleted, "unpublished ch2/ch3 do not count");
            Chapters.OverrideForTests(Table(ValidChapter,
                ValidChapter.Replace("ch1", "ch2").Replace("Level_01_Entry", "Level_02_Rotation")));
            Assert.IsFalse(progress.GameCompleted, "publishing another chapter changes the derived value immediately");
            Assert.IsTrue(progress.IsUnlocked("Level_02_Rotation"), "previous chapter complete unlocks its first level");
            progress.MarkChapterCompleted("ch2");
            Assert.IsTrue(progress.GameCompleted);
            progress.Clear();
            Assert.IsFalse(progress.GameCompleted);
            Assert.IsFalse(progress.IsUnlocked("Level_02_Rotation"), "a new chapter starts locked");
            progress.MarkGameCompleted();
            Assert.IsTrue(progress.GameCompleted, "legacy API remains supported");
            CollectionAssert.AreEquivalent(new[] { "ch1", "ch2" }, progress.ChaptersCompleted);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.GameCompleted);
        }

        [Serializable] class CopyEntry { public string key; public string en; public string zh; }
        [Serializable] class CopyTable { public List<CopyEntry> entries; }

        [Test]
        public void ChapterCopy_HasActualEnglishAndChineseRows_AndFormatsInBothLanguages()
        {
            Chapters.OverrideForTests(null);
            var copy = JsonUtility.FromJson<CopyTable>(File.ReadAllText(ChaptersValidation.UiStringsPath));
            var expected = new[]
            {
                "menu.chapters", "chapter.comingSoon", "chapter.progress", "chapter.complete",
                "chapter.continueNext", "chapter.cardKicker", "chapter.cardSkip",
            }.Concat(Chapters.All.SelectMany(c => new[] { c.TitleKey, c.SubtitleKey }))
                .Concat(Chapters.All.SelectMany(c => c.Wings).SelectMany(w => new[] { w.TitleKey, w.SubtitleKey })).Distinct().ToArray();
            foreach (string key in expected)
            {
                var rows = copy.entries.Where(e => e.key == key).ToArray();
                Assert.AreEqual(1, rows.Length, key);
                Assert.IsFalse(string.IsNullOrWhiteSpace(rows[0].en), key + " en");
                Assert.IsFalse(string.IsNullOrWhiteSpace(rows[0].zh), key + " zh (no English fallback)");
                Assert.AreEqual(rows[0].en, UiText.Get(UiLanguage.English, key));
                Assert.AreEqual(rows[0].zh, UiText.Get(UiLanguage.Chinese, key));
                foreach (UiLanguage language in new[] { UiLanguage.English, UiLanguage.Chinese })
                {
                    string formatted = null;
                    Assert.DoesNotThrow(() => formatted = UiText.Get(language, key, 1, 6));
                    StringAssert.DoesNotContain("{", formatted, key);
                }
            }
        }
    }
}
