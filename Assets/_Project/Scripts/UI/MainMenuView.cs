using System.Collections.Generic;
using NullSpace.Core;
using UnityEngine;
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
            SetText(root, "menu-title", "menu.title");
            SetText(root, "menu-subtitle", "menu.subtitle");
            SetText(root, "menu-new", "menu.newGame");
            SetText(root, "menu-select", "menu.levelSelect");
            SetText(root, "menu-quit", "menu.quit");
            SetText(root, "menu-back", "menu.back");
            Bind(root, "menu-continue", ChooseContinue);
            Bind(root, "menu-new", ChooseNewGame);
            Bind(root, "menu-select", () => ShowLevelSelect(true));
            Bind(root, "menu-quit", ChooseQuit);
            Bind(root, "menu-back", () => ShowLevelSelect(false));
            Refresh();
            ShowLevelSelect(false);

            GamePause.Resume();
            UnityEngine.Cursor.lockState = CursorLockMode.None;
            UnityEngine.Cursor.visible = true;
        }

        static void SetText(VisualElement root, string name, string key)
        {
            var element = root.Q<TextElement>(name);
            if (element != null) element.text = UiText.Get(key);
        }

        static void Bind(VisualElement root, string name, System.Action action)
        {
            var button = root.Q<Button>(name);
            if (button != null) button.clicked += action;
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
                m_LevelList.Add(button);
                m_LevelButtons.Add(button);
            }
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
