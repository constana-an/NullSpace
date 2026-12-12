using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// SYS-04 settings (S6C): reachable from the pause menu and the main menu, every value applies live to the running
    /// player, Back (Esc) leaves the screen before it resumes the game, and the values survive a scene load.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SettingsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_01_Entry";

        static MainMenuView MainMenu => Object.FindAnyObjectByType<MainMenuView>();

        public override void TearDown()
        {
            GameSettings.ResetToDefaults(includeComfort: false);
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator PauseSettings_LiveAmbienceAndReadabilitySurviveReopen()
        {
            yield return LoadAndSettle();
            yield return Tap(m_Keyboard.escapeKey);
            Menu.ChooseSettings();
            var root = Menu.GetComponent<UIDocument>().rootVisualElement;
            var view = Menu.Settings;
            view.ShowPage("audio");
            var ambient = root.Q<Slider>("settings-ambient-volume");
            ambient.value = .28f;
            yield return null;
            Assert.IsFalse(GameSettings.AmbientLinked);
            Assert.AreEqual(.28f, GameSettings.AmbientVolume, .001f);
            view.SetMusicVolume(.1f);
            Assert.AreEqual(.28f, ambient.value, .001f);
            view.ToggleLinkMusic();
            Assert.AreEqual(.1f, ambient.value, .001f);
            view.ShowPage("game");
            view.ToggleContrast();
            view.ToggleLongHints();
            Assert.IsTrue(root.ClassListContains("ui-contrast"));
            view.Back();
            Menu.ChooseSettings();
            Assert.IsTrue(GameSettings.LongHints);
            Assert.AreEqual(UiText.Get("settings.on"), root.Q<Button>("settings-long-hints").text);
            view.ResetToDefaults();
            Assert.IsFalse(root.ClassListContains("ui-contrast"));
            Assert.IsFalse(GameSettings.LongHints);
        }

        [UnityTest]
        public IEnumerator PauseSettings_BackspaceAndZ_DoNotResumeOrResetThePuzzle_PauseMenuItselfStillResets()
        {
            LogAssert.ignoreFailingMessages = true; // Esc noise from the UI Toolkit input provider
            yield return LoadAndSettle();
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            Menu.ChooseSettings();
            Assert.IsTrue(Menu.SettingsOpen);
            int resets = Puzzle.ResetCount;
            yield return Tap(m_Keyboard.backspaceKey);
            yield return Tap(m_Keyboard.zKey);
            yield return null;
            Assert.IsTrue(GamePause.IsPaused, "still paused");
            Assert.IsTrue(Menu.SettingsOpen, "the settings screen stays open");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State, "no reset started");
            Assert.AreEqual(resets, Puzzle.ResetCount);
            yield return Tap(m_Keyboard.escapeKey); // back to the pause menu: there Backspace is Reset Puzzle as before
            Assert.IsFalse(Menu.SettingsOpen);
            Assert.IsTrue(GamePause.IsPaused);
            yield return HoldReset();
            Assert.IsFalse(GamePause.IsPaused);
            yield return WaitUntil(() => Puzzle.ResetCount > resets, 3f);
            Assert.AreEqual(resets + 1, Puzzle.ResetCount);
        }

        [UnityTest]
        public IEnumerator PauseMenu_Settings_ChangesApplyLive_EscBacksOutBeforeResuming()
        {
            LogAssert.ignoreFailingMessages = true; // Esc noise from the UI Toolkit input provider
            yield return LoadAndSettle();
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity, Camera.MouseSensitivity, 1e-5f, "S6C default");

            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            Menu.ChooseSettings();
            Assert.IsTrue(Menu.SettingsOpen);
            Assert.IsFalse(Menu.PauseMenuVisible, "the pause menu hides behind the settings screen");

            Menu.Settings.SetSensitivityScale(7f);
            Menu.Settings.SetFieldOfView(92f);
            Menu.Settings.SetInvertY(true);
            Menu.Settings.SetViewBobScale(0f);
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity * 2f, Camera.MouseSensitivity, 1e-4f, "sensitivity applies at once");
            StringAssert.StartsWith("7.0", Menu.Settings.SensitivityText);
            string comfortBefore = Menu.Settings.ComfortText;
            Menu.Settings.CycleComfort();
            Assert.AreNotEqual(comfortBefore, Menu.Settings.ComfortText, "rotation comfort cycles from the screen");

            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(Menu.SettingsOpen, "Esc closes the settings screen...");
            Assert.IsTrue(GamePause.IsPaused, "...and does not resume the game");
            Assert.IsTrue(Menu.PauseMenuVisible);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(GamePause.IsPaused);
            yield return null;

            Assert.AreEqual(92f, Camera.ViewCamera.fieldOfView, 0.01f, "field of view applied");
            float yaw = Motor.transform.eulerAngles.y;
            float pitch = Camera.Pitch;
            Set(m_Mouse.delta, new Vector2(100f, 40f), queueEventOnly: true);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual(100f * GameSettings.DefaultMouseSensitivity * 2f, Mathf.DeltaAngle(yaw, Motor.transform.eulerAngles.y), 0.5f,
                "mouse turns by the new sensitivity");
            Assert.Greater(Camera.Pitch, pitch, "inverted Y: mouse up looks down (positive pitch)");
        }

        [UnityTest]
        public IEnumerator MainMenu_Settings_OpenAndClose_ValuesCarryIntoTheLevel()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return null;
            MainMenu.OpenSettings();
            Assert.IsTrue(MainMenu.SettingsOpen);
            MainMenu.Settings.SetFieldOfView(64f);
            MainMenu.Settings.SetSensitivityScale(3f);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(MainMenu.SettingsOpen, "Esc leaves the settings screen in the main menu");

            yield return LoadAndSettle();
            yield return null;
            Assert.AreEqual(64f, Camera.ViewCamera.fieldOfView, 0.01f);
            Assert.AreEqual(GameSettings.DefaultMouseSensitivity / 2f, Camera.MouseSensitivity, 1e-4f);
        }
    }
}
