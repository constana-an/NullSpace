using System.Collections;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SettingsAudioPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_01_Entry";
        static MainMenuView MainMenu => Object.FindAnyObjectByType<MainMenuView>();
        static VisualElement Root(Component owner) => owner.GetComponent<UIDocument>().rootVisualElement;

        public override void Setup()
        {
            base.Setup();
            AudioBus.ResetDucks();
        }

        public override void TearDown()
        {
            try { base.TearDown(); }
            finally
            {
                GameSettings.ResetToDefaults(includeComfort: false);
                AudioBus.ResetDucks();
            }
        }

        static Slider Slider(VisualElement root, string name)
        {
            Slider slider = root.Q<Slider>("settings-" + name + "-volume");
            Assert.IsNotNull(slider, name);
            Assert.AreEqual(0f, slider.lowValue);
            Assert.AreEqual(1f, slider.highValue);
            Assert.IsTrue(slider.ClassListContains("settings-slider"));
            return slider;
        }

        // Drive the real Slider ChangeEvent path used by a drag, not SettingsView's public setter.
        static void ChangeSliders(VisualElement root, float master, float music, float effects)
        {
            Slider(root, "master").value = master;
            Slider(root, "music").value = music;
            Slider(root, "effects").value = effects;
            AssertVolumes(master, music, effects);
        }

        static void AssertVolumes(float master, float music, float effects)
        {
            Assert.AreEqual(master, GameSettings.MasterVolume, 1e-5f);
            Assert.AreEqual(music, GameSettings.MusicVolume, 1e-5f);
            Assert.AreEqual(effects, GameSettings.EffectsVolume, 1e-5f);
            Assert.AreEqual(master * music, AudioBus.Effective(AudioBusId.Music), 1e-5f);
            Assert.AreEqual(master * music, AudioBus.Effective(AudioBusId.Ambient), 1e-5f);
            Assert.AreEqual(master * effects, AudioBus.Effective(AudioBusId.Sfx), 1e-5f);
            Assert.AreEqual(master * effects, AudioBus.Effective(AudioBusId.Ui), 1e-5f);
        }

        [UnityTest]
        public IEnumerator MainMenu_ThreeVolumeSliders_ApplySettingsAndBusesThroughValueChangeCallbacks()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.2f);
            MainMenu.OpenSettings();
            Assert.IsTrue(MainMenu.SettingsOpen);
            VisualElement root = Root(MainMenu);
            Assert.AreEqual(1f, Slider(root, "master").value);
            Assert.AreEqual(0.6f, Slider(root, "music").value);
            Assert.AreEqual(1f, Slider(root, "effects").value);
            ChangeSliders(root, 0.5f, 0.25f, 0.75f);
        }

        [UnityTest]
        public IEnumerator PausedSlider_PlaysUiTickOnUiBus_WithUnscaledThrottle()
        {
            yield return LoadAndSettle();
            GamePause.Pause(); // avoid the documented InputTestFixture Esc/UI-provider exception
            Menu.ChooseSettings();
            Assert.IsTrue(GamePause.IsPaused);
            Assert.AreEqual(0f, Time.timeScale);
            Assert.IsTrue(Menu.SettingsOpen);
            Slider slider = Slider(Root(Menu), "music");
            yield return WaitSeconds(0.1f);
            using (var trace = new AudioPlaybackTrace())
            {
                slider.value = 0.2f;
                trace.AssertPlayed(SoundId.UiTick);
                trace.AssertBus(SoundId.UiTick, AudioBusId.Ui);
                Assert.AreEqual(SoundId.UiTick, SoundPlayer.LastId);
                AssertVolumes(1f, 0.2f, 1f);
                int before = SoundPlayer.PlayedCount;
                slider.value = 0.3f; // same time: settings apply, but no extra tick before 80 ms
                Assert.AreEqual(before, SoundPlayer.PlayedCount);
                Assert.AreEqual(0.3f, GameSettings.MusicVolume, 1e-5f);
                yield return WaitSeconds(0.1f);
                trace.Clear();
                slider.value = 0.4f;
                trace.AssertPlayed(SoundId.UiTick);
                trace.AssertBus(SoundId.UiTick, AudioBusId.Ui);
                Assert.AreEqual(0f, Time.timeScale, "still paused when the throttled tick resumes");
                Assert.IsNotEmpty(SoundBank.LastPickedName(SoundId.UiTick));
            }
        }

        [UnityTest]
        public IEnumerator VolumePlayerPrefs_SurviveMenuRecreationAndLoadingTheLevel()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.2f);
            MainMenu.OpenSettings();
            ChangeSliders(Root(MainMenu), 0.42f, 0.23f, 0.64f);
            Assert.AreEqual(0.42f, PlayerPrefs.GetFloat("NullSpace.Settings.MasterVolume"), 1e-5f);
            Assert.AreEqual(0.23f, PlayerPrefs.GetFloat("NullSpace.Settings.MusicVolume"), 1e-5f);
            Assert.AreEqual(0.64f, PlayerPrefs.GetFloat("NullSpace.Settings.EffectsVolume"), 1e-5f);
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.2f);
            MainMenu.OpenSettings();
            Assert.AreEqual(0.42f, Slider(Root(MainMenu), "master").value, 1e-5f);
            Assert.AreEqual(0.23f, Slider(Root(MainMenu), "music").value, 1e-5f);
            Assert.AreEqual(0.64f, Slider(Root(MainMenu), "effects").value, 1e-5f);
            yield return LoadAndSettle();
            AssertVolumes(0.42f, 0.23f, 0.64f);
        }
    }
}
