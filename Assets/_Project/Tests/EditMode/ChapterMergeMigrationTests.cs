using System;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NUnit.Framework;

namespace NullSpace.Tests.EditMode
{
    /// <summary>
    /// Chapter 1 + 2 merge (Ch1_Redo_Proposal §1.2, 2026-12-02): saves written before the merge keep their progress
    /// and land somewhere sensible. Runs against the shipped chapter table.
    /// </summary>
    public class ChapterMergeMigrationTests
    {
        const string Parcel = "Level_C1M_05_Parcel";
        const string BoxOnly = "Level_C1M_A2_BoxOnly";
        const string Dump = "Level_C1M_B1_Dump";
        const string Conveyor = "Level_C1M_C1_Conveyor";
        const string Finale = "Level_06_Outside";
        static readonly string[] OldTeaching =
            { "Level_01_Entry", "Level_02_Rotation", "Level_03_Connection", "Level_04_Gravity", "Level_05_Recursion" };

        string m_Path, m_PreviousPath;

        [SetUp]
        public void SetUp()
        {
            Chapters.OverrideForTests(null);
            m_PreviousPath = GameProgress.FilePathOverride;
            m_Path = Path.Combine(Path.GetTempPath(), $"nullspace-merge-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Path;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            Chapters.OverrideForTests(null);
            GameProgress.FilePathOverride = m_PreviousPath;
            GameProgress.Reload();
            foreach (string suffix in new[] { "", ".tmp", ".bak", ".corrupt" })
                if (File.Exists(m_Path + suffix)) File.Delete(m_Path + suffix);
        }

        GameProgress Load(string current, string[] chapters, params string[] completed)
        {
            string records = string.Join(",", completed.Select(id =>
                $"{{\"levelId\":\"{id}\",\"completed\":true,\"completions\":2,\"bestSeconds\":31.5,\"bestMoves\":3}}"));
            string done = string.Join(",", chapters.Select(c => $"\"{c}\""));
            File.WriteAllText(m_Path,
                $"{{\"version\":1,\"currentLevel\":\"{current}\",\"gameCompleted\":false,\"levels\":[{records}],\"chaptersCompleted\":[{done}]}}");
            GameProgress.Reload();
            return GameProgress.Current;
        }

        static string[] OldChapterOne() => OldTeaching.Concat(new[]
            { "Level_C1_B1_BurnTheBridge", "Level_C1_B2_TheRelay", Finale }).ToArray();

        [Test]
        public void ShippedTable_HasNoChapterTwo_AndTheMergedLevelsAreInChapterOne()
        {
            Assert.IsNull(Chapters.ById("ch2"));
            ChapterInfo ch1 = Chapters.ById("ch1");
            foreach ((string merged, string[] sources) in GameProgress.MergedLevels)
            {
                Assert.AreSame(ch1, Chapters.Of(merged), merged);
                foreach (string source in sources) Assert.IsNull(Chapters.Of(source), source + " left the table");
            }
            foreach ((string old, string landing) in GameProgress.ContinueRedirects)
            {
                Assert.IsNull(Chapters.Of(old), old);
                if (landing != null) Assert.AreSame(ch1, Chapters.Of(landing), landing);
            }
        }

        [Test]
        public void ChapterLooks_KeyOnTheIdNumber_WhileDisplayedNumbersFollowThePosition()
        {
            ChapterInfo comic = Chapters.ById("ch3");
            Assert.AreEqual(2, Chapters.NumberOf(comic), "the comic chapter is now shown as chapter 2");
            Assert.AreEqual(3, Chapters.LookNumberOf(comic), "its accent / backdrop / outro framing stay chapter 3's");
            Assert.AreEqual(1, Chapters.LookNumberOf(Chapters.ById("ch1")));
            Assert.AreEqual(0, Chapters.LookNumberOf(null));
            Assert.AreEqual("MenuBackdrop_ch3", NullSpace.Rendering.MenuBackdropSelector.SceneName(Chapters.LookNumberOf(comic)));
        }

        [Test]
        public void ChapterTwoTeachingSave_CompletesParcel_AndContinuesThere_KeepingOldRecords()
        {
            GameProgress progress = Load("Level_C2_T3_Handoff", new[] { "ch1" },
                OldChapterOne().Concat(new[] { "Level_C2_T1_Parcel" }).ToArray());
            Assert.IsFalse(progress.IsCompleted(Parcel), "T3 was not completed yet");
            Assert.AreEqual(Parcel, progress.CurrentLevel);
            Assert.IsTrue(progress.HasContinue);
            Assert.IsTrue(progress.IsCompleted("Level_C2_T1_Parcel"), "old records stay");

            progress = Load("Level_C2_A1_BoxOnly", new[] { "ch1" },
                OldChapterOne().Concat(new[] { "Level_C2_T1_Parcel", "Level_C2_T2_Chute", "Level_C2_T3_Handoff" }).ToArray());
            Assert.IsTrue(progress.IsCompleted(Parcel));
            Assert.AreEqual(2, progress.Record(Parcel).completions);
            Assert.AreEqual(0f, progress.Record(Parcel).bestSeconds, "times of different rooms do not carry over");
            Assert.AreEqual(BoxOnly, progress.CurrentLevel);
            Assert.IsTrue(progress.IsLevelUnlocked(BoxOnly));
        }

        [TestCase(new[] { "Level_C2_T2_Chute", "Level_C2_B1_Dump" }, true)]
        [TestCase(new[] { "Level_C2_B1_Dump" }, false)]
        public void MergedLevel_CompletesOnlyWhenEverySourceIsCompleted(string[] sources, bool expected)
        {
            GameProgress progress = Load("Level_C2_B2_TwoTurns", new[] { "ch1" }, OldChapterOne().Concat(sources).ToArray());
            Assert.AreEqual(expected, progress.IsCompleted(Dump));
            Assert.AreEqual("Level_C2_B2_TwoTurns", progress.CurrentLevel, "a level still in the table is not redirected");
        }

        [Test]
        public void ChapterTwoFinaleSave_LandsOnTheNextChapter_AndChapterTwoImpliesChapterOne()
        {
            GameProgress progress = Load("Level_C2_F2_SortingOffice", new[] { "ch2" },
                new[] { "Level_C2_C1_Conveyor", "Level_C2_C2_DoubleBack", "Level_C2_F1_Tipping" });
            ChapterInfo next = Chapters.NextChapter(Chapters.ById("ch1"));
            Assert.AreEqual(next.Levels[0], progress.CurrentLevel);
            Assert.IsTrue(progress.IsChapterCompleted("ch1"));
            Assert.IsTrue(progress.IsCompleted(Conveyor));
            Assert.IsTrue(progress.IsLevelUnlocked(next.Levels[0]));
            Assert.IsTrue(progress.HasContinue);
        }

        [Test]
        public void OldChapterOneWingSave_RelayLandsOnTheMergedWingA_FinaleStaysLocked()
        {
            GameProgress progress = Load("Level_C1_B2_TheRelay", Array.Empty<string>(),
                OldTeaching.Concat(new[] { "Level_C1_B1_BurnTheBridge" }).ToArray());
            Assert.AreEqual(BoxOnly, progress.CurrentLevel);
            Assert.IsTrue(progress.IsLevelUnlocked(BoxOnly));
            Assert.IsTrue(progress.IsLevelUnlocked(Parcel), "the new teaching level opens behind the old ones");
            Assert.IsFalse(progress.IsFinaleUnlocked("ch1"), "merged chapter: two wings");
            Assert.IsFalse(progress.IsChapterCompleted("ch1"));
        }

        [Test]
        public void OldChapterOneSaveThatReachedTheFinale_KeepsItEnterable()
        {
            GameProgress progress = Load(Finale, Array.Empty<string>(),
                OldTeaching.Concat(new[] { "Level_C1_B1_BurnTheBridge", "Level_C1_B2_TheRelay" }).ToArray());
            Assert.IsFalse(progress.IsFinaleUnlocked("ch1"), "no record of 06: never reached");
            // MarkReached wrote a record (completed false) when the old build opened 06
            string json = File.ReadAllText(m_Path).Replace("\"levels\":[", "\"levels\":[{\"levelId\":\"" + Finale + "\",\"completed\":false},");
            File.WriteAllText(m_Path, json);
            GameProgress.Reload();
            progress = GameProgress.Current;
            Assert.AreEqual(0, progress.CompletedWingCount("ch1"), "BoxOnly is new: wing A is not complete");
            Assert.IsTrue(progress.IsFinaleUnlocked("ch1"), "reached under the old one-wing rule");
            Assert.IsTrue(progress.IsLevelUnlocked(Finale));
            Assert.AreEqual(Finale, progress.CurrentLevel);
        }

        [Test]
        public void CompletedOldChapterOne_StaysCompleted_AndOpensEveryMergedLevel()
        {
            GameProgress progress = Load("Level_C3_T1_FirstCrease", new[] { "ch1" }, OldChapterOne());
            Assert.IsTrue(progress.IsChapterCompleted("ch1"));
            foreach (string level in Chapters.ById("ch1").Levels) Assert.IsTrue(progress.IsLevelUnlocked(level), level);
            Assert.AreEqual("Level_C3_T1_FirstCrease", progress.CurrentLevel);
        }

        [Test]
        public void Migration_IsIdempotent_AndPersistsAfterTheNextSave()
        {
            GameProgress progress = Load("Level_C2_C2_DoubleBack", new[] { "ch1" },
                OldChapterOne().Concat(new[] { "Level_C2_C1_Conveyor", "Level_C2_C2_DoubleBack" }).ToArray());
            Assert.AreEqual(Conveyor, progress.CurrentLevel);
            progress.MarkReached(progress.CurrentLevel);
            GameProgress.Reload();
            progress = GameProgress.Current;
            Assert.AreEqual(1, progress.Levels.Count(r => r.levelId == Conveyor));
            Assert.IsTrue(progress.IsCompleted(Conveyor));
            Assert.AreEqual(Conveyor, progress.CurrentLevel);
            StringAssert.Contains(Conveyor, File.ReadAllText(m_Path));
        }

        [Test]
        public void OldSaveThatCompletedRecursion_GetsTheInsertedLevelsCompleted_AndOpensTheWings()
        {
            GameProgress progress = Load("Level_C1_B1_BurnTheBridge", Array.Empty<string>(), OldTeaching);
            ChapterInfo ch1 = Chapters.ById("ch1");
            foreach (string id in GameProgress.InsertedLevels)
            {
                Assert.AreSame(ch1, Chapters.Of(id), id);
                Assert.IsTrue(progress.IsCompleted(id), id);
                Assert.AreEqual(1, progress.Record(id).completions, id);
                Assert.AreEqual(0f, progress.Record(id).bestSeconds, id + ": no time was played");
            }
            Assert.AreEqual(ch1.Teaching[ch1.Teaching.Count - 1], GameProgress.InsertedLevels[GameProgress.InsertedLevels.Length - 1],
                "the last inserted level is the one that opens the wing selection");
            foreach (WingInfo wing in ch1.Wings) Assert.IsTrue(progress.IsLevelUnlocked(wing.Levels[0]), wing.Levels[0]);
            Assert.AreEqual("Level_C1_B1_BurnTheBridge", progress.CurrentLevel);
            // Idempotent: the next save and load add nothing.
            progress.MarkReached(progress.CurrentLevel);
            GameProgress.Reload();
            foreach (string id in GameProgress.InsertedLevels) Assert.AreEqual(1, GameProgress.Current.Levels.Count(r => r.levelId == id), id);
        }

        [Test]
        public void OldSaveBeforeRecursion_GetsNoInsertedLevels()
        {
            GameProgress progress = Load("Level_05_Recursion", Array.Empty<string>(), OldTeaching.Take(4).ToArray());
            foreach (string id in GameProgress.InsertedLevels) Assert.IsNull(progress.Record(id), id);
            Assert.IsFalse(progress.IsLevelUnlocked(Chapters.ById("ch1").Wings[0].Levels[0]));
        }

        [Test]
        public void SixteenLevelSave_ThatPlayedTheNewLevels_IsNotTouched()
        {
            // A player on the new table reached 1-02 and 1-07 before 05; 1-09 (Penrose) is still to play.
            GameProgress progress = Load("Level_C1M_09_Penrose", Array.Empty<string>(),
                OldTeaching.Concat(new[] { "Level_C1M_02_ShedHall", Parcel, "Level_C1M_07_WayBack" }).ToArray());
            Assert.IsFalse(progress.IsCompleted("Level_C1M_09_Penrose"));
            Assert.IsNull(progress.Record("Level_C1M_09_Penrose"));
            Assert.IsFalse(progress.IsLevelUnlocked(Chapters.ById("ch1").Wings[0].Levels[0]), "the wings wait for 1-09");
            Assert.AreEqual("Level_C1M_09_Penrose", progress.CurrentLevel);
        }

        [Test]
        public void TableThatStillHasChapterTwo_MigratesNothing()
        {
            Chapters.OverrideForTests("{\"chapters\":[" +
                "{\"id\":\"ch1\",\"titleKey\":\"chapter.ch1.title\",\"subtitleKey\":\"chapter.ch1.subtitle\",\"style\":\"Art_v2\",\"levels\":[\"Level_01_Entry\"]}," +
                "{\"id\":\"ch2\",\"titleKey\":\"chapter.ch2.title\",\"subtitleKey\":\"chapter.ch2.subtitle\",\"style\":\"Art_v2\",\"levels\":[\"Level_C2_T1_Parcel\",\"Level_C2_T3_Handoff\"]}]}");
            GameProgress progress = Load("Level_C2_T3_Handoff", new[] { "ch1" }, "Level_01_Entry", "Level_C2_T1_Parcel");
            Assert.AreEqual("Level_C2_T3_Handoff", progress.CurrentLevel);
            Assert.IsNull(progress.Record(Parcel));
        }
    }
}
