using System;
using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using NUnit.Framework;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public class AudioBusTests
    {
        readonly List<AudioSource> m_Sources = new List<AudioSource>();

        [SetUp]
        public void SetUp()
        {
            GameSettings.ResetToDefaults(includeComfort: false);
            AudioBus.ResetDucks();
        }

        [TearDown]
        public void TearDown()
        {
            foreach (AudioSource source in m_Sources)
            {
                AudioBus.Unregister(source);
                UnityEngine.Object.DestroyImmediate(source.gameObject);
            }
            m_Sources.Clear();
            GameSettings.ResetToDefaults(includeComfort: false);
            AudioBus.ResetDucks();
        }

        AudioSource Source(AudioBusId bus, float level)
        {
            var source = new GameObject("AudioBus test").AddComponent<AudioSource>();
            source.playOnAwake = false;
            m_Sources.Add(source);
            AudioBus.Register(source, bus, level);
            return source;
        }

        [Test]
        public void Ambience_SeparatesAtCurrentGainAndCanRejoinWithoutAffectingEffects()
        {
            var wind = Source(AudioBusId.Ambient, .5f);
            var music = Source(AudioBusId.Music, 1f);
            var cue = Source(AudioBusId.Sfx, 1f);
            GameSettings.SetMasterVolume(.8f);
            GameSettings.SetMusicVolume(.4f);
            Assert.IsTrue(GameSettings.AmbientLinked);
            GameSettings.SetAmbientLinked(false);
            GameSettings.SetMusicVolume(0f);
            Assert.AreEqual(.16f, wind.volume, .0001f);
            Assert.AreEqual(0f, music.volume);
            GameSettings.SetAmbientVolume(1.2f);
            AudioBus.SetDuck(AudioBusId.Ambient, .5f);
            Assert.AreEqual(.2f, wind.volume, .0001f);
            Assert.AreEqual(.8f, cue.volume, .0001f);
            GameSettings.SetAmbientLinked(true);
            Assert.AreEqual(0f, wind.volume);
            GameSettings.SetAmbientVolume(-1f);
            Assert.IsFalse(GameSettings.AmbientLinked);
            Assert.AreEqual(0f, GameSettings.AmbientVolume);
            GameSettings.ResetToDefaults(includeComfort: false);
            Assert.IsTrue(GameSettings.AmbientLinked);
        }

        [Test]
        public void ReadabilityAndReflectionOverrides_ResetWithSettings()
        {
            GameSettings.SetHighContrast(true);
            GameSettings.SetLongHints(true);
            GameSettings.SetAdaptiveReflections(true);
            Assert.AreEqual(4.4f, GameSettings.MessageDuration(2.2f));
            Assert.IsTrue(GameSettings.HighContrast && GameSettings.AdaptiveReflections);
            GameSettings.ResetToDefaults(includeComfort: false);
            Assert.IsFalse(GameSettings.HighContrast || GameSettings.LongHints || GameSettings.AdaptiveReflections);
            Assert.AreEqual(2.2f, GameSettings.MessageDuration(2.2f));
        }

        [TestCase(AudioBusId.Ambient, 0.3f)]
        [TestCase(AudioBusId.Music, 0.3f)]
        [TestCase(AudioBusId.Sfx, 0.8f)]
        [TestCase(AudioBusId.Ui, 0.8f)]
        public void Effective_MultipliesMasterMatchingGroupAndDuck(AudioBusId bus, float group)
        {
            GameSettings.SetMasterVolume(0.5f);
            GameSettings.SetMusicVolume(0.3f);
            GameSettings.SetEffectsVolume(0.8f);
            AudioBus.SetDuck(bus, 0.4f);
            Assert.AreEqual(0.5f * group * 0.4f, AudioBus.Effective(bus), 1e-6f);
        }

        [Test]
        public void SettingsChange_ImmediatelyRewritesEveryRegisteredSource()
        {
            foreach (AudioBusId bus in Enum.GetValues(typeof(AudioBusId)))
            {
                AudioSource source = Source(bus, 0.7f);
                Assert.AreEqual(0.7f, AudioBus.BaseVolume(source));
                Assert.AreEqual(0.7f * AudioBus.Effective(bus), source.volume, 1e-6f, "register applies now");
            }
            GameSettings.SetMasterVolume(0.5f);
            AssertVolumes(0.5f, 0.6f, 1f);
            GameSettings.SetMusicVolume(0.2f);
            AssertVolumes(0.5f, 0.2f, 1f);
            GameSettings.SetEffectsVolume(0.4f);
            AssertVolumes(0.5f, 0.2f, 0.4f);
        }

        void AssertVolumes(float master, float music, float effects)
        {
            for (int i = 0; i < m_Sources.Count; i++)
                Assert.AreEqual(0.7f * master * (i < 2 ? music : effects), m_Sources[i].volume, 1e-6f,
                    ((AudioBusId)i).ToString());
        }

        [Test]
        public void Unregister_StopsAllSubsequentVolumeWrites()
        {
            AudioSource source = Source(AudioBusId.Sfx, 0.7f);
            AudioBus.Unregister(source);
            source.volume = 0.37f;
            GameSettings.SetMasterVolume(0.2f);
            GameSettings.SetEffectsVolume(0.1f);
            AudioBus.SetDuck(AudioBusId.Sfx, 0f);
            AudioBus.ResetDucks();
            Assert.AreEqual(0.37f, source.volume, 1e-6f);
        }

        [Test]
        public void Ducks_ArePerBus_Clamped_AndResetUpdatesSources()
        {
            foreach (AudioBusId bus in Enum.GetValues(typeof(AudioBusId))) Source(bus, 0.5f);
            AudioBus.SetDuck(AudioBusId.Music, 0f);
            Assert.AreEqual(0.6f, AudioBus.Effective(AudioBusId.Ambient), 1e-6f, "duck is not shared by the music setting group");
            Assert.AreEqual(1f, AudioBus.Effective(AudioBusId.Sfx), 1e-6f);
            Assert.AreEqual(1f, AudioBus.Effective(AudioBusId.Ui), 1e-6f);
            AudioBus.ResetDucks();
            foreach (AudioBusId bus in Enum.GetValues(typeof(AudioBusId)))
            {
                float group = bus == AudioBusId.Music || bus == AudioBusId.Ambient ? 0.6f : 1f;
                AudioBus.SetDuck(bus, -1f);
                Assert.AreEqual(0f, AudioBus.Effective(bus));
                Assert.AreEqual(0f, m_Sources[(int)bus].volume);
                AudioBus.SetDuck(bus, 2f);
                Assert.AreEqual(group, AudioBus.Effective(bus), 1e-6f);
                AudioBus.SetDuck(bus, 0.25f);
                Assert.AreEqual(group * 0.25f, AudioBus.Effective(bus), 1e-6f);
                Assert.AreEqual(0.5f * group * 0.25f, m_Sources[(int)bus].volume, 1e-6f);
            }
            AudioBus.ResetDucks();
            for (int i = 0; i < m_Sources.Count; i++)
                Assert.AreEqual(0.5f * (i < 2 ? 0.6f : 1f), m_Sources[i].volume, 1e-6f);
        }
    }
}
