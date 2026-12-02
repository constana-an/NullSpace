using System;
using System.IO;
using NullSpace.Core;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>itch play-test releases: build version stamp, update check parsing / ordering, save backups.</summary>
    public class ReleaseUpdateTests
    {
        string m_Path;

        [SetUp]
        public void SetUp()
        {
            m_Path = Path.Combine(Path.GetTempPath(), $"nullspace-release-{Guid.NewGuid():N}.json");
            GameProgress.FilePathOverride = m_Path;
            GameProgress.Reload();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (string p in new[] { m_Path, m_Path + SafeFile.TempSuffix, m_Path + GameProgress.BackupSuffix,
                         m_Path + GameProgress.CorruptSuffix })
                if (File.Exists(p)) File.Delete(p);
            GameProgress.FilePathOverride = null;
            GameProgress.Reload();
        }

        [Test]
        public void StampVersion_IsFixedWidthUtcDateThenCommit()
        {
            var utc = new DateTime(2026, 12, 1, 9, 5, 0, DateTimeKind.Utc);
            Assert.AreEqual("2026.12.01.0905-7dcf40c1", BuildScript.StampVersion(utc, "7dcf40c1", dirty: false));
            Assert.AreEqual("2026.12.01.0905-7dcf40c1-dirty", BuildScript.StampVersion(utc, "7dcf40c1", dirty: true));
            Assert.AreEqual("2026.12.01.0905-nogit", BuildScript.StampVersion(utc, null, dirty: false));
        }

        [Test]
        public void VersionFile_SitsBesideWhatGetsPushed()
        {
            Assert.AreEqual(Path.Combine("Builds/Windows", "version.txt"),
                BuildScript.VersionFilePath(BuildScript.WindowsOutputPath, windows: true));
            Assert.AreEqual(Path.Combine("Builds/macOS", "version.txt"),
                BuildScript.VersionFilePath(BuildScript.MacOutputPath, windows: false));
        }

        [Test]
        public void IsNewer_OrdersByDateStamp_IgnoresCommitAndForeignVersions()
        {
            Assert.IsTrue(UpdateCheck.IsNewer("2026.12.02.0100-aaaa", "2026.12.01.2359-bbbb-dirty"));
            Assert.IsFalse(UpdateCheck.IsNewer("2026.12.01.0905-aaaa", "2026.12.01.0905-bbbb"));
            Assert.IsFalse(UpdateCheck.IsNewer("2026.11.30.0905-aaaa", "2026.12.01.0905-bbbb"));
            Assert.IsTrue(UpdateCheck.IsNewer("2026.12.02.0100", "2026.12.01.0905-bbbb"));
            // The project's own 0.1.0 (Editor / hand builds) and garbage are never compared.
            Assert.IsFalse(UpdateCheck.IsNewer("2026.12.02.0100-aaaa", "0.1.0"));
            Assert.IsFalse(UpdateCheck.IsNewer("0.2.0", "2026.12.01.0905-bbbb"));
            Assert.IsFalse(UpdateCheck.IsNewer(null, "2026.12.01.0905-bbbb"));
            Assert.IsFalse(UpdateCheck.IsNewer("2026.12.02.01000-aaaa", "2026.12.01.0905-bbbb"));
            Assert.IsFalse(UpdateCheck.IsNewer("2026-12-02.0100-aaaa", "2026.12.01.0905-bbbb"));
        }

        [Test]
        public void ParseLatest_ReadsItchWharfReply()
        {
            Assert.AreEqual("2026.12.02.0100-aaaa", UpdateCheck.ParseLatest("{\"latest\":\"2026.12.02.0100-aaaa\"}"));
            Assert.IsNull(UpdateCheck.ParseLatest("{\"errors\":[\"invalid target\"]}"));
            Assert.IsNull(UpdateCheck.ParseLatest("<html>"));
            Assert.IsNull(UpdateCheck.ParseLatest(""));
        }

        [Test]
        public void LatestUrl_EscapesTargetAndChannel()
        {
            Assert.AreEqual("https://itch.io/api/1/x/wharf/latest?target=me%2Fnull-space&channel_name=windows",
                UpdateCheck.LatestUrl(" me/null-space ", "windows"));
        }

        [Test]
        public void ShippedConfig_ParsesAndChannelsMapByPlatform()
        {
            UpdateCheck.Config config = UpdateCheck.LoadConfig();
            Assert.IsNotNull(config);
            Assert.AreEqual("windows", UpdateCheck.ChannelFor(config, RuntimePlatform.WindowsPlayer),
                "publish_itch.sh pushes windowsChannel; keep the shipped default");
            Assert.IsNull(UpdateCheck.ChannelFor(new UpdateCheck.Config { macChannel = " " }, RuntimePlatform.OSXPlayer));
            Assert.IsNull(UpdateCheck.ChannelFor(config, RuntimePlatform.LinuxPlayer));
            Assert.IsFalse(UpdateCheck.ShouldRun(config), "never in the Editor");
        }

        [Test]
        public void Save_KeepsThePreviousGoodSaveAsBackup()
        {
            GameProgress.Current.MarkReached("Level_01_Entry");
            Assert.IsFalse(File.Exists(m_Path + GameProgress.BackupSuffix), "first save: nothing to back up yet");
            GameProgress.Current.MarkReached("Level_02_Rotation");
            StringAssert.Contains("Level_01_Entry", File.ReadAllText(m_Path + GameProgress.BackupSuffix));
            StringAssert.DoesNotContain("Level_02_Rotation", File.ReadAllText(m_Path + GameProgress.BackupSuffix));
        }

        [Test]
        public void CorruptSave_IsKeptAside_AndTheBackupIsLoaded()
        {
            GameProgress.Current.MarkReached("Level_01_Entry");
            GameProgress.Current.MarkReached("Level_02_Rotation");
            File.WriteAllText(m_Path, "{ this is not json");
            GameProgress.Reload();
            LogAssert.Expect(LogType.Warning, new System.Text.RegularExpressions.Regex(@"Restored progress from .*\.bak"));
            Assert.AreEqual("Level_01_Entry", GameProgress.Current.CurrentLevel);
            Assert.AreEqual("{ this is not json", File.ReadAllText(m_Path + GameProgress.CorruptSuffix));

            // The next save must not copy the corrupt file over the good backup.
            GameProgress.Current.MarkReached("Level_03_Connection");
            StringAssert.Contains("Level_01_Entry", File.ReadAllText(m_Path + GameProgress.BackupSuffix));
            GameProgress.Reload();
            Assert.AreEqual("Level_03_Connection", GameProgress.Current.CurrentLevel);
        }

        [Test]
        public void DeletedSave_StartsFresh_EvenWithABackupLeftOver()
        {
            GameProgress.Current.MarkReached("Level_01_Entry");
            GameProgress.Current.MarkReached("Level_02_Rotation");
            File.Delete(m_Path);
            GameProgress.Reload();
            Assert.IsNull(GameProgress.Current.Record("Level_01_Entry"));
        }
    }
}
