using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class GameSettingsAudioTests
    {
        [SetUp]
        public void SetUp() => GameSettings.ResetToDefaults(includeComfort: false);

        [TearDown]
        public void TearDown() => GameSettings.ResetToDefaults(includeComfort: false);

        [Test]
        public void Defaults_MatchFrozenContract_AndUntouchedReads()
        {
            Assert.AreEqual(1f, GameSettings.DefaultMasterVolume);
            Assert.AreEqual(0.6f, GameSettings.DefaultMusicVolume);
            Assert.AreEqual(1f, GameSettings.DefaultEffectsVolume);
            AssertDefaults();
        }

        [Test]
        public void Set_ReadsBackFromPlayerPrefs_AndRaisesChanged()
        {
            int changes = 0;
            void Changed() => changes++;
            GameSettings.Changed += Changed;
            try
            {
                GameSettings.SetMasterVolume(0.23f);
                GameSettings.SetMusicVolume(0.45f);
                GameSettings.SetEffectsVolume(0.67f);
            }
            finally { GameSettings.Changed -= Changed; }
            Assert.AreEqual(3, changes);
            Assert.AreEqual(0.23f, GameSettings.MasterVolume, 1e-6f);
            Assert.AreEqual(0.45f, GameSettings.MusicVolume, 1e-6f);
            Assert.AreEqual(0.67f, GameSettings.EffectsVolume, 1e-6f);
            Assert.AreEqual(0.23f, PlayerPrefs.GetFloat("NullSpace.Settings.MasterVolume"), 1e-6f);
            Assert.AreEqual(0.45f, PlayerPrefs.GetFloat("NullSpace.Settings.MusicVolume"), 1e-6f);
            Assert.AreEqual(0.67f, PlayerPrefs.GetFloat("NullSpace.Settings.EffectsVolume"), 1e-6f);
        }

        [Test]
        public void ResetToDefaults_ClearsAllThreeOverrides()
        {
            GameSettings.SetMasterVolume(0.1f);
            GameSettings.SetMusicVolume(0.2f);
            GameSettings.SetEffectsVolume(0.3f);
            GameSettings.ResetToDefaults(includeComfort: false);
            AssertDefaults();
            Assert.IsFalse(GameSettings.HasMasterVolume);
            Assert.IsFalse(GameSettings.HasMusicVolume);
            Assert.IsFalse(GameSettings.HasEffectsVolume);
        }

        [TestCase(-0.5f, 0f)]
        [TestCase(1.5f, 1f)]
        [TestCase(0.35f, 0.35f)]
        public void Volumes_AreClampedToZeroOne(float value, float expected)
        {
            GameSettings.SetMasterVolume(value);
            GameSettings.SetMusicVolume(value);
            GameSettings.SetEffectsVolume(value);
            Assert.AreEqual(expected, GameSettings.MasterVolume, 1e-6f);
            Assert.AreEqual(expected, GameSettings.MusicVolume, 1e-6f);
            Assert.AreEqual(expected, GameSettings.EffectsVolume, 1e-6f);
        }

        static void AssertDefaults()
        {
            Assert.AreEqual(GameSettings.DefaultMasterVolume, GameSettings.MasterVolume);
            Assert.AreEqual(GameSettings.DefaultMusicVolume, GameSettings.MusicVolume);
            Assert.AreEqual(GameSettings.DefaultEffectsVolume, GameSettings.EffectsVolume);
        }
    }
}
