using System;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    /// <summary>Data and flow rules: sequence level JSON, abilities, progress save, build order.</summary>
    public class LevelFlowDataTests
    {
        static LevelLayout Load(string levelId) =>
            LevelLayout.FromJson(File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/{levelId}.json"));

        string m_Path;

        [SetUp]
        public void SetUp()
        {
            m_Path = Path.Combine(Path.GetTempPath(), $"nullspace-progress-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Path;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            if (File.Exists(m_Path)) File.Delete(m_Path);
            File.Delete(m_Path + GameProgress.BackupSuffix);
            CheckpointStore.Clear();
            GameProgress.FilePathOverride = null;
            GameProgress.Reload();
        }

        [Test]
        public void Progress_ReadStatusDistinguishesMissingCorruptAndRecovered()
        {
            Assert.AreEqual(GameProgress.ReadResult.New, GameProgress.Load().Source);
            try
            {
                File.WriteAllText(m_Path, "{broken");
                Assert.AreEqual(GameProgress.ReadResult.Unreadable, GameProgress.Load().Source);
                GameProgress.Current.MarkReached(LevelSequence.First);
                Assert.AreEqual(GameProgress.ReadResult.Loaded, GameProgress.Load().Source);
                GameProgress.Current.MarkReached(LevelSequence.Levels[1]);
                File.WriteAllText(m_Path, "{broken");
                var recovered = GameProgress.Load();
                Assert.AreEqual(GameProgress.ReadResult.Backup, recovered.Source);
                Assert.AreEqual(LevelSequence.First, recovered.CurrentLevel);
            }
            finally
            {
                File.Delete(m_Path + GameProgress.CorruptSuffix);
                File.Delete(m_Path + GameProgress.BackupSuffix);
            }
        }

        [Test]
        public void Retry_PreservesOldSaveAndCommitsCompletionOnce_WithoutCrossingProfiles()
        {
            GameProgress.Current.MarkReached(LevelSequence.First);
            var original = File.ReadAllText(m_Path);
            var next = LevelSequence.Next(LevelSequence.First);
            var progress = GameProgress.Current;
            Directory.CreateDirectory(m_Path + ".tmp");
            try
            {
                progress.MarkCompleted(LevelSequence.First, 12.3f, 2);
                Assert.IsTrue(progress.WriteFailed);
                Assert.AreEqual(original, File.ReadAllText(m_Path));
                GameProgress.RefreshForMenu();
                Assert.AreSame(progress, GameProgress.Current);
                GameProgress.FilePathOverride = m_Path + ".other";
                Assert.IsFalse(progress.RetrySave());
                Assert.IsFalse(File.Exists(GameProgress.FilePath));
            }
            finally
            {
                GameProgress.FilePathOverride = m_Path;
                Directory.Delete(m_Path + ".tmp");
            }
            Assert.IsTrue(progress.RetrySave());
            Assert.IsTrue(progress.RetrySave());
            GameProgress.Reload();
            Assert.AreEqual(1, GameProgress.Current.Record(LevelSequence.First).completions);
            Assert.AreEqual(next, GameProgress.Current.CurrentLevel);
            Assert.AreEqual(original, File.ReadAllText(m_Path + GameProgress.BackupSuffix));
        }

        [Test]
        public void CheckpointRetry_RetainsLatestFailedSnapshotUntilSuccessOrClear()
        {
            string temp = CheckpointStore.FilePath + ".tmp";
            Assert.IsTrue(CheckpointStore.Save("old"));
            Directory.CreateDirectory(temp);
            try
            {
                Assert.IsFalse(CheckpointStore.Save("first"));
                Assert.IsFalse(CheckpointStore.Save("second"));
                Assert.IsFalse(CheckpointStore.Retry());
                Assert.AreEqual("old", File.ReadAllText(CheckpointStore.FilePath));
            }
            finally { Directory.Delete(temp); }
            Assert.IsTrue(CheckpointStore.Retry());
            Assert.AreEqual("second", File.ReadAllText(CheckpointStore.FilePath));
            CheckpointStore.Clear();
            Assert.IsTrue(CheckpointStore.Retry());
            Assert.IsFalse(CheckpointStore.Exists);
        }

        [Test]
        public void FailedWrites_OnlyClearOnSuccessfulRetryForTheirOwnFile()
        {
            var progress = GameProgress.Current;
            string cp = CheckpointStore.FilePath;
            Directory.CreateDirectory(m_Path);
            Directory.CreateDirectory(cp);
            try
            {
                progress.MarkReached(LevelSequence.First);
                Assert.IsTrue(progress.WriteFailed);
                Assert.IsFalse(CheckpointStore.Save("{}"));
                Assert.IsTrue(CheckpointStore.WriteFailed);
                Directory.Delete(m_Path);
                progress.MarkReached(LevelSequence.First);
                Assert.IsFalse(progress.WriteFailed);
                Assert.IsTrue(CheckpointStore.WriteFailed);
                Directory.Delete(cp);
                Assert.IsTrue(CheckpointStore.Save("{}"));
                Assert.IsFalse(CheckpointStore.WriteFailed);
            }
            finally
            {
                if (Directory.Exists(m_Path)) Directory.Delete(m_Path);
                if (Directory.Exists(cp)) Directory.Delete(cp);
                File.Delete(m_Path + ".tmp");
                CheckpointStore.Clear();
            }
        }

        [Test]
        public void EverySequenceLevel_HasJson_AName_AndAGoal()
        {
            foreach (string id in LevelSequence.Levels)
            {
                if (id == TideCampaign.LevelId)
                {
                    Assert.IsTrue(File.Exists(TideCampaign.ScenePath));
                    Assert.IsTrue(UiText.Has("level." + id));
                    Assert.IsTrue(LevelPars.TryGetPar(id, out var target) && target > 0);
                    continue;
                }
                if (id == OperaSanctuaryProgress.Street)
                {
                    Assert.IsTrue(File.Exists(OperaFinaleLook.StreetScene));
                    Assert.IsTrue(UiText.Has("level." + id));
                    continue; // The authored goal is exercised in ParadoxSanctuaryPlayTests.
                }
                LevelLayout level = Load(id);
                Assert.AreEqual(id, level.levelId);
                Assert.IsTrue(level.HasGoal, $"{id} has a goal");
                Assert.IsTrue(UiText.Has("level." + id), $"{id} has a display name key");
            }
        }

        [TestCase("Level_01_Entry", true, false, false)]
        [TestCase("Level_02_Rotation", true, true, false)]
        [TestCase("Level_03_Connection", true, false, true)]
        [TestCase("Level_04_Gravity", true, true, false)]
        [TestCase("Level_05_Recursion", true, false, true)]
        [TestCase("Level_C1M_02_ShedHall", true, false, false)]
        [TestCase("Level_C1M_09_Penrose", true, false, false)]
        public void Abilities_FollowTheLevelTable(string id, bool scan, bool rotate, bool connect)
        {
            LevelAbilities a = Load(id).abilities;
            Assert.AreEqual(scan, a.scan);
            Assert.AreEqual(rotate, a.rotate);
            Assert.AreEqual(connect, a.connect);
        }

        [Test]
        public void MissingAbilitiesAndHints_MeanEverythingEnabled_AndThePrototypeHints()
        {
            LevelLayout prototype = Load("Prototype_01");
            Assert.IsTrue(prototype.abilities.scan && prototype.abilities.rotate && prototype.abilities.connect);
            Assert.AreEqual(0, prototype.hints.Count);
            var info = new GameObject("info").AddComponent<LevelInfo>();
            try
            {
                Assert.AreEqual(new[] { HintTrigger.LevelStart, HintTrigger.DoorSpotted }, info.Hints.Select(h => h.Trigger).ToArray());
                Assert.IsTrue(LevelInfo.IsAllowed(null, PlayerVerb.Rotate), "no LevelInfo = allowed");
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(info.gameObject);
            }
        }

        [Test]
        public void HintForADisabledVerb_IsRejected()
        {
            string json = File.ReadAllText($"{LevelSceneGenerator.LevelsFolder}/Level_01_Entry.json")
                .Replace("\"show\": \"Scan\"", "\"show\": \"Rotate\"");
            Assert.Throws<FormatException>(() => LevelLayout.FromJson(json));
        }

        [Test]
        public void Level01_TwoCorridors_FourAlignedWindowPairs_A02Sealed()
        {
            LevelLayout level = Load("Level_01_Entry");
            RoomLayout a = level.rooms.Single(r => r.roomId == "Room_A"), b = level.rooms.Single(r => r.roomId == "Room_B");
            Assert.AreEqual(new Vector3(4f, 4f, 20f), a.size);
            Assert.AreEqual(new Vector3(-2.5f, 0f, 0f), a.position);
            Assert.AreEqual(new Vector3(2.5f, 0f, 0f), b.position);
            CollectionAssert.AreEqual(new[] { -8f, -3f, 2f, 7f }, a.windows.Select(w => w.offset).ToArray());
            CollectionAssert.AreEqual(a.windows.Select(w => w.offset).ToArray(), b.windows.Select(w => w.offset).ToArray());
            Assert.IsTrue(a.windows.All(w => w.Side == WallSide.East && w.elevation == 0.8f && w.width == 3f && w.height == 2f));
            Assert.IsTrue(b.windows.All(w => w.Side == WallSide.West));
            Assert.AreEqual(1, level.connections.Count);
            Assert.AreEqual("Socket_A_01", level.connections[0].a);
            Assert.AreEqual("Socket_B_01", level.connections[0].b);
            Assert.IsTrue(level.rooms.SelectMany(r => r.doors).All(d => !d.IsReconfigurable), "01 has no red doors");
            Assert.AreEqual(new Vector3(-2.5f, 0f, -8f), level.playerSpawn.position);
        }

        [Test]
        public void Level02_RotatableCube_R02FixedCeilingHatchAlreadyLinkedToX()
        {
            LevelLayout level = Load("Level_02_Rotation");
            RoomLayout r = level.rooms.Single(x => x.roomId == "Room_R");
            Assert.IsTrue(r.IsRotatable);
            Assert.AreEqual(RotationAxis.X, r.rotation.Axis);
            Assert.AreEqual(new Vector3(0f, 0f, 16f), r.position);
            DoorLayout r02 = r.doors.Single(d => d.socketId == "Socket_R_02");
            Assert.AreEqual(WallSide.Ceiling, r02.Side);
            Assert.AreEqual(2.75f, r02.offsetZ);
            Assert.IsFalse(r02.IsReconfigurable);
            Assert.IsTrue(level.connections.Any(c => c.a == "Socket_R_02" && c.b == "Socket_X_01"));
            Assert.IsTrue(level.connections.Any(c => c.a == "Socket_A_01" && c.b == "Socket_R_01"));
        }

        [Test]
        public void Level03_FourRedDoors_NoLinks_WindowsAsDesigned()
        {
            LevelLayout level = Load("Level_03_Connection");
            Assert.AreEqual(0, level.connections.Count);
            var doors = level.rooms.SelectMany(r => r.doors).ToList();
            Assert.AreEqual(4, doors.Count);
            Assert.IsTrue(doors.All(d => d.IsReconfigurable));
            Assert.AreEqual(WallSide.North, doors.Single(d => d.socketId == "Socket_H_01").Side);
            Assert.AreEqual(WallSide.East, doors.Single(d => d.socketId == "Socket_L_01").Side);
            Assert.AreEqual(WallSide.West, doors.Single(d => d.socketId == "Socket_D_01").Side);
            Assert.AreEqual(WallSide.North, doors.Single(d => d.socketId == "Socket_X_01").Side);
            WallSide[] Windows(string id) => level.rooms.Single(r => r.roomId == id).windows.Select(w => w.Side).OrderBy(s => s).ToArray();
            CollectionAssert.AreEquivalent(new[] { WallSide.East, WallSide.West }, Windows("Room_H"));
            CollectionAssert.AreEquivalent(new[] { WallSide.West, WallSide.North }, Windows("Room_L"));
            CollectionAssert.AreEquivalent(new[] { WallSide.South }, Windows("Room_X"));
            CollectionAssert.AreEquivalent(new[] { WallSide.East }, Windows("Room_D"));
        }

        [Test]
        public void Progress_ReachCompleteAndUnlock_SurviveAReload()
        {
            GameProgress p = GameProgress.Current;
            Assert.IsFalse(p.HasContinue);
            Assert.IsTrue(p.IsUnlocked("Level_01_Entry"));
            Assert.IsFalse(p.IsUnlocked("Level_02_Rotation"));
            Assert.IsFalse(p.IsUnlocked("Prototype_01"), "not in the sequence");

            p.MarkReached("Level_01_Entry");
            p.MarkCompleted("Level_01_Entry", 95f);
            p.MarkCompleted("Level_01_Entry", 120f);
            p.MarkReached("Prototype_01"); // ignored

            GameProgress.Reload();
            GameProgress q = GameProgress.Current;
            Assert.AreNotSame(p, q);
            Assert.AreEqual("Level_C1M_02_ShedHall", q.CurrentLevel, "Continue moves on after a completion (16-level chapter: 1-02 BIGGER INSIDE)");
            Assert.IsTrue(q.IsCompleted("Level_01_Entry"));
            Assert.AreEqual(2, q.Record("Level_01_Entry").completions);
            Assert.AreEqual(95f, q.Record("Level_01_Entry").bestSeconds, "best time kept");
            Assert.IsTrue(q.IsUnlocked("Level_C1M_02_ShedHall"));
            Assert.IsFalse(q.IsUnlocked("Level_02_Rotation"));
            Assert.IsFalse(q.IsUnlocked("Level_03_Connection"));

            q.MarkCompleted("Level_03_Connection", 10f);
            GameProgress.Reload();
            Assert.AreEqual("Level_04_Gravity", GameProgress.Current.CurrentLevel, "03 unlocks 04 for Continue");
            Assert.IsTrue(GameProgress.Current.IsUnlocked("Level_04_Gravity"));
            GameProgress.Current.MarkCompleted("Level_04_Gravity", 12f);
            GameProgress.Reload();
            Assert.AreEqual("Level_C1M_05_Parcel", GameProgress.Current.CurrentLevel, "04 unlocks 1-05 PARCEL for Continue");
            Assert.IsFalse(GameProgress.Current.IsUnlocked("Level_05_Recursion"));
            GameProgress.Current.MarkCompleted("Level_C1M_05_Parcel", 14f);
            GameProgress.Reload();
            Assert.AreEqual("Level_C1M_07_WayBack", GameProgress.Current.CurrentLevel, "PARCEL unlocks 1-07 THE WAY BACK");
            Assert.IsFalse(GameProgress.Current.IsUnlocked("Level_05_Recursion"));
            GameProgress.Current.MarkCompleted("Level_C1M_07_WayBack", 14f);
            GameProgress.Reload();
            Assert.AreEqual("Level_05_Recursion", GameProgress.Current.CurrentLevel, "THE WAY BACK unlocks 05 for Continue");
            Assert.IsTrue(GameProgress.Current.IsUnlocked("Level_05_Recursion"));
            Assert.IsFalse(GameProgress.Current.IsCompleted("Level_05_Recursion"));
            GameProgress.Current.MarkCompleted("Level_05_Recursion", 15f);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted("Level_05_Recursion"));
            Assert.AreEqual("Level_C1M_09_Penrose", GameProgress.Current.CurrentLevel, "05 unlocks 1-09 PENROSE STAIRS");
            GameProgress.Current.MarkCompleted("Level_C1M_09_Penrose", 15f);
            GameProgress.Reload();
            ChapterInfo chapter = Chapters.Of("Level_05_Recursion");
            WingInfo wingB = chapter.Wings.Single(w => w.Id == "w_b");
            Assert.AreEqual("Level_C1M_09_Penrose", GameProgress.Current.CurrentLevel,
                "teaching end keeps Continue here until a wing is chosen");
            Assert.IsNull(Chapters.NextLevel("Level_C1M_09_Penrose"));
            Assert.IsTrue(Chapters.NeedsWingSelect("Level_C1M_09_Penrose"));
            Assert.IsTrue(GameProgress.Current.IsUnlocked(wingB.Levels[0]));
            Assert.IsFalse(GameProgress.Current.IsUnlocked(wingB.Levels[1]));
            Assert.IsFalse(GameProgress.Current.IsUnlocked(chapter.Finale));
            GameProgress.Current.MarkReached(wingB.Levels[0]);
            GameProgress.Reload();
            Assert.AreEqual(wingB.Levels[0], GameProgress.Current.CurrentLevel);
            GameProgress.Current.MarkCompleted(wingB.Levels[0], 16f);
            GameProgress.Reload();
            Assert.AreEqual(Chapters.NextLevel(wingB.Levels[0]), GameProgress.Current.CurrentLevel);
            Assert.IsTrue(GameProgress.Current.IsUnlocked(wingB.Levels[1]));
            Assert.IsFalse(GameProgress.Current.IsUnlocked(chapter.Finale));
            GameProgress.Current.MarkCompleted(wingB.Levels[1], 17f);
            GameProgress.Reload();
            Assert.AreEqual(wingB.Levels[1], GameProgress.Current.CurrentLevel, "wing end waits for selection");
            Assert.IsTrue(GameProgress.Current.IsWingCompleted(chapter.Id, wingB.Id));
            Assert.IsFalse(GameProgress.Current.IsUnlocked(chapter.Finale), "merged chapter: two wings of three");
            WingInfo wingC = chapter.Wings.Single(w => w.Id == "w_c");
            Assert.IsTrue(GameProgress.Current.IsUnlocked(wingC.Levels[0]));
            GameProgress.Current.MarkCompleted(wingC.Levels[0], 19f);
            GameProgress.Reload();
            Assert.IsFalse(GameProgress.Current.IsWingCompleted(chapter.Id, wingC.Id), "wing C has two levels (2026-12-04)");
            Assert.IsFalse(GameProgress.Current.IsUnlocked(chapter.Finale));
            GameProgress.Current.MarkCompleted(wingC.Levels[1], 19f);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsWingCompleted(chapter.Id, wingC.Id));
            Assert.IsTrue(GameProgress.Current.IsUnlocked(chapter.Finale));
            Assert.IsFalse(GameProgress.Current.IsCompleted(chapter.Finale));
            GameProgress.Current.MarkReached(chapter.Finale);
            GameProgress.Current.MarkCompleted(chapter.Finale, 18f);
            GameProgress.Reload();
            // The chapter's last level (not the global sequence's: ch2 follows since 2026-11-11).
            string last = chapter.FinaleLevels[chapter.FinaleLevels.Count - 1];
            Assert.IsTrue(GameProgress.Current.IsCompleted(last));
            Assert.AreEqual(last, GameProgress.Current.CurrentLevel, "chapter's last level: Continue stays on it");
        }

        [Test]
        public void Progress_CorruptFile_StartsFresh()
        {
            File.WriteAllText(m_Path, "{ not json");
            UnityEngine.TestTools.LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex("Could not read"));
            GameProgress.Reload();
            Assert.IsFalse(GameProgress.Current.HasContinue);
        }

        [Test]
        public void BuildOrder_MainMenuFirst_ThenTheSequence_ThenEverythingElse()
        {
            string S(string id) => $"{LevelSceneGenerator.ScenesFolder}/{id}.unity";
            var sequence = LevelSequence.Levels.Select(id => id == TideCampaign.LevelId ? TideCampaign.ScenePath : id == OperaSanctuaryProgress.Street ? OperaFinaleLook.StreetScene : S(id)).ToArray();
            var order = LevelSceneGenerator.BuildOrder(sequence.Reverse().Concat(new[]
            {
                S("Prototype_01"), S("Sandbox_Greybox_01"), S(LevelSequence.MainMenuScene),
            }));
            CollectionAssert.AreEqual(new[] { S(LevelSequence.MainMenuScene) }.Concat(sequence)
                .Concat(new[] { S("Prototype_01"), S("Sandbox_Greybox_01") }), order);
        }

        [Test]
        public void Sequence_NextAndNumbers()
        {
            Assert.AreEqual("Level_C1M_02_ShedHall", LevelSequence.Next("Level_01_Entry"));
            Assert.AreEqual("Level_02_Rotation", LevelSequence.Next("Level_C1M_02_ShedHall"));
            Assert.AreEqual("Level_04_Gravity", LevelSequence.Next("Level_03_Connection"));
            // 2026-12-02 merge: 1-05 PARCEL sits between 04 and 05; 2026-12-04: 16 levels (Impossible_Spaces §6.1)
            Assert.AreEqual("Level_C1M_05_Parcel", LevelSequence.Next("Level_04_Gravity"));
            Assert.AreEqual("Level_C1M_07_WayBack", LevelSequence.Next("Level_C1M_05_Parcel"));
            Assert.AreEqual("Level_05_Recursion", LevelSequence.Next("Level_C1M_07_WayBack"));
            Assert.AreEqual("Level_C1M_09_Penrose", LevelSequence.Next("Level_05_Recursion"));
            ChapterInfo chapter = Chapters.Of("Level_05_Recursion");
            WingInfo wingB = chapter.Wings.Single(w => w.Id == "w_b");
            Assert.AreEqual("Level_C1_B1_BurnTheBridge", LevelSequence.Next("Level_C1M_09_Penrose"));
            CollectionAssert.AreEqual(chapter.Teaching.Concat(chapter.Wings.SelectMany(w => w.Levels))
                .Concat(new[] { chapter.Finale }), chapter.Levels);
            CollectionAssert.AreEqual(Chapters.All.Where(c => c.IsPlayable).SelectMany(c => c.Levels), LevelSequence.Levels);
            Assert.AreEqual(wingB.Levels[1], LevelSequence.Next(wingB.Levels[0]));
            Assert.AreEqual(chapter.Wings[2].Levels[0], LevelSequence.Next(wingB.Levels[1]), "flat order: wing B, then wing C");
            Assert.AreEqual(chapter.Finale, LevelSequence.Next(chapter.Wings[2].Levels.Last()));
            Assert.AreEqual("1-F", LevelSequence.DisplayNumber(chapter.Finale));
            Assert.IsNull(LevelSequence.Next("Prototype_01"));
            Assert.AreEqual("04", LevelSequence.Number("Level_03_Connection"));
            Assert.AreEqual("05", LevelSequence.Number("Level_04_Gravity"));
            Assert.AreEqual("06", LevelSequence.Number("Level_C1M_05_Parcel"));
            Assert.AreEqual("08", LevelSequence.Number("Level_05_Recursion"));
            Assert.IsFalse(LevelSequence.IsLast("Level_03_Connection"));
            Assert.IsFalse(LevelSequence.IsLast("Level_04_Gravity"));
            for (int i = 0; i < LevelSequence.Levels.Count; i++)
            {
                string level = LevelSequence.Levels[i];
                bool last = i == LevelSequence.Levels.Count - 1;
                Assert.AreEqual(last ? null : LevelSequence.Levels[i + 1], LevelSequence.Next(level), level);
                Assert.AreEqual((i + 1).ToString("00"), LevelSequence.Number(level), level);
                Assert.AreEqual(last, LevelSequence.IsLast(level), level);
            }
        }
    }
}
