using System.Collections;
using System.Linq;
using System.Reflection;
using NullSpace.Core;
using NullSpace.Rooms;
using NullSpace.Spatial;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>S7C: use the settings control; check existing views, existing toast, and a newly loaded scene.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LanguagePlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_01_Entry";
        UiLanguage m_SavedLanguage;
        bool m_SavedIgnoreFailingMessages;

        static MainMenuView MainMenu => Object.FindAnyObjectByType<MainMenuView>();
        static VisualElement Root(Component view) => view.GetComponent<UIDocument>().rootVisualElement;

        public override void Setup()
        {
            // Capture before the shared fixture resets GameSettings.
            m_SavedLanguage = UiText.Language;
            m_SavedIgnoreFailingMessages = LogAssert.ignoreFailingMessages;
            base.Setup();
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            try
            {
                base.TearDown();
            }
            finally
            {
                UiText.Language = m_SavedLanguage;
                LogAssert.ignoreFailingMessages = m_SavedIgnoreFailingMessages;
            }
        }

        [UnityTest]
        public IEnumerator MainMenu_SettingsSwitchesLive_SurvivesSceneReload_AndSwitchesBack()
        {
            LogAssert.ignoreFailingMessages = true; // same UI Toolkit input-provider noise as SettingsPlayTests
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return null;
            VisualElement root = Root(MainMenu);
            AssertCopy(root, "menu-new", UiLanguage.English, "menu.newGame");

            MainMenu.OpenSettings();
            Assert.IsTrue(MainMenu.SettingsOpen);
            ChooseLanguage(root, UiLanguage.Chinese);
            yield return null; // one frame: no reopening or manually refreshing the view
            AssertCopy(root, "settings-title", UiLanguage.Chinese, "settings.title");
            AssertCopy(root, "menu-new", UiLanguage.Chinese, "menu.newGame");
            MainMenu.Settings.Close();
            AssertCopy(root, "menu-new", UiLanguage.Chinese, "menu.newGame");
            AssertCopy(root, "menu-settings", UiLanguage.Chinese, "menu.settings");

            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return null;
            Assert.AreEqual(UiLanguage.Chinese, UiText.Language, "language survives a scene restart");
            root = Root(MainMenu);
            AssertCopy(root, "menu-new", UiLanguage.Chinese, "menu.newGame");
            MainMenu.OpenSettings();
            ChooseLanguage(root, UiLanguage.English);
            yield return null;
            AssertCopy(root, "settings-title", UiLanguage.English, "settings.title");
            MainMenu.Settings.Close();
            AssertCopy(root, "menu-new", UiLanguage.English, "menu.newGame");
            AssertCopy(root, "menu-settings", UiLanguage.English, "menu.settings");
        }

        [UnityTest]
        public IEnumerator PauseSettings_RetranslatesVisibleToastAndScanner_AndRestoresEnglish()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadAndSettle();
            Assert.IsNotNull(Scanner);
            Scanner.Open = true;
            yield return WaitSeconds(0.2f); // let the initial scanner render before switching
            Assert.IsTrue(Scanner.IsVisible);

            // New toast/scanner keys are not named in the frozen contract. Resolve by their existing English copy.
            string toastKey = KeyForEnglish("BOX IN THE WAY");
            string scannerKey = KeyForEnglish("THIS ROOM");
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            ShowObjectBlockedToast();
            AssertLiveFeedback(UiLanguage.English, toastKey, scannerKey);
            Menu.ChooseSettings();
            Assert.IsTrue(Menu.SettingsOpen);
            VisualElement root = Root(Menu);
            ChooseLanguage(root, UiLanguage.Chinese);
            yield return null;
            AssertCopy(root, "settings-title", UiLanguage.Chinese, "settings.title");
            AssertLiveFeedback(UiLanguage.Chinese, toastKey, scannerKey);
            AssertCopy(root, "pause-mainmenu", UiLanguage.Chinese, "pause.mainMenu");
            Menu.Settings.Close();
            Assert.IsTrue(Menu.PauseMenuVisible);
            AssertCopy(root, "pause-mainmenu", UiLanguage.Chinese, "pause.mainMenu");
            AssertCopy(root, "pause-settings", UiLanguage.Chinese, "pause.settings");

            // Resume before reloading. The new scene must construct Chinese UI from the saved setting.
            Menu.ChooseResume();
            yield return LoadAndSettle();
            Assert.AreEqual(UiLanguage.Chinese, UiText.Language);
            Scanner.Open = true;
            yield return WaitSeconds(0.2f);
            yield return Tap(m_Keyboard.escapeKey);
            ShowObjectBlockedToast();
            AssertLiveFeedback(UiLanguage.Chinese, toastKey, scannerKey);
            root = Root(Menu);
            AssertCopy(root, "pause-mainmenu", UiLanguage.Chinese, "pause.mainMenu");
            Menu.ChooseSettings();
            ChooseLanguage(root, UiLanguage.English);
            yield return null;
            AssertLiveFeedback(UiLanguage.English, toastKey, scannerKey);
            Menu.Settings.Close();
            AssertCopy(root, "pause-mainmenu", UiLanguage.English, "pause.mainMenu");
            AssertCopy(root, "pause-settings", UiLanguage.English, "pause.settings");
        }

        static void ChooseLanguage(VisualElement root, UiLanguage language)
        {
            Assert.AreNotEqual(language, UiText.Language, "exercise a real language change");
            // The contract does not freeze a SettingsView method: drive its actual language button instead.
            var layer = root.Q("settings-layer");
            Assert.IsNotNull(layer);
            Button[] controls = layer.Query<Button>().ToList()
                .Where(b => (b.name ?? "").IndexOf("language", System.StringComparison.OrdinalIgnoreCase) >= 0).ToArray();
            Assert.AreEqual(1, controls.Length, "expected one settings language cycle button (name contains 'language')");
            Assert.IsTrue(controls[0].enabledInHierarchy);
            using (var submit = NavigationSubmitEvent.GetPooled())
            {
                submit.target = controls[0];
                controls[0].SendEvent(submit);
            }
            Assert.AreEqual(language, UiText.Language, "the settings control applies the language immediately");
        }

        static void AssertCopy(VisualElement root, string name, UiLanguage language, string key)
        {
            TextElement element = root.Q<TextElement>(name);
            Assert.IsNotNull(element, name);
            string expected = UiText.Get(language, key);
            Assert.IsFalse(expected.StartsWith("#"), "missing copy key: " + key);
            Assert.AreNotEqual(UiText.Get(UiLanguage.English, key), UiText.Get(UiLanguage.Chinese, key), "bilingual sentinel: " + key);
            StringAssert.Contains(expected, element.text, name);
        }

        static string KeyForEnglish(string english)
        {
            TextAsset table = Resources.Load<TextAsset>("UiStrings");
            Assert.IsNotNull(table);
            CopyTable rows = JsonUtility.FromJson<CopyTable>(table.text);
            Assert.IsNotNull(rows?.entries);
            string[] matches = rows.entries.Where(e => e.en == english).Select(e => e.key).ToArray();
            Assert.AreEqual(1, matches.Length, "one UiStrings key for: " + english);
            return matches[0];
        }

        [System.Serializable]
        class CopyTable
        {
            public CopyEntry[] entries;
        }

        [System.Serializable]
        class CopyEntry
        {
            public string key;
            public string en;
        }

        static void ShowObjectBlockedToast()
        {
            // Inject the existing HUD event handler, avoiding unrelated movable-box/rotation geometry in this test.
            MethodInfo rejected = typeof(HUDController).GetMethod("OnRejected", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(rejected, "HUD rotation rejection callback");
            rejected.Invoke(Hud, new object[] { RotationRejection.ObjectBlocked });
        }

        static void AssertLiveFeedback(UiLanguage language, string toastKey, string scannerKey)
        {
            Assert.IsTrue(Scanner.IsVisible);
            string toast = UiText.Get(language, toastKey), scanner = UiText.Get(language, scannerKey);
            Assert.AreNotEqual(UiText.Get(UiLanguage.English, toastKey), UiText.Get(UiLanguage.Chinese, toastKey));
            Assert.AreNotEqual(UiText.Get(UiLanguage.English, scannerKey), UiText.Get(UiLanguage.Chinese, scannerKey));
            StringAssert.Contains(toast, Hud.ToastText, "the existing toast is translated");
            StringAssert.Contains(scanner, Scanner.Text, "the open scanner is translated");
            TextElement toastElement = Root(Hud).Q<TextElement>("toast-text");
            Assert.IsNotNull(toastElement);
            StringAssert.Contains(toast, toastElement.text, "rendered toast label");
            var scannerBody = Root(Scanner).Q("scanner-body");
            Assert.IsNotNull(scannerBody);
            Assert.IsTrue(scannerBody.Query<TextElement>().ToList().Any(e => e.text.Contains(scanner)), "rendered scanner cells");
        }
    }
}
