using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Pause menu (Esc: resume / Reset Puzzle / quit) and the completion screens. Both sit above the HUD fade. A
    /// level completed mid-chapter keeps the plain "LEVEL 1-03 COMPLETE" screen (time, play again, quit); a chapter
    /// end without an ending goal shows the chapter-complete screen instead ("CHAPTER 1 COMPLETE", chapter title,
    /// chapter totals, main menu — plus "continue to chapter n+1" when the next chapter is published). Prototype and
    /// sandbox levels keep "PROTOTYPE COMPLETE". The buttons only call <see cref="GamePause"/> and
    /// <see cref="PuzzleDirector.RequestReset"/>; key hints come from the active bindings (B7). Also hosts the
    /// runtime-created <see cref="ChapterView"/> title card (generated scenes stay byte-identical).
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class GameMenuView : MonoBehaviour
    {
        const string VisibleClass = "menu-layer--visible";

        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] PlayerInputController input;
        [SerializeField] LevelFlowDirector flow;
        [SerializeField] LevelInfo level;
        [SerializeField] TextAsset snowInnLayout;
        public TextAsset SnowInnLayout { get => snowInnLayout; set => snowInnLayout = value; }

        VisualElement m_Pause, m_Complete, m_ChapterComplete;
        Label m_PauseKeys, m_CompleteKeys, m_Stats, m_CompleteTitle;
        Label m_ChapterTitle, m_ChapterSubtitle, m_ChapterStats;
        Label m_NewBest;
        Button m_ChapterContinue;
        bool m_LoadingChapter;
        ThreadPriority? m_PreviousLoadingPriority;
        // Post-game (user 2026-11-29): "return to the hall" and "replay from the start" on a chapter-complete screen
        // whose level has a return point (chapter 5's day ending). Created at runtime before MAIN MENU.
        Button m_ChapterReturn, m_ChapterReplay;
        // Ch4: "restart level" (levels with zones only; second click confirms). Created at runtime next to reset.
        Button m_Restart;
        bool m_RestartArmed;

        /// <summary>Ch4: the level has zones: reset means "this zone" and the pause menu offers restart level.</summary>
        public bool ZonedLevel => puzzle != null && puzzle.HasZones;
        /// <summary>Ch4: the restart-level button is shown (pause menu of a level with zones).</summary>
        public bool RestartVisible => PauseMenuVisible && ZonedLevel;
        /// <summary>Ch4: restart was clicked once; the next click restarts the level.</summary>
        public bool RestartArmed => m_RestartArmed;
        /// <summary>The pause menu's undo button label (tests).</summary>
        public string PauseUndoText => m_Pause?.Q<Button>("pause-undo")?.text ?? "";
        /// <summary>Ch4: the restart button's current text (tests).</summary>
        public string RestartText => m_Restart != null ? m_Restart.text : "";
        SettingsView m_Settings;

        /// <summary>The SYS-04 settings screen (opened from the pause menu).</summary>
        public SettingsView Settings => m_Settings;
        public bool SettingsOpen => m_Settings != null && m_Settings.IsOpen;
        public bool PauseMenuVisible => GamePause.IsPaused && !SettingsOpen;

        bool CompletionBaseVisible => puzzle != null && puzzle.IsComplete && !GamePause.IsPaused
                                      && (flow == null || !flow.Advancing);

        /// <summary>Not shown when the level flow moves straight on to the next level (SYS-01), nor at a wing-select
        /// point, where the wing select screen takes over (Chapters_V2_Design §4).</summary>
        public bool CompleteScreenVisible => CompletionBaseVisible
                                             && (!InSequence
                                                 || (Chapters.NextLevelInChapter(level.LevelId) != null
                                                     && (flow == null || !flow.WingSelectPoint)));

        /// <summary>Chapter end without an ending goal: the chapter-complete screen (Chapters_Design §3).</summary>
        public bool ChapterCompleteVisible => CompletionBaseVisible && InSequence
                                              && Chapters.NextLevelInChapter(level.LevelId) == null
                                              && Chapters.Of(level.LevelId) != null;

        bool InSequence => level != null && level.InSequence;

        /// <summary>Post-game: the chapter-complete screen offers "return to the hall" / "replay from the start".</summary>
        public bool ReturnToExploreVisible => ChapterCompleteVisible && puzzle != null && puzzle.CanReturnToExplore;

        /// <summary>The completion screen's title: "PROTOTYPE COMPLETE" outside the level sequence.</summary>
        public string CompleteTitle => m_CompleteTitle != null ? m_CompleteTitle.text : "";
        /// <summary>The chapter-complete screen's title (tests): "CHAPTER 1 COMPLETE".</summary>
        public string ChapterCompleteTitle => m_ChapterTitle != null ? m_ChapterTitle.text : "";
        /// <summary>A completion record improved in time or moves; empty for ties and unsaved levels.</summary>
        public string NewBestText => puzzle != null && flow != null && flow.RecordImproved
            ? UiText.Get("complete.newBest") : "";
        /// <summary>The completion screen's stats line.</summary>
        public string StatsText
        {
            get
            {
                if (puzzle == null) return "";
                float t = puzzle.CompletionSeconds;
                string stats = UiText.Get("complete.stats", (int)(t / 60f), (int)(t % 60f), puzzle.Rotations, puzzle.Connects)
                    + VerbCounts(puzzle.Folds, puzzle.Cuts);
                if (level != null && LevelPars.TryGetPar(level.LevelId, out int par))
                    stats += "\n" + UiText.Get("complete.moves", puzzle.Moves, par);
                if (puzzle.NightEnding) stats += "\n" + UiText.Get("chapter.nightLineComplete"); // Ch5 night §4.6
                GameProgress.LevelRecord record = level != null ? GameProgress.Current.Record(level.LevelId) : null;
                if (record != null && record.bestSeconds > 0f)
                    stats += "\n" + UiText.Get("complete.bestTime", (int)(record.bestSeconds / 60f), (int)(record.bestSeconds % 60f));
                return stats;
            }
        }

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Pause = root.Q("pause-layer");
            m_Complete = root.Q("complete-layer");
            m_ChapterComplete = root.Q("chapter-complete-layer");
            m_PauseKeys = root.Q<Label>("pause-keys");
            m_CompleteKeys = root.Q<Label>("complete-keys");
            m_Stats = root.Q<Label>("complete-stats");
            if (m_Stats != null)
            {
                m_Stats.AddToClassList("complete-level-stats");
                m_NewBest = root.Q<Label>("complete-new-best");
                if (m_NewBest == null)
                {
                    m_NewBest = new Label { name = "complete-new-best", pickingMode = PickingMode.Ignore };
                    m_NewBest.AddToClassList("complete-new-best");
                    m_Stats.parent.Insert(m_Stats.parent.IndexOf(m_Stats) + 1, m_NewBest);
                }
                m_NewBest.visible = false;
            }
            m_CompleteTitle = root.Q<Label>("complete-title");
            m_ChapterTitle = root.Q<Label>("chapter-complete-title");
            m_ChapterSubtitle = root.Q<Label>("chapter-complete-subtitle");
            m_ChapterStats = root.Q<Label>("chapter-complete-stats");
            m_ChapterContinue = root.Q<Button>("chapter-continue");
            Button chapterMenu = root.Q<Button>("chapter-mainmenu");
            if (chapterMenu != null)
            {
                m_ChapterReturn = root.Q<Button>("chapter-return") ?? InsertBefore(chapterMenu, "chapter-return");
                m_ChapterReplay = root.Q<Button>("chapter-replay") ?? InsertBefore(chapterMenu, "chapter-replay");
            }
            Bind(root, "pause-resume", ChooseResume);
            Bind(root, "pause-undo", ChooseUndo);
            Bind(root, "pause-reset", ChooseReset);
            m_Restart = root.Q<Button>("pause-restart");
            Button reset = root.Q<Button>("pause-reset");
            if (m_Restart == null && reset != null)
            {
                m_Restart = new Button { name = "pause-restart" };
                foreach (string cls in reset.GetClasses()) m_Restart.AddToClassList(cls);
                reset.parent.Insert(reset.parent.IndexOf(reset) + 1, m_Restart);
                m_Restart.style.display = DisplayStyle.None;
            }
            Bind(root, "pause-restart", ChooseRestart);
            Bind(root, "pause-quit", ChooseQuit);
            Bind(root, "complete-replay", ChoosePlayAgain);
            Bind(root, "complete-quit", ChooseQuit);
            Bind(root, "pause-mainmenu", ChooseMainMenu);
            Bind(root, "complete-mainmenu", ChooseMainMenu);
            Bind(root, "pause-settings", ChooseSettings);
            Bind(root, "chapter-continue", ChooseChapterContinue);
            Bind(root, "chapter-mainmenu", ChooseMainMenu);
            Bind(root, "chapter-return", ChooseReturnToExplore);
            Bind(root, "chapter-replay", ChooseReplayFromStart);
            ApplyTexts(root, (level != null ? level : LevelInfo.Find())?.LevelId);
            m_Settings = new SettingsView(root);
            m_Settings.Closed += OnSettingsClosed;
            UiText.LanguageChanged += OnLanguageChanged;
            GamePause.BackHandler = HandleBack;
            GamePause.SubScreenOpen = IsSettingsOpen;
            GamePause.Changed += OnPauseChanged;
        }

        /// <summary>Static pause / completion labels; re-applied when the language changes (S7C).</summary>
        static void ApplyTexts(VisualElement root, string levelId = null)
        {
            SetText(root, "pause-title", UiText.Get("pause.title"));
            SetText(root, "pause-resume", UiText.Get("pause.resume"));
            SetText(root, "pause-undo", UiText.Get("pause.undo"));
            SetText(root, "pause-reset", UiText.Get("pause.reset"));
            SetText(root, "pause-restart", UiText.Get("pause.restart"));
            SetText(root, "pause-mainmenu", UiText.Get("pause.mainMenu"));
            SetText(root, "pause-quit", UiText.Get("menu.quit"));
            SetText(root, "pause-settings", UiText.Get("pause.settings"));
            SetText(root, "complete-replay", UiText.Get("complete.replay"));
            SetText(root, "complete-mainmenu", UiText.Get("pause.mainMenu"));
            SetText(root, "complete-quit", UiText.Get("menu.quit"));
            SetText(root, "chapter-mainmenu", UiText.Get("pause.mainMenu"));
            string returnKey = levelId == "Level_C4_School" ? "chapter.returnToHall.school" : "chapter.returnToHall";
            SetText(root, "chapter-return", UiText.Get(returnKey));
            SetText(root, "chapter-replay", UiText.Get("chapter.replayFromStart"));
        }

        /// <summary>A button styled like <paramref name="sibling"/>, inserted just before it, hidden until needed.</summary>
        static Button InsertBefore(Button sibling, string name)
        {
            var button = new Button { name = name };
            foreach (string cls in sibling.GetClasses()) button.AddToClassList(cls);
            sibling.parent.Insert(sibling.parent.IndexOf(sibling), button);
            button.style.display = DisplayStyle.None;
            return button;
        }

        void OnLanguageChanged()
        {
            ApplyTexts(GetComponent<UIDocument>().rootVisualElement, (level != null ? level : LevelInfo.Find())?.LevelId);
            UpdateCompleteTitle();
        }

        void OnDisable()
        {
            RestoreLoadingPriority();
            UiText.LanguageChanged -= OnLanguageChanged;
            if (m_Settings != null)
            {
                m_Settings.Closed -= OnSettingsClosed;
                m_Settings.Detach();
                m_Settings = null;
            }
            GamePause.Changed -= OnPauseChanged;
            if (GamePause.BackHandler == (System.Func<bool>)HandleBack) GamePause.BackHandler = null;
            if (GamePause.SubScreenOpen == (System.Func<bool>)IsSettingsOpen) GamePause.SubScreenOpen = null;
        }

        /// <summary>Pause menu: open the settings screen (the pause menu hides behind it).</summary>
        public void ChooseSettings()
        {
            if (!GamePause.IsPaused || m_Settings == null) return;
            m_Settings.Open(Key("Pause"));
        }

        bool IsSettingsOpen() => SettingsOpen;

        bool HandleBack()
        {
            if (!SettingsOpen) return false;
            m_Settings.Back(); // ends a key capture first (step 5), else closes
            return true;
        }

        void OnSettingsClosed() => m_Pause?.Q<Button>("pause-settings")?.Focus();

        void OnPauseChanged(bool paused)
        {
            DisarmRestart();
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
            if (GetComponent<ChapterView>() == null) gameObject.AddComponent<ChapterView>();
            if (GetComponent<LevelCardView>() == null) gameObject.AddComponent<LevelCardView>();
            if (GetComponent<ChapterOutroView>() == null) gameObject.AddComponent<ChapterOutroView>();
            if (GetComponent<RemoteGlimpseView>() == null) gameObject.AddComponent<RemoteGlimpseView>();
            if (GetComponent<WingSelectView>() == null) gameObject.AddComponent<WingSelectView>();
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

        /// <summary>Sequence levels: "LEVEL 1-03 COMPLETE - END OF DEMO" on the global last level; the chapter display
        /// number (Chapters_V2_Design §2: teaching "1-03", wings "1-B2", finale "1-F") everywhere else in the
        /// sequence; "PROTOTYPE COMPLETE" outside it.</summary>
        void UpdateCompleteTitle()
        {
            if (m_CompleteTitle == null || level == null) return;
            m_CompleteTitle.text = !level.InSequence
                ? UiText.Get("complete.prototype")
                : LevelSequence.IsLast(level.LevelId)
                    ? $"{UiText.Get("complete.level", LevelSequence.DisplayNumber(level.LevelId))}  -  {UiText.Get("complete.endOfDemo")}"
                    : UiText.Get("complete.level", LevelSequence.DisplayNumber(level.LevelId));
        }

        /// <summary>Pause menu / completion screen: back to the main menu (progress is already saved).</summary>
        public void ChooseMainMenu()
        {
            Debug.Log("[GameMenu] Main menu");
            LevelFlow.LoadMainMenu();
        }

        /// <summary>Chapter-complete screen: move on to the next published chapter's first level.</summary>
        public void ChooseChapterContinue()
        {
            if (level == null || !level.InSequence) return;
            ChapterInfo next = Chapters.NextChapter(Chapters.Of(level.LevelId));
            if (next == null || next.Levels.Count == 0) return;
            if (m_LoadingChapter || !isActiveAndEnabled) return;
            Debug.Log($"[GameMenu] Continue to chapter {next.Id}");
            m_LoadingChapter = true;
            m_ChapterComplete?.SetEnabled(false);
            if (m_ChapterContinue != null) m_ChapterContinue.text = UiText.Get("chapter.loading");
            var target = next.Levels[0];
            // Spend more of the frozen results screen on asset integration. No
            // scene request is made until the player commits to the next chapter.
            try
            {
                if (Application.backgroundLoadingPriority != ThreadPriority.High)
                {
                    m_PreviousLoadingPriority = Application.backgroundLoadingPriority;
                    Application.backgroundLoadingPriority = ThreadPriority.High;
                }
                var loading = LevelFlow.PrepareHandoff(target);
                LevelFlow.ActivateHandoff(target, loading);
                if (target == Rooms.SnowInnGraphHandoff.Target)
                    Rooms.SnowInnGraphHandoff.Begin(loading, snowInnLayout);
                if (loading == null) RestoreLoadingPriority();
                else loading.completed += OnChapterLoaded;
            }
            catch
            {
                RestoreLoadingPriority();
                m_LoadingChapter = false;
                m_ChapterComplete?.SetEnabled(true);
                throw;
            }
        }

        void OnChapterLoaded(AsyncOperation _) => RestoreLoadingPriority();

        // OnDisable normally runs while the outgoing scene unloads, before the
        // next scene starts. Completion covers a retained owner. Both are idempotent.
        void RestoreLoadingPriority()
        {
            if (!m_PreviousLoadingPriority.HasValue) return;
            if (Application.backgroundLoadingPriority == ThreadPriority.High)
                Application.backgroundLoadingPriority = m_PreviousLoadingPriority.Value;
            m_PreviousLoadingPriority = null;
        }

        /// <summary>
        /// Post-game (chapter 5 day ending): back to the hall's south platform, every mechanism and solved puzzle kept;
        /// the night line can still be explored. Continue lands there too.
        /// </summary>
        public void ChooseReturnToExplore()
        {
            if (puzzle == null || !puzzle.CanReturnToExplore) return;
            Debug.Log("[GameMenu] Return to the hall");
            puzzle.RequestReturnToExplore();
        }

        /// <summary>Post-game: the whole level from its start (checkpoint cleared, Day, no stars, no latches).</summary>
        public void ChooseReplayFromStart()
        {
            if (puzzle == null || !puzzle.IsComplete) return;
            Debug.Log("[GameMenu] Replay from the start");
            puzzle.RequestRestart();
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

        public void ChooseUndo()
        {
            if (puzzle == null || !puzzle.CanUndo) return;
            GamePause.Resume();
            puzzle.RequestUndo();
        }

        public void ChooseReset()
        {
            GamePause.Resume();
            if (puzzle != null) puzzle.RequestPlayerReset(); // Ch4: the current zone in levels with zones
        }

        /// <summary>
        /// Ch4 §2.1 pause menu "restart level" (levels with zones): the first click arms it (the button asks for a
        /// second click), the second restarts the whole level and clears the checkpoint. Closing the menu disarms it.
        /// </summary>
        public void ChooseRestart()
        {
            if (puzzle == null || !ZonedLevel || !GamePause.IsPaused) return;
            if (!m_RestartArmed)
            {
                m_RestartArmed = true;
                if (m_Restart != null) m_Restart.text = UiText.Get("pause.restartConfirm");
                return;
            }
            DisarmRestart();
            GamePause.Resume();
            puzzle.RequestRestart();
        }

        void DisarmRestart()
        {
            m_RestartArmed = false;
            if (m_Restart != null) m_Restart.text = UiText.Get("pause.restart");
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
            m_Pause?.Q<Button>("pause-undo")?.SetEnabled(puzzle != null && puzzle.CanUndo);
            // Reset is undoable: right after one the undo button says what it brings back.
            if (PauseMenuVisible && m_Pause != null)
                SetText(m_Pause, "pause-undo", UiText.Get(puzzle != null && puzzle.UndoWouldRevertReset ? "pause.undoReset" : "pause.undo"));
            if (m_Restart != null)
            {
                bool zoned = ZonedLevel;
                m_Restart.style.display = zoned ? DisplayStyle.Flex : DisplayStyle.None;
                if (zoned && m_Pause != null) SetText(m_Pause, "pause-reset", UiText.Get("pause.resetZone"));
            }
            m_Complete?.EnableInClassList(VisibleClass, CompleteScreenVisible);
            m_ChapterComplete?.EnableInClassList(VisibleClass, ChapterCompleteVisible);

            if (PauseMenuVisible && m_PauseKeys != null)
                m_PauseKeys.text = UiText.Get(ZonedLevel ? "pause.keysZone" : "pause.keys", Key("Pause"), Key("ResetPuzzle"))
                    + "    " + UiText.Get("pause.undoKey", Key("Undo"));
            if (CompleteScreenVisible)
            {
                if (m_Stats != null) m_Stats.text = StatsText;
                if (m_CompleteTitle != null && puzzle != null && puzzle.NightEnding)
                    m_CompleteTitle.text = UiText.Get("ending.night.title"); // Ch5 night §4.6 (outside the chapter flow)
                if (m_NewBest != null)
                {
                    m_NewBest.text = NewBestText;
                    m_NewBest.visible = m_NewBest.text.Length > 0;
                }
                if (m_CompleteKeys != null)
                    m_CompleteKeys.text = UiText.Get("complete.keys", Key("ResetPuzzle"), Key("Jump"));
            }
            if (ChapterCompleteVisible && !m_LoadingChapter) UpdateChapterCompleteTexts();
        }

        /// <summary>Keep the school and monument halls visible above the result.</summary>
        public const string LowerThirdClass = "chapter-complete-layer--lower";

        /// <summary>
        /// FOLD / CUT totals for the stats line, appended only when used (ch3 review 2026-12-09: the chapter screen of a
        /// fold-and-cut chapter listed only rotations and links). Chapters without those verbs keep the old line.
        /// </summary>
        public static string VerbCounts(int folds, int cuts) =>
            (folds > 0 ? "    " + UiText.Get("complete.folds", folds) : "")
            + (cuts > 0 ? "    " + UiText.Get("complete.cuts", cuts) : "");

        /// <summary>Chapters whose result screen is a lower third (the rest keep the band through the middle).</summary>
        public static bool LowerThird(int chapterNumber) => chapterNumber is 4 or 5;

        /// <summary>The chapter-complete screen is shown as a lower third (tests).</summary>
        public bool ChapterCompleteLowerThird => m_ChapterComplete != null && m_ChapterComplete.ClassListContains(LowerThirdClass);

        void UpdateChapterCompleteTexts()
        {
            ChapterInfo chapter = Chapters.Of(level.LevelId);
            if (chapter == null) return;
            m_ChapterComplete?.EnableInClassList(LowerThirdClass, LowerThird(Chapters.LookNumberOf(chapter)));
            bool night = puzzle != null && puzzle.NightEnding; // Ch5 night §4.6: the night ending's title and extra line
            if (m_ChapterTitle != null)
                m_ChapterTitle.text = night ? UiText.Get("ending.night.title") : UiText.Get("chapter.complete", Chapters.NumberOf(chapter));
            if (m_ChapterSubtitle != null) m_ChapterSubtitle.text = UiText.Get(chapter.TitleKey);
            if (m_ChapterStats != null)
            {
                float t = LevelFlowDirector.ChapterSeconds;
                string stats = UiText.Get("complete.stats", (int)(t / 60f), (int)(t % 60f),
                    LevelFlowDirector.ChapterRotations, LevelFlowDirector.ChapterConnects)
                    + VerbCounts(LevelFlowDirector.ChapterFolds, LevelFlowDirector.ChapterCuts);
                // Chapters_V2_Design §3: wings never block chapter completion, but the screen lists their completion.
                if (chapter.HasStructure && chapter.Wings.Count > 0)
                    stats += "    " + UiText.Get("chapter.wingProgress",
                        GameProgress.Current.CompletedWingCount(chapter.Id), chapter.Wings.Count);
                if (night) stats += "\n" + UiText.Get("chapter.nightLineComplete");
                m_ChapterStats.text = stats;
            }
            bool explore = puzzle != null && puzzle.CanReturnToExplore;
            foreach (Button b in new[] { m_ChapterReturn, m_ChapterReplay })
                if (b != null) b.style.display = explore ? DisplayStyle.Flex : DisplayStyle.None;
            ChapterInfo next = Chapters.NextChapter(chapter);
            if (m_ChapterContinue != null)
            {
                m_ChapterContinue.visible = next != null;
                m_ChapterContinue.style.display = next != null ? DisplayStyle.Flex : DisplayStyle.None; // no gap in the row
                if (next != null) m_ChapterContinue.text = UiText.Get("chapter.continueNext", Chapters.NumberOf(next));
            }
            AnimateChapterComplete(chapter);
        }

        /// <summary>Global front: the band closes the chapter the way its card opened it: the chapter's accent, the mark
        /// drawing on and the rule growing (unscaled time; the completion screen may pause the game).</summary>
        void AnimateChapterComplete(ChapterInfo chapter)
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            Color accent = ChapterView.Accent(Chapters.LookNumberOf(chapter));
            m_ChapterCompleteShown += Time.unscaledDeltaTime;
            float t = Mathf.Clamp01(m_ChapterCompleteShown / 1.1f);
            float ease = 1f - (1f - t) * (1f - t) * (1f - t);
            if (m_ChapterTitle != null) m_ChapterTitle.style.color = accent;
            var mark = root.Q<LogoMark>("chapter-complete-mark");
            if (mark != null)
            {
                mark.Accent = accent;
                mark.Reveal = t;
            }
            var rule = root.Q("chapter-complete-rule");
            if (rule != null)
            {
                rule.style.backgroundColor = accent;
                rule.style.width = 260f * ease;
            }
        }

        float m_ChapterCompleteShown;

        string Key(string action) => input != null ? input.BindingLabel(action) : "?";
    }
}
