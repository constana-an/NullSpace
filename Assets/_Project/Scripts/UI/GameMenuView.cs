using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Pause menu (Esc: resume / Reset Puzzle / quit) and the completion screen ("PROTOTYPE COMPLETE": time, play
    /// again, quit). Both sit above the HUD fade. The buttons only call <see cref="GamePause"/> and
    /// <see cref="PuzzleDirector.RequestReset"/>; key hints come from the active bindings (B7).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameMenuView : MonoBehaviour
    {
        const string VisibleClass = "menu-layer--visible";

        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] PlayerInputController input;
        [SerializeField] LevelFlowDirector flow;
        [SerializeField] LevelInfo level;

        VisualElement m_Pause, m_Complete;
        Label m_PauseKeys, m_CompleteKeys, m_Stats, m_CompleteTitle;
        SettingsView m_Settings;

        /// <summary>The SYS-04 settings screen (opened from the pause menu).</summary>
        public SettingsView Settings => m_Settings;
        public bool SettingsOpen => m_Settings != null && m_Settings.IsOpen;
        public bool PauseMenuVisible => GamePause.IsPaused && !SettingsOpen;
        /// <summary>Not shown when the level flow moves straight on to the next level (SYS-01).</summary>
        public bool CompleteScreenVisible => puzzle != null && puzzle.IsComplete && !GamePause.IsPaused
                                             && (flow == null || !flow.Advancing);
        /// <summary>The completion screen's title: "PROTOTYPE COMPLETE" outside the level sequence.</summary>
        public string CompleteTitle => m_CompleteTitle != null ? m_CompleteTitle.text : "";
        /// <summary>The completion screen's stats line.</summary>
        public string StatsText
        {
            get
            {
                if (puzzle == null) return "";
                float t = puzzle.CompletionSeconds;
                return UiText.Get("complete.stats", (int)(t / 60f), (int)(t % 60f), puzzle.Rotations, puzzle.Connects);
            }
        }

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Pause = root.Q("pause-layer");
            m_Complete = root.Q("complete-layer");
            m_PauseKeys = root.Q<Label>("pause-keys");
            m_CompleteKeys = root.Q<Label>("complete-keys");
            m_Stats = root.Q<Label>("complete-stats");
            m_CompleteTitle = root.Q<Label>("complete-title");
            Bind(root, "pause-resume", ChooseResume);
            Bind(root, "pause-reset", ChooseReset);
            Bind(root, "pause-quit", ChooseQuit);
            Bind(root, "complete-replay", ChoosePlayAgain);
            Bind(root, "complete-quit", ChooseQuit);
            Bind(root, "pause-mainmenu", ChooseMainMenu);
            Bind(root, "complete-mainmenu", ChooseMainMenu);
            Bind(root, "pause-settings", ChooseSettings);
            ApplyTexts(root);
            m_Settings = new SettingsView(root);
            m_Settings.Closed += OnSettingsClosed;
            UiText.LanguageChanged += OnLanguageChanged;
            GamePause.BackHandler = HandleBack;
            GamePause.Changed += OnPauseChanged;
        }

        /// <summary>Static pause / completion labels; re-applied when the language changes (S7C).</summary>
        static void ApplyTexts(VisualElement root)
        {
            SetText(root, "pause-title", UiText.Get("pause.title"));
            SetText(root, "pause-resume", UiText.Get("pause.resume"));
            SetText(root, "pause-reset", UiText.Get("pause.reset"));
            SetText(root, "pause-mainmenu", UiText.Get("pause.mainMenu"));
            SetText(root, "pause-quit", UiText.Get("menu.quit"));
            SetText(root, "pause-settings", UiText.Get("pause.settings"));
            SetText(root, "complete-replay", UiText.Get("complete.replay"));
            SetText(root, "complete-mainmenu", UiText.Get("pause.mainMenu"));
            SetText(root, "complete-quit", UiText.Get("menu.quit"));
        }

        void OnLanguageChanged()
        {
            ApplyTexts(GetComponent<UIDocument>().rootVisualElement);
            UpdateCompleteTitle();
        }

        void OnDisable()
        {
            UiText.LanguageChanged -= OnLanguageChanged;
            if (m_Settings != null)
            {
                m_Settings.Closed -= OnSettingsClosed;
                m_Settings.Detach();
                m_Settings = null;
            }
            GamePause.Changed -= OnPauseChanged;
            if (GamePause.BackHandler == (System.Func<bool>)HandleBack) GamePause.BackHandler = null;
        }

        /// <summary>Pause menu: open the settings screen (the pause menu hides behind it).</summary>
        public void ChooseSettings()
        {
            if (!GamePause.IsPaused || m_Settings == null) return;
            m_Settings.Open(Key("Pause"));
        }

        bool HandleBack()
        {
            if (!SettingsOpen) return false;
            m_Settings.Close();
            return true;
        }

        void OnSettingsClosed() => m_Pause?.Q<Button>("pause-settings")?.Focus();

        void OnPauseChanged(bool paused)
        {
            if (paused) return;
            // Back to play: no sub-screen stays open and no hidden button keeps keyboard focus (UI navigation and
            // Submit would otherwise still reach it).
            m_Settings?.Close();
            GetComponent<UIDocument>().rootVisualElement?.focusController?.focusedElement?.Blur();
        }

        static void SetText(VisualElement root, string name, string text)
        {
            var element = root.Q<TextElement>(name);
            if (element != null) element.text = text;
        }

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (input == null) input = FindAnyObjectByType<PlayerInputController>();
            if (flow == null) flow = FindAnyObjectByType<LevelFlowDirector>();
            if (level == null) level = LevelInfo.Find();
            if (m_Settings != null && input != null && input.Motor != null && input.Motor.Tuning != null)
            {
                PlayerTuning t = input.Motor.Tuning;
                m_Settings.DefaultSensitivity = t.mouseSensitivity;
                m_Settings.DefaultInvertY = t.invertY;
                m_Settings.DefaultFieldOfView = t.fieldOfView;
                m_Settings.DefaultViewBobScale = t.viewBobScale;
            }
            if (m_CompleteTitle != null && level != null && level.InSequence)
                UpdateCompleteTitle();
        }

        /// <summary>Sequence levels: "LEVEL 04 COMPLETE - END OF DEMO"; anything else: "PROTOTYPE COMPLETE".</summary>
        void UpdateCompleteTitle()
        {
            if (m_CompleteTitle == null || level == null) return;
            m_CompleteTitle.text = !level.InSequence
                ? UiText.Get("complete.prototype")
                : LevelSequence.IsLast(level.LevelId)
                    ? $"{UiText.Get("complete.level", LevelSequence.Number(level.LevelId))}  -  {UiText.Get("complete.endOfDemo")}"
                    : UiText.Get("complete.level", LevelSequence.Number(level.LevelId));
        }

        /// <summary>Pause menu / completion screen: back to the main menu (progress is already saved).</summary>
        public void ChooseMainMenu()
        {
            Debug.Log("[GameMenu] Main menu");
            LevelFlow.LoadMainMenu();
        }

        void OnDestroy()
        {
            // Never leave the next scene (or the next test) with time stopped.
            GamePause.Resume();
        }

        static void Bind(VisualElement root, string name, System.Action action)
        {
            var button = root.Q<Button>(name);
            if (button == null) return;
            button.clicked += action;
            UiSounds.Attach(button); // S8C: hover/focus tick + confirm on activation
        }

        public void ChooseResume() => GamePause.Resume();

        public void ChooseReset()
        {
            GamePause.Resume();
            if (puzzle != null) puzzle.RequestReset();
        }

        public void ChoosePlayAgain()
        {
            if (puzzle != null) puzzle.RequestReset();
        }

        public void ChooseQuit()
        {
            GamePause.Resume();
            Debug.Log("[GameMenu] Quit");
            Application.Quit();
        }

        void Update()
        {
            m_Pause?.EnableInClassList(VisibleClass, PauseMenuVisible);
            m_Complete?.EnableInClassList(VisibleClass, CompleteScreenVisible);

            if (PauseMenuVisible && m_PauseKeys != null)
                m_PauseKeys.text = UiText.Get("pause.keys", Key("Pause"), Key("ResetPuzzle"));
            if (CompleteScreenVisible)
            {
                if (m_Stats != null) m_Stats.text = StatsText;
                if (m_CompleteKeys != null)
                    m_CompleteKeys.text = UiText.Get("complete.keys", Key("ResetPuzzle"), Key("Jump"));
            }
        }

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";
    }
}
