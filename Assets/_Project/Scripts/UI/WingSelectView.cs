using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Puzzles;
using UnityEngine;
using UnityEngine.UIElements;

namespace NullSpace.UI
{
    /// <summary>
    /// Wing select screen (Chapters_V2_Design §4): completing the last teaching level or a wing's last level shows
    /// this screen instead of advancing — one card per wing (letter, title, subtitle, n/m completion, a tick when the
    /// wing is complete; wings stay replayable) plus the FINALE card, greyed with "COMPLETE n MORE WING(S)" until
    /// <see cref="GameProgress.IsFinaleUnlocked"/> holds. MAIN MENU leaves the chapter. The layer comes from
    /// WingSelect.uxml, instantiated by HUD.uxml; generated scenes stay byte-identical and reduced motion shows the
    /// same screen with no fade-in. Added at runtime by <see cref="GameMenuView"/>, like the chapter title card.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public class WingSelectView : MonoBehaviour
    {
        const string VisibleClass = "menu-layer--visible";
        const string DoneClass = "wing-card--done";
        const string FinaleClass = "wing-card--finale";

        VisualElement m_Layer, m_Cards;
        Label m_Kicker, m_Title;
        Button m_MainMenu;
        PuzzleDirector m_Puzzle;
        LevelFlowDirector m_Flow;
        LevelInfo m_Level;
        ChapterInfo m_Chapter;
        bool m_WasVisible;

        /// <summary>The wing select screen is on screen (tests wait for it; autoplay picks through it).</summary>
        public bool Visible { get; private set; }
        /// <summary>The chapter whose wings are on offer; null outside a structured chapter.</summary>
        public ChapterInfo Chapter => m_Chapter;

        void OnEnable()
        {
            VisualElement root = GetComponent<UIDocument>().rootVisualElement;
            m_Layer = root.Q("wing-select-layer");
            if (m_Layer == null) return;
            m_Kicker = m_Layer.Q<Label>("wing-select-kicker");
            m_Title = m_Layer.Q<Label>("wing-select-title");
            m_Cards = m_Layer.Q("wing-select-cards");
            m_MainMenu = m_Layer.Q<Button>("wing-select-mainmenu");
            if (m_MainMenu != null)
            {
                m_MainMenu.clicked += ChooseMainMenu;
                UiSounds.Attach(m_MainMenu);
            }
            UiText.LanguageChanged += OnLanguageChanged;
        }

        void OnDisable()
        {
            UiText.LanguageChanged -= OnLanguageChanged;
            if (m_MainMenu != null) m_MainMenu.clicked -= ChooseMainMenu;
        }

        void Start()
        {
            if (m_Puzzle == null) m_Puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (m_Flow == null) m_Flow = FindAnyObjectByType<LevelFlowDirector>();
            if (m_Level == null) m_Level = LevelInfo.Find();
            m_Chapter = m_Level != null && m_Level.InSequence ? Chapters.Of(m_Level.LevelId) : null;
            if (m_Chapter == null || !m_Chapter.HasStructure) m_Chapter = null;
            ApplyTexts();
        }

        void OnLanguageChanged()
        {
            ApplyTexts();
            if (Visible) Build();
        }

        void ApplyTexts()
        {
            if (m_Layer == null) return;
            if (m_Kicker != null && m_Chapter != null)
                m_Kicker.text = UiText.Get("chapter.cardKicker", Chapters.NumberOf(m_Chapter));
            if (m_Title != null) m_Title.text = UiText.Get("wingselect.title");
            if (m_MainMenu != null) m_MainMenu.text = UiText.Get("pause.mainMenu");
        }

        void Update()
        {
            if (m_Layer == null) return;
            bool visible = m_Chapter != null && m_Puzzle != null && m_Puzzle.IsComplete && !GamePause.IsPaused
                           && (m_Flow == null || !m_Flow.Advancing)
                           && Chapters.NeedsWingSelect(m_Level.LevelId);
            Visible = visible;
            m_Layer.EnableInClassList(VisibleClass, visible);
            if (visible && !m_WasVisible)
            {
                // Built once per showing; OnLanguageChanged rebuilds while visible.
                Build();
                Debug.Log($"{PlaytestLog.Prefix} wing_select level={m_Level.LevelId} chapter={m_Chapter.Id}");
                FocusFirstCard();
            }
            else if (!visible && m_WasVisible)
            {
                // No hidden button keeps keyboard focus (UI navigation would otherwise still reach it).
                m_Layer.focusController?.focusedElement?.Blur();
            }
            m_WasVisible = visible;
        }

        void Build()
        {
            if (m_Cards == null || m_Chapter == null) return;
            m_Cards.Clear();
            GameProgress progress = GameProgress.Current;
            foreach (WingInfo wing in m_Chapter.Wings)
            {
                WingInfo captured = wing;
                bool done = progress.IsWingCompleted(m_Chapter.Id, wing.Id);
                int finished = 0;
                foreach (string levelId in wing.Levels)
                    if (progress.IsCompleted(levelId)) finished++;
                var card = new Button(() => ChooseWing(captured.Id)) { name = "wing-card-" + wing.Id };
                card.AddToClassList("wing-card");
                if (done) card.AddToClassList(DoneClass);
                card.Add(WingLabel(wing.Letter, "wing-card__letter"));
                var body = new VisualElement { name = "wing-card-body-" + wing.Id };
                body.AddToClassList("wing-card__body");
                body.Add(WingLabel(UiText.Get(wing.TitleKey), "wing-card__title"));
                body.Add(WingLabel(UiText.Get(wing.SubtitleKey), "wing-card__sub"));
                card.Add(body);
                var state = new VisualElement();
                state.AddToClassList("wing-card__state");
                state.Add(WingLabel(UiText.Get("chapter.progress", finished, wing.Levels.Count), "wing-card__progress"));
                card.Add(state);
                card.Add(CheckElement());
                UiSounds.Attach(card);
                m_Cards.Add(card);
            }

            // FINALE card: visible right away, greyed until the wing requirement is met (contract §4, §7: the greyed
            // card is part of the observable screen).
            bool finaleOpen = progress.IsFinaleUnlocked(m_Chapter.Id);
            var finale = new Button(() => ChooseFinale()) { name = "wing-card-finale" };
            finale.AddToClassList("wing-card");
            finale.AddToClassList(FinaleClass);
            finale.SetEnabled(finaleOpen);
            finale.Add(WingLabel("F", "wing-card__letter"));
            var finaleBody = new VisualElement();
            finaleBody.AddToClassList("wing-card__body");
            finaleBody.Add(WingLabel(UiText.Get("wingselect.finale"), "wing-card__title"));
            string finaleSub = finaleOpen
                ? LevelSequence.DisplayName(progress.FirstIncompleteFinale(m_Chapter) ?? m_Chapter.Finale)
                : UiText.Get("wingselect.finaleLocked",
                    Mathf.Max(0, m_Chapter.WingsRequired - progress.CompletedWingCount(m_Chapter.Id)));
            finaleBody.Add(WingLabel(finaleSub, "wing-card__sub"));
            finale.Add(finaleBody);
            // Unlocked is not finished (ch3 review 2026-12-09: a freshly unlocked finale read "COMPLETE"): an open
            // finale shows its level progress like a wing card, and "COMPLETE" + check only once every finale level is done.
            int finaleFinished = 0;
            foreach (string levelId in m_Chapter.FinaleLevels)
                if (progress.IsCompleted(levelId)) finaleFinished++;
            bool finaleDone = m_Chapter.FinaleLevels.Count > 0 && finaleFinished == m_Chapter.FinaleLevels.Count;
            if (finaleDone) finale.AddToClassList(DoneClass);
            var finaleState = new VisualElement();
            finaleState.AddToClassList("wing-card__state");
            string finaleProgress = !finaleOpen ? UiText.Get("menu.locked")
                : finaleDone ? UiText.Get("wingselect.done")
                : UiText.Get("chapter.progress", finaleFinished, m_Chapter.FinaleLevels.Count);
            finaleState.Add(WingLabel(finaleProgress, "wing-card__progress"));
            finale.Add(finaleState);
            if (finaleOpen) finale.Add(CheckElement());
            UiSounds.Attach(finale);
            m_Cards.Add(finale);
        }

        static Label WingLabel(string text, string styleClass)
        {
            var label = new Label(text);
            label.AddToClassList(styleClass);
            label.pickingMode = PickingMode.Ignore;
            return label;
        }

        static VisualElement CheckElement()
        {
            var check = new VisualElement();
            check.AddToClassList("wing-card__check");
            var shortBar = new VisualElement();
            shortBar.AddToClassList("wing-card__check-bar");
            shortBar.AddToClassList("wing-card__check-bar--short");
            var longBar = new VisualElement();
            longBar.AddToClassList("wing-card__check-bar");
            longBar.AddToClassList("wing-card__check-bar--long");
            check.Add(shortBar);
            check.Add(longBar);
            return check;
        }

        void FocusFirstCard()
        {
            if (m_Cards == null || m_Cards.childCount == 0) return;
            if (m_Cards[0] is Button first) first.Focus();
        }

        /// <summary>Picks a wing: loads its first uncompleted level (the first one when the wing is fully done).</summary>
        public bool ChooseWing(string wingId)
        {
            if (m_Chapter == null || wingId == null) return false;
            WingInfo wing = null;
            foreach (WingInfo candidate in m_Chapter.Wings)
                if (candidate.Id == wingId) { wing = candidate; break; }
            if (wing == null || wing.Levels.Count == 0) return false;
            GameProgress progress = GameProgress.Current;
            foreach (string levelId in wing.Levels)
                if (!progress.IsCompleted(levelId))
                {
                    Debug.Log($"[WingSelect] Wing {wing.Id} -> {levelId}");
                    LevelFlow.LoadLevel(levelId, fadeIn: true);
                    return true;
                }
            Debug.Log($"[WingSelect] Wing {wing.Id} complete -> replay {wing.Levels[0]}");
            LevelFlow.LoadLevel(wing.Levels[0], fadeIn: true);
            return true;
        }

        /// <summary>Picks the first unfinished finale level (or replays from the first); ignored while locked.</summary>
        public bool ChooseFinale()
        {
            if (m_Chapter == null) return false;
            GameProgress progress = GameProgress.Current;
            if (!progress.IsFinaleUnlocked(m_Chapter.Id)) return false;
            string target = progress.FirstIncompleteFinale(m_Chapter) ?? m_Chapter.Finale;
            Debug.Log($"[WingSelect] Finale -> {target}");
            LevelFlow.LoadLevel(target, fadeIn: true);
            return true;
        }

        /// <summary>Starts <paramref name="levelId"/> through this screen (the wing holding it, or the finale).</summary>
        public bool ChooseLevel(string levelId)
        {
            if (m_Chapter == null || levelId == null) return false;
            if (m_Chapter.IsFinaleLevel(levelId)) return ChooseFinale();
            WingInfo wing = Chapters.WingOf(levelId);
            return wing != null && ChooseWing(wing.Id);
        }

        /// <summary>Back to the main menu (progress is already saved).</summary>
        public void ChooseMainMenu()
        {
            Debug.Log("[WingSelect] Main menu");
            LevelFlow.LoadMainMenu();
        }
    }
}
