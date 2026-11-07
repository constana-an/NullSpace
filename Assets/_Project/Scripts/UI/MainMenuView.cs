using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Main menu (SYS-01, generated scene <c>MainMenu</c>): Continue (the saved level, GDD 7.11), New Game, level
    /// select (levels reached or unlocked by finishing the one before) and Quit. All copy comes from
    /// <see cref="UiText"/> keys. Buttons only call <see cref="LevelFlow"/>; tests call the Choose* methods.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuView : MonoBehaviour
    {
        const string HiddenClass = "main-menu-panel--hidden";

        VisualElement m_Main, m_Levels, m_LevelList;
        Button m_Continue;
        SettingsView m_Settings;

        /// <summary>The SYS-04 settings screen.</summary>
        public SettingsView Settings => m_Settings;
        public bool SettingsOpen => m_Settings != null && m_Settings.IsOpen;
        readonly List<Button> m_LevelButtons = new List<Button>();

        public bool ContinueAvailable => GameProgress.Current.HasContinue;
        /// <summary>The level Continue opens.</summary>
        public string ContinueLevel => ContinueAvailable ? GameProgress.Current.CurrentLevel : null;
        public bool LevelSelectOpen { get; private set; }
        /// <summary>Text on the Continue button (for tests and screenshots).</summary>
        public string ContinueText => m_Continue != null ? m_Continue.text : "";

        void OnEnable()
        {
            GameProgress.Reload(); // the menu always shows what is on disk
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Main = root.Q("menu-main");
            m_Levels = root.Q("menu-levels");
            m_LevelList = root.Q("menu-level-list");
            m_Continue = root.Q<Button>("menu-continue");
            ApplyTexts(root);
            Bind(root, "menu-continue", ChooseContinue);
            Bind(root, "menu-new", ChooseNewGame);
            Bind(root, "menu-select", () => ShowLevelSelect(true));
            Bind(root, "menu-quit", ChooseQuit);
            Bind(root, "menu-back", () => ShowLevelSelect(false));
            Bind(root, "menu-settings", OpenSettings);
            m_Settings = new SettingsView(root);
            m_Settings.Closed += OnSettingsClosed;
            UiText.LanguageChanged += OnLanguageChanged;
            Refresh();
            ShowLevelSelect(false);

            GamePause.Resume();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        void OnDestroy()
        {
            UiText.LanguageChanged -= OnLanguageChanged;
            if (m_Settings != null)
            {
                m_Settings.Closed -= OnSettingsClosed;
                m_Settings.Detach();
            }
        }

        void OnLanguageChanged()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            ApplyTexts(root);
            Refresh();
        }

        /// <summary>Static labels; re-applied when the language changes (S7C).</summary>
        static void ApplyTexts(VisualElement root)
        {
            SetText(root, "menu-title", "menu.title");
            SetText(root, "menu-subtitle", "menu.subtitle");
            SetText(root, "menu-new", "menu.newGame");
            SetText(root, "menu-select", "menu.levelSelect");
            SetText(root, "menu-quit", "menu.quit");
            SetText(root, "menu-settings", "menu.settings");
            SetText(root, "menu-back", "menu.back");
        }

        static void SetText(VisualElement root, string name, string key)
        {
            var element = root.Q<TextElement>(name);
            if (element != null) element.text = UiText.Get(key);
        }

        static void Bind(VisualElement root, string name, System.Action action)
        {
            var button = root.Q<Button>(name);
            if (button == null) return;
            button.clicked += action;
            UiSounds.Attach(button); // S8C: hover/focus tick + confirm on activation
        }

        void Refresh()
        {
            if (m_Continue != null)
            {
                bool available = ContinueAvailable;
                m_Continue.SetEnabled(available);
                m_Continue.text = available
                    ? UiText.Get("menu.continueLevel", LevelSequence.DisplayName(ContinueLevel))
                    : UiText.Get("menu.continue");
                m_Continue.Focus();
            }
            if (m_LevelList == null) return;
            m_LevelList.Clear();
            m_LevelButtons.Clear();
            foreach (string levelId in LevelSequence.Levels)
            {
                string id = levelId;
                bool unlocked = IsUnlocked(id);
                var button = new Button(() => ChooseLevel(id))
                {
                    name = "menu-level-" + id,
                    text = unlocked ? LevelSequence.DisplayName(id) : $"{LevelSequence.DisplayName(id)}  -  {UiText.Get("menu.locked")}",
                };
                button.AddToClassList("menu-button");
                button.SetEnabled(unlocked);
                UiSounds.Attach(button);
                m_LevelList.Add(button);
                m_LevelButtons.Add(button);
            }
        }

        public void OpenSettings()
        {
            if (m_Settings == null) return;
            m_Main?.EnableInClassList(HiddenClass, true);
            m_Levels?.EnableInClassList(HiddenClass, true);
            m_Settings.Open();
        }

        void OnSettingsClosed()
        {
            ShowLevelSelect(false);
            m_Main?.Q<Button>("menu-settings")?.Focus();
        }

        void Update()
        {
            // Esc / gamepad B leaves the settings screen (the main menu has no gameplay input reader).
            if (!SettingsOpen) return;
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))
                m_Settings.Close();
        }

        public bool IsUnlocked(string levelId) => GameProgress.Current.IsUnlocked(levelId);

        public void ShowLevelSelect(bool open)
        {
            LevelSelectOpen = open;
            m_Main?.EnableInClassList(HiddenClass, open);
            m_Levels?.EnableInClassList(HiddenClass, !open);
            if (open && m_LevelButtons.Count > 0) m_LevelButtons[0].Focus();
        }

        public void ChooseContinue()
        {
            if (!ContinueAvailable) return;
            Debug.Log($"[MainMenu] Continue {ContinueLevel}");
            LevelFlow.Continue();
        }

        public void ChooseNewGame()
        {
            Debug.Log("[MainMenu] New game");
            LevelFlow.NewGame();
        }

        /// <summary>Level select; ignored for a locked level.</summary>
        public bool ChooseLevel(string levelId)
        {
            if (!IsUnlocked(levelId)) return false;
            Debug.Log($"[MainMenu] Select {levelId}");
            LevelFlow.LoadLevel(levelId);
            return true;
        }

        public void ChooseQuit()
        {
            Debug.Log("[MainMenu] Quit");
            Application.Quit();
        }
    }
}
