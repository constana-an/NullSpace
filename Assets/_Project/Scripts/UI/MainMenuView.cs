using System.Collections.Generic;
using NullSpace.Audio;
using NullSpace.Core;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Main menu (SYS-01, generated scene <c>MainMenu</c>; chapters per Chapters_Design §4): Continue (the saved
    /// level, GDD 7.11), New Game, Chapters (per chapter: title, subtitle, n/m completion; an unpublished chapter
    /// shows COMING SOON and cannot be entered — clicking a published one opens its level select, which keeps the
    /// usual unlock rules and the "1-03" numbering), Settings and Quit. The next uncompleted chapter is highlighted.
    /// All copy comes from <see cref="UiText"/> keys. Buttons only call <see cref="LevelFlow"/>; tests call the
    /// Choose* methods.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class MainMenuView : MonoBehaviour
    {
        /// <summary>Step 5: the actions asset the settings screen rebinds (the menu has no player to take it from).
        /// Set by the scene generator.</summary>
        [SerializeField] InputActionAsset actions;
        public InputActionAsset Actions { get => actions; set => actions = value; }

        const string HiddenClass = "main-menu-panel--hidden";
        const string NextChapterClass = "menu-chapter--next";

        VisualElement m_Main, m_ChaptersPanel, m_ChapterList, m_Levels, m_LevelList;
        Label m_LevelsTitle;
        Button m_Continue;
        Button m_Update;
        string m_UpdateVersion;
        string m_UpdateUrl;
        SettingsView m_Settings;
        ChapterInfo m_ShownChapter;

        /// <summary>The SYS-04 settings screen.</summary>
        public SettingsView Settings => m_Settings;
        public bool SettingsOpen => m_Settings != null && m_Settings.IsOpen;
        readonly List<Button> m_LevelButtons = new List<Button>();
        readonly List<Button> m_ChapterButtons = new List<Button>();

#if NULLSPACE_OPERA_REVIEW
        public bool ContinueAvailable => OperaReviewProgress.CanContinue;
        public string ContinueLevel => ContinueAvailable ? OperaReviewProgress.ResumeScene : null;
#else
        public bool ContinueAvailable => GameProgress.Current.HasContinue;
        /// <summary>The level Continue opens.</summary>
        public string ContinueLevel => ContinueAvailable ? LevelFlow.ContinueTarget : null;
#endif
        public bool LevelSelectOpen { get; private set; }
        public bool ChaptersOpen { get; private set; }
        /// <summary>Text on the Continue button (for tests and screenshots).</summary>
        public string ContinueText => m_Continue != null ? m_Continue.text : "";
        /// <summary>Rendered level-row copy, including saved bests, for tests.</summary>
        public string RowText(string levelId)
        {
            Button row = m_LevelButtons.Find(button => button.name == "menu-level-" + levelId);
            return row == null ? "" : string.Join("  ", row.Query<Label>().ToList().ConvertAll(label => label.text));
        }
        public string ChapterParText => m_LevelList?.Q<Label>("menu-par-progress")?.text ?? "";

        void OnEnable()
        {
            GameProgress.Reload(); // the menu always shows what is on disk
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Main = root.Q("menu-main");
            m_ChaptersPanel = root.Q("menu-chapters-panel");
            m_ChapterList = root.Q("menu-chapter-list");
            m_Levels = root.Q("menu-levels");
            m_LevelList = root.Q("menu-level-list");
            m_LevelsTitle = root.Q<Label>("menu-levels-title");
            m_Continue = root.Q<Button>("menu-continue");
            ApplyTexts(root);
            Bind(root, "menu-continue", ChooseContinue);
            Bind(root, "menu-new", ChooseNewGame);
#if NULLSPACE_OPERA_REVIEW
            root.Q<Button>("menu-chapters").style.display = DisplayStyle.None;
#else
            Bind(root, "menu-chapters", () => ShowChapters(true));
#endif
            Bind(root, "menu-quit", ChooseQuit);
            Bind(root, "menu-back", () => ShowChapters(false));
            Bind(root, "menu-back-levels", BackFromLevels);
            Bind(root, "menu-settings", OpenSettings);
            m_Settings = new SettingsView(root);
            if (actions != null) m_Settings.BindingsSource = () => actions;
            m_Settings.Closed += OnSettingsClosed;
            UiText.LanguageChanged += OnLanguageChanged;
            Refresh();
            ShowChapters(false);
            ShowLevelSelect(false);
            var version = root.Q<Label>("menu-version");
            if (version != null) version.text = "v" + Application.version;
            m_Update = root.Q<Button>("menu-update");
            if (m_Update != null)
            {
                m_Update.clicked += OpenUpdatePage;
                StartCoroutine(UpdateCheck.Run(ShowUpdate));
            }
            PlayIntro(root);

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
            ApplyUpdateText();
            Refresh();
        }

        /// <summary>A newer play-test build is on itch (<see cref="UpdateCheck"/>): show the link above the version label.</summary>
        void ShowUpdate(string latest, string pageUrl)
        {
            if (m_Update == null || this == null) return;
            m_UpdateVersion = latest;
            m_UpdateUrl = pageUrl;
            ApplyUpdateText();
            m_Update.SetEnabled(pageUrl != null);
            m_Update.RemoveFromClassList("main-menu-update--hidden");
        }

        void ApplyUpdateText()
        {
            if (m_Update != null && m_UpdateVersion != null)
                m_Update.text = UiText.Get("menu.updateAvailable", "v" + m_UpdateVersion);
        }

        void OpenUpdatePage()
        {
            if (!string.IsNullOrEmpty(m_UpdateUrl)) Application.OpenURL(m_UpdateUrl);
        }

        /// <summary>Static labels; re-applied when the language changes (S7C).</summary>
        static void ApplyTexts(VisualElement root)
        {
            SetText(root, "menu-title", "menu.title");
            SetText(root, "menu-subtitle", "menu.subtitle");
            SetText(root, "menu-new", "menu.newGame");
            SetText(root, "menu-chapters", "menu.chapters");
            SetText(root, "menu-quit", "menu.quit");
            SetText(root, "menu-settings", "menu.settings");
            SetText(root, "menu-back", "menu.back");
            SetText(root, "menu-back-levels", "menu.back");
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
#if NULLSPACE_OPERA_REVIEW
                m_Continue.text = UiText.Get("menu.continue");
#else
                m_Continue.text = available
                    ? UiText.Get("menu.continueLevel", LevelLabel(ContinueLevel))
                    : UiText.Get("menu.continue");
#endif
                m_Continue.Focus();
            }
            if (ChaptersOpen) BuildChapterList();
            if (LevelSelectOpen && m_ShownChapter != null) BuildLevelList(m_ShownChapter);
        }

        static string LevelLabel(string levelId) =>
            $"{LevelSequence.DisplayNumber(levelId == OperaSanctuaryProgress.Street ? OperaSanctuaryProgress.Opera : levelId)}  {LevelSequence.DisplayName(levelId)}";

        void BuildChapterList()
        {
            if (m_ChapterList == null) return;
            m_ChapterList.Clear();
            m_ChapterButtons.Clear();
            Button nextButton = null;
            foreach (ChapterInfo chapter in Chapters.All)
            {
                ChapterInfo captured = chapter;
                var button = new Button(() => ChooseChapter(captured.Id))
                {
                    name = "menu-chapter-" + chapter.Id,
                };
                button.AddToClassList("menu-button");
                button.AddToClassList("menu-chapter");
                var title = new Label(UiText.Get(chapter.TitleKey));
                title.AddToClassList("menu-chapter-name");
                button.Add(title);
                var sub = new Label(ChapterSubtitle(chapter));
                sub.AddToClassList("menu-chapter-sub");
                button.Add(sub);
                if (!chapter.IsPlayable)
                {
                    button.SetEnabled(false);
                }
                else if (!GameProgress.Current.IsChapterCompleted(chapter.Id) && nextButton == null)
                {
                    // The chapter the player is headed for: highlighted and focused first.
                    button.AddToClassList(NextChapterClass);
                    nextButton = button;
                }
                UiSounds.Attach(button);
                m_ChapterList.Add(button);
                m_ChapterButtons.Add(button);
            }
            (nextButton ?? (m_ChapterButtons.Count > 0 ? m_ChapterButtons[0] : null))?.Focus();
        }

        static string ChapterSubtitle(ChapterInfo chapter)
        {
            if (!chapter.IsPlayable) return UiText.Get("chapter.comingSoon");
            int done = 0;
            foreach (string levelId in chapter.Levels)
                if (GameProgress.Current.IsCompleted(levelId)) done++;
            return $"{UiText.Get(chapter.SubtitleKey)}    {UiText.Get("chapter.progress", done, chapter.Levels.Count)}\n{ParProgress(chapter)}";
        }

        static string ParProgress(ChapterInfo chapter)
        {
            int reached = 0;
            foreach (string id in chapter.Levels)
            {
                GameProgress.LevelRecord record = GameProgress.Current.Record(id);
                if (record?.completed == true && record.bestMoves >= 0
                    && LevelPars.TryGetPar(id, out int par) && record.bestMoves <= par) reached++;
            }
            return UiText.Get("menu.parProgress", reached, chapter.Levels.Count);
        }

        void BuildLevelList(ChapterInfo chapter)
        {
            if (m_LevelList == null) return;
            if (m_LevelsTitle != null) m_LevelsTitle.text = UiText.Get(chapter.TitleKey);
            m_LevelList.Clear();
            m_LevelButtons.Clear();
            AddGroupHeader(ParProgress(chapter), "menu-par-progress");
            if (chapter.HasStructure)
            {
                // Chapters_V2_Design §4: TEACHING / WING B / FINALE groups with the v2 display numbers.
                AddGroupHeader(UiText.Get("menu.levelGroup.teaching"));
                foreach (string levelId in chapter.Teaching) AddLevelButton(levelId);
                foreach (WingInfo wing in chapter.Wings)
                {
                    AddGroupHeader($"{UiText.Get("menu.levelGroup.wing", wing.Letter)}  ·  {UiText.Get(wing.TitleKey)}");
                    foreach (string levelId in wing.Levels) AddLevelButton(levelId);
                }
                AddGroupHeader(UiText.Get("menu.levelGroup.finale"));
                foreach (string levelId in chapter.FinaleLevels) AddLevelButton(levelId);
            }
            else
            {
                foreach (string levelId in chapter.Levels) AddLevelButton(levelId);
            }
            if (m_LevelButtons.Count > 0) m_LevelButtons[0].Focus();
        }

        void AddGroupHeader(string text, string name = "menu-level-group")
        {
            var header = new Label(text);
            header.name = name;
            header.AddToClassList("menu-level-group");
            header.pickingMode = PickingMode.Ignore;
            m_LevelList.Add(header);
        }

        void AddLevelButton(string levelId)
        {
            string id = levelId;
            bool unlocked = IsUnlocked(id);
            var button = new Button(() => ChooseLevel(id))
            {
                name = "menu-level-" + id,
            };
            button.AddToClassList("menu-button");
            button.AddToClassList("menu-level-row");
            button.Add(new Label(unlocked ? LevelLabel(id) : $"{LevelLabel(id)}  -  {UiText.Get("menu.locked")}"));
            GameProgress.LevelRecord record = GameProgress.Current.Record(id);
            if (record?.completed == true)
            {
                var stats = new VisualElement();
                stats.AddToClassList("menu-level-bests");
                string none = UiText.Get("menu.noRecord");
                string time = record.bestSeconds > 0f
                    ? $"{(int)(record.bestSeconds / 60f)}:{(int)(record.bestSeconds % 60f):00}" : none;
                bool hasPar = LevelPars.TryGetPar(id, out int par);
                var label = new Label(UiText.Get("menu.bestTime", time) + "    "
                    + UiText.Get("menu.bestMoves", record.bestMoves >= 0 ? record.bestMoves.ToString() : none,
                        hasPar ? par.ToString() : none));
                stats.Add(label);
                bool reached = hasPar && record.bestMoves >= 0 && record.bestMoves <= par;
                var marker = new VisualElement
                {
                    name = "menu-level-par-marker",
                    tooltip = UiText.Get(reached ? "menu.parReached" : "menu.parNotReached"),
                    pickingMode = PickingMode.Ignore,
                };
                marker.AddToClassList("menu-par-marker");
                marker.EnableInClassList("menu-par-marker--reached", reached);
                stats.Add(marker);
                button.Add(stats);
            }
            button.SetEnabled(unlocked);
            UiSounds.Attach(button);
            m_LevelList.Add(button);
            m_LevelButtons.Add(button);
        }

        public void OpenSettings()
        {
            if (m_Settings == null) return;
            m_Main?.EnableInClassList(HiddenClass, true);
            m_ChaptersPanel?.EnableInClassList(HiddenClass, true);
            m_Levels?.EnableInClassList(HiddenClass, true);
            m_Settings.Open();
        }

        void OnSettingsClosed()
        {
            ShowLevelSelect(false);
            ShowChapters(false);
            m_Main?.Q<Button>("menu-settings")?.Focus();
        }

        /// <summary>Global front (2026-11-18): the logo mark draws itself on and the logo and main buttons slide in one
        /// after another. Reduced motion: everything is simply there.</summary>
        void PlayIntro(VisualElement root)
        {
            m_Mark = root.Q<LogoMark>("menu-logo-mark");
            var items = new List<VisualElement>();
            VisualElement logo = root.Q("menu-logo");
            if (logo != null) items.Add(logo);
            if (m_Main != null) items.AddRange(m_Main.Query<Button>().ToList());
            if (ComfortSettings.Rotation == RotationComfort.ReducedMotion)
            {
                if (m_Mark != null) m_Mark.Reveal = 1f;
                return;
            }
            if (m_Mark != null) m_Mark.Reveal = 0f;
            for (int i = 0; i < items.Count; i++)
            {
                VisualElement item = items[i];
                item.AddToClassList(IntroItemClass);
                item.AddToClassList(IntroClass);
                item.schedule.Execute(() => item.RemoveFromClassList(IntroClass)).StartingIn(IntroDelayMs + IntroStaggerMs * i);
            }
        }

        const string IntroClass = "main-menu-intro", IntroItemClass = "main-menu-intro-item";
        const long IntroDelayMs = 200, IntroStaggerMs = 70;
        const float MarkRevealSeconds = 1.1f;
        LogoMark m_Mark;

        void Update()
        {
            if (m_Mark != null && m_Mark.Reveal < 1f) m_Mark.Reveal += Time.unscaledDeltaTime / MarkRevealSeconds;
            // Esc / gamepad B leaves the settings screen (the main menu has no gameplay input reader).
            if (!SettingsOpen) return;
            if ((Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                || (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame))
                m_Settings.Back(); // ends a key capture first (step 5), else closes
        }

        /// <summary>All unlock rules go through <see cref="GameProgress.IsLevelUnlocked"/> (Chapters_V2_Design §2).</summary>
        public bool IsUnlocked(string levelId) => GameProgress.Current.IsLevelUnlocked(levelId);

        /// <summary>Opens the chapter list (or closes it back to the main panel).</summary>
        public void ShowChapters(bool open)
        {
            ChaptersOpen = open;
            m_ChaptersPanel?.EnableInClassList(HiddenClass, !open);
            m_Main?.EnableInClassList(HiddenClass, open);
            if (!open) ShowLevelSelect(false);
            else
            {
                BuildChapterList();
                if (m_Levels != null) m_Levels.EnableInClassList(HiddenClass, true);
            }
        }

        /// <summary>Level select of the chosen chapter; ignored for an unpublished chapter.</summary>
        public bool ChooseChapter(string chapterId)
        {
            ChapterInfo chapter = Chapters.ById(chapterId);
            if (chapter == null || !chapter.IsPlayable) return false;
            m_ShownChapter = chapter;
            ShowLevelSelect(true);
            return true;
        }

        /// <summary>Opens the level-select panel of <see cref="m_ShownChapter"/> (kept for the existing tests).</summary>
        public void ShowLevelSelect(bool open)
        {
            LevelSelectOpen = open;
            if (open && m_ShownChapter == null)
                m_ShownChapter = FirstPlayableChapter();
            m_Main?.EnableInClassList(HiddenClass, open);
            m_Levels?.EnableInClassList(HiddenClass, !open);
            if (open)
            {
                if (m_ChaptersPanel != null) m_ChaptersPanel.EnableInClassList(HiddenClass, true);
                if (m_ShownChapter != null) BuildLevelList(m_ShownChapter);
            }
        }

        /// <summary>Level list → chapter list.</summary>
        public void BackFromLevels()
        {
            ShowLevelSelect(false);
            ShowChapters(true);
        }

        static ChapterInfo FirstPlayableChapter()
        {
            foreach (ChapterInfo chapter in Chapters.All)
                if (chapter.IsPlayable) return chapter;
            return null;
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
            if (levelId == OperaSanctuaryProgress.Opera)
            {
                if (GameProgress.Current.IsCompleted(levelId))
                {
                    CheckpointStore.Clear();
                    GameProgress.Current.ClearOperaRun();
                }
                else if (OperaSanctuaryProgress.Load() != null)
                {
                    LevelFlow.LoadLevel(OperaSanctuaryProgress.Street);
                    return true;
                }
            }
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
