using System;
using System.IO;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class GameProgressMovesTests
    {
        const string Level = "Level_01_Entry";
        string m_Path;

        [SetUp]
        public void SetUp()
        {
            GameSettings.ResetToDefaults(includeComfort: false);
            m_Path = Path.Combine(Path.GetTempPath(), $"nullspace-moves-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Path;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(m_Path)) File.Delete(m_Path);
            GameProgress.FilePathOverride = null;
            GameProgress.Reload();
        }

        [Test]
        public void MissingNestedMoves_InAnOldSaveLoadsAsUnknown_AndSurvivesSave()
        {
            // Exercise the actual JsonUtility loading path, not just the C# initializer.
            File.WriteAllText(m_Path, "{\"version\":1,\"currentLevel\":\"" + Level
                + "\",\"levels\":[{\"levelId\":\"" + Level + "\",\"completed\":true,\"completions\":2,\"bestSeconds\":12}]}");
            Assert.AreEqual(-1, GameProgress.Current.Record(Level).bestMoves);
            Assert.AreEqual(12f, GameProgress.Current.Record(Level).bestSeconds);
            GameProgress.Current.MarkReached(Level);
            GameProgress.Reload();
            Assert.AreEqual(-1, GameProgress.Current.Record(Level).bestMoves);
            GameProgress.Current.MarkCompleted(Level, 20f, 3);
            Assert.AreEqual(3, GameProgress.Current.Record(Level).bestMoves);
            Assert.AreEqual(12f, GameProgress.Current.Record(Level).bestSeconds);
        }

        [Test]
        public void TimeAndMovesKeepIndependentMinima_ZeroSurvivesReload_AndTiesCountOnce()
        {
            GameProgress progress = GameProgress.Current;
            progress.MarkCompleted(Level, 20f, 4);
            progress.MarkCompleted(Level, 10f, 6);
            Assert.AreEqual(10f, progress.Record(Level).bestSeconds);
            Assert.AreEqual(4, progress.Record(Level).bestMoves);
            progress.MarkCompleted(Level, 30f, 0);
            progress.MarkCompleted(Level, 40f); // old callers must never erase a known count
            progress.MarkCompleted(Level, 10f, 0);
            GameProgress.Reload();
            GameProgress.LevelRecord record = GameProgress.Current.Record(Level);
            Assert.AreEqual(10f, record.bestSeconds);
            Assert.AreEqual(0, record.bestMoves);
            Assert.AreEqual(5, record.completions);
        }

        [Test]
        public void LegacyCompletionOverload_LeavesMovesUnknown()
        {
            GameProgress.Current.MarkCompleted(Level, 5f);
            GameProgress.Reload();
            Assert.AreEqual(-1, GameProgress.Current.Record(Level).bestMoves);
            GameProgress.Current.MarkReached("Level_02_Rotation");
            Assert.AreEqual(-1, GameProgress.Current.Record("Level_02_Rotation").bestMoves);
        }
    }
}
