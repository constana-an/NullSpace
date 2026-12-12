using System.Collections;
using System.Collections.Generic;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Step 5: the settings screen's pages and its DISPLAY page (window mode, resolution, vSync, frame cap). Nothing is
    /// applied to the screen in the Editor; the tests check what is stored and what the screen shows.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class SettingsDisplayPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_01_Entry";

        public override void Setup()
        {
            base.Setup();
            InputBindings.ResetToDefaults();
        }

        public override void TearDown()
        {
            GameSettings.ResetToDefaults(includeComfort: false);
            DisplaySettings.ResetToDefaults();
            InputBindings.ResetToDefaults();
            base.TearDown();
        }

        /// <summary>
        /// CONTROLS page: clicking a row waits for a key; the key is bound at once for the running player; a key another
        /// action holds swaps the two; Esc ends the capture without closing the screen; reserved keys are refused;
        /// reset restores the defaults.
        /// </summary>
        [UnityTest]
        public IEnumerator Controls_CaptureBindsLive_TakenKeySwaps_EscCancelsCapture_ResetRestores()
        {
            LogAssert.ignoreFailingMessages = true; // Esc noise from the UI Toolkit input provider
            yield return LoadAndSettle();
            var input = Object.FindAnyObjectByType<PlayerInputController>();
            Assert.AreEqual("E", input.InteractLabel.ToUpperInvariant());
            yield return Tap(m_Keyboard.escapeKey);
            Menu.ChooseSettings();
            SettingsView view = Menu.Settings;
            view.ShowPage("controls");
            Assert.AreEqual("SPACE", view.BindingText("Jump"));
            Assert.AreEqual("W", view.BindingText("MoveForward"));

            // a real key press while listening
            view.BeginCapture("Jump");
            Assert.IsTrue(view.IsCapturing);
            Assert.IsFalse(view.BindingText("Jump") == "SPACE", "the row shows it is waiting");
            yield return Tap(m_Keyboard.jKey);
            Assert.IsFalse(view.IsCapturing);
            Assert.AreEqual("J", view.BindingText("Jump"));
            Assert.AreEqual("J", input.BindingLabel("Jump").ToUpperInvariant(), "the running player's action is rebound at once");

            // E belongs to Interact: the two swap
            view.BeginCapture("Jump");
            yield return Tap(m_Keyboard.eKey);
            Assert.AreEqual("E", view.BindingText("Jump"));
            Assert.AreEqual("J", view.BindingText("Interact"));
            Assert.AreEqual("J", input.InteractLabel.ToUpperInvariant());
            Assert.IsNotEmpty(view.ControlsNote, "the swap is reported");
            Assert.IsFalse(view.ControlsNote.StartsWith("#"));

            // Esc ends the capture, the screen stays open, nothing changes
            view.BeginCapture("Scan");
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(view.IsCapturing);
            Assert.IsTrue(Menu.SettingsOpen, "Esc only cancelled the capture");
            Assert.AreEqual("TAB", view.BindingText("Scan"));

            // reserved
            view.BeginCapture("Scan");
            Assert.AreEqual(InputBindings.Result.Reserved, view.Capture("<Mouse>/leftButton"));
            Assert.AreEqual("TAB", view.BindingText("Scan"));

            view.ResetToDefaults();
            Assert.IsFalse(InputBindings.HasOverrides);
            Assert.AreEqual("SPACE", view.BindingText("Jump"));
            Assert.AreEqual("E", input.InteractLabel.ToUpperInvariant());

            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(Menu.SettingsOpen, "Esc closes the screen when nothing is being captured");
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(GamePause.IsPaused);
        }

        [UnityTest]
        public IEnumerator Pages_Switch_AndDisplayChoicesAreStored_ShownAndReset()
        {
            LogAssert.ignoreFailingMessages = true; // Esc noise from the UI Toolkit input provider
            DisplaySettings.ResetToDefaults();
            yield return LoadAndSettle();
            yield return Tap(m_Keyboard.escapeKey);
            Menu.ChooseSettings();
            SettingsView view = Menu.Settings;
            Assert.IsTrue(Menu.SettingsOpen);
            Assert.AreEqual("game", view.Page, "opens on the GAME page");

            var options = new List<Vector2Int> { new Vector2Int(1280, 720), new Vector2Int(1920, 1080), new Vector2Int(2560, 1440) };
            view.ResolutionOptions = () => options;
            view.CurrentResolution = () => new Vector2Int(1920, 1080);
            view.ShowPage("display");
            Assert.AreEqual("display", view.Page);
            view.ShowPage("nonsense");
            Assert.AreEqual("display", view.Page, "unknown pages are ignored");
            StringAssert.Contains("1920", view.ResolutionText);
            Assert.IsFalse(view.ResolutionText.StartsWith("#"), "the resolution text has a string");
            foreach (string text in new[] { view.DisplayModeText, view.DetailText, view.VSyncText, view.FrameCapText })
                Assert.IsFalse(string.IsNullOrEmpty(text) || text.StartsWith("#"), "every display control has a string: " + text);

            Assert.AreEqual(UiText.Get("settings.detail.Default"), view.DetailText);
            view.CycleDetail();
            Assert.AreEqual(DisplaySettings.DetailMode.High, DisplaySettings.Detail);
            Assert.AreEqual(UiText.Get("settings.detail.High"), view.DetailText);
            view.CycleDetail();
            Assert.AreEqual(DisplaySettings.DetailMode.Performance, DisplaySettings.Detail);
            Assert.AreEqual(UiText.Get("settings.detail.Performance"), view.DetailText);
            view.ShowPage("game");
            view.ShowPage("display");
            Assert.AreEqual(UiText.Get("settings.detail.Performance"), view.DetailText);

            view.NextResolution();
            Assert.AreEqual(new Vector2Int(2560, 1440), DisplaySettings.Resolution(Vector2Int.zero));
            StringAssert.Contains("2560", view.ResolutionText);
            view.NextResolution();
            Assert.AreEqual(new Vector2Int(2560, 1440), DisplaySettings.Resolution(Vector2Int.zero), "stops at the largest");
            view.PreviousResolution();
            view.PreviousResolution();
            Assert.AreEqual(new Vector2Int(1280, 720), DisplaySettings.Resolution(Vector2Int.zero));

            string mode = view.DisplayModeText;
            view.CycleDisplayMode();
            Assert.AreEqual(DisplayMode.Windowed, DisplaySettings.Mode);
            Assert.AreNotEqual(mode, view.DisplayModeText);
            view.ToggleVSync();
            Assert.IsFalse(DisplaySettings.VSync);
            view.CycleFrameCap();
            Assert.AreEqual(30, DisplaySettings.FrameCap);
            StringAssert.Contains("30", view.FrameCapText);

            view.ResetToDefaults();
            Assert.IsFalse(DisplaySettings.HasResolution || DisplaySettings.HasMode, "reset forgets the display choices");
            Assert.AreEqual(DisplaySettings.DetailMode.Default, DisplaySettings.Detail);
            Assert.AreEqual(UiText.Get("settings.detail.Default"), view.DetailText);
            Assert.IsTrue(DisplaySettings.VSync);
            Assert.AreEqual(0, DisplaySettings.FrameCap);
            StringAssert.Contains("1920", view.ResolutionText, "back to what the screen shows");

            view.ShowPage("audio");
            Assert.AreEqual("audio", view.Page);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(Menu.SettingsOpen);
            Menu.ChooseSettings();
            Assert.AreEqual("game", Menu.Settings.Page, "reopens on the GAME page");
            yield return Tap(m_Keyboard.escapeKey);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(GamePause.IsPaused);
        }
    }
}
