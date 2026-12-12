using System.Linq;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Level-to-level flow inside a level scene (SYS-01; chapter-aware per Chapters_Design §3, wings per
    /// Chapters_V2_Design §3). For a level in <see cref="LevelSequence"/>:
    ///  - on start: saves it as the level Continue opens, and fades in when it was loaded from black; a chapter's
    ///    first level also starts a new chapter run (resets the chapter totals, logs <c>[Playtest] chapter_start</c>);
    ///    a wing's first level starts a new wing run (<c>wing_start</c>);
    ///  - on completion (the PuzzleDirector has already faded to black): saves the result. The next level inside the
    ///    teaching or a wing loads at once, as before; completing the last teaching level or a wing's last level of a
    ///    winged chapter stops at the wing select screen instead (<see cref="WingSelectPoint"/>), and a completed
    ///    wing logs <c>wing_complete</c>. At a chapter end the flow stops: an ending goal hands the scene to the
    ///    <see cref="EndingDirector"/> (which marks the chapter complete when the show is over and returns to the
    ///    main menu); any other chapter end keeps the chapter-complete screen, whose buttons move on.
    /// Both chapter ends log <c>[Playtest] chapter_complete</c>. Prototype_01 and the sandboxes are not in the
    /// sequence: nothing is saved and the completion screen stays, as before.
    /// </summary>
    public class LevelFlowDirector : MonoBehaviour
    {
        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] LevelInfo level;
        [SerializeField] EndingDirector ending;

        public PuzzleDirector Puzzle { get => puzzle; set => puzzle = value; }
        public LevelInfo Level { get => level; set => level = value; }
        public EndingDirector Ending { get => ending; set => ending = value; }

        /// <summary>The next level in the whole sequence; null at the very end or outside it (unchanged API).</summary>
        public string NextLevel => level != null ? LevelSequence.Next(level.LevelId) : null;

        /// <summary>The next level inside this level's chapter; null at a chapter end (or outside the sequence).</summary>
        public string NextLevelInChapter => level != null ? Chapters.NextLevelInChapter(level.LevelId) : null;

        /// <summary>
        /// The v2 flow target (Chapters_V2_Design §3): the next teaching level, the next wing level, the finale when
        /// the chapter has no wings — or null, when completing this level hands over to the wing select screen
        /// (teaching end / wing end of a winged chapter). Chapters without a structure keep the v1 in-chapter next.
        /// </summary>
        string GoalScene => puzzle != null ? puzzle.Graph?.Layout?.goal?.nextScene : null;
        public string AdvanceTarget => !string.IsNullOrEmpty(GoalScene) ? GoalScene : level != null ? Chapters.NextLevel(level.LevelId) : null;

        /// <summary>Completing this level shows the wing select screen (teaching end or wing end of a winged chapter).</summary>
        public bool WingSelectPoint =>
            level != null && level.InSequence && Chapters.NeedsWingSelect(level.LevelId);

        /// <summary>Completed and loading the next in-chapter level: no completion screen is shown.</summary>
        public bool Advancing { get; private set; }
        /// <summary>This run improved either saved best (including the first recorded result).</summary>
        public bool RecordImproved { get; private set; }

        // Chapter totals: one run across the levels of a chapter, reset when a chapter starts (Chapters_Design §4
        // shows them on the chapter-complete screen). Wing totals: one run across a wing's levels, reset when a
        // wing's first level starts (Chapters_V2_Design §5 logs wing_start / wing_complete).
        static float s_ChapterSeconds;
        static int s_ChapterRotations;
        static int s_ChapterConnects;
        static int s_ChapterFolds;
        static int s_ChapterCuts;
        static string s_RunChapter;
        static readonly System.Collections.Generic.HashSet<string> s_RunLevels = new System.Collections.Generic.HashSet<string>();
        static string s_WingId;
        static float s_WingSeconds;

        public static float ChapterSeconds => s_ChapterSeconds;
        public static int ChapterRotations => s_ChapterRotations;
        public static int ChapterConnects => s_ChapterConnects;
        public static int ChapterFolds => s_ChapterFolds;
        public static int ChapterCuts => s_ChapterCuts;
        public static float WingSeconds => s_WingSeconds;

        ChapterInfo m_Chapter;
        AsyncOperation m_StreetLoad;

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (level == null) level = LevelInfo.Find();
            if (ending == null) ending = puzzle != null ? puzzle.Ending : FindAnyObjectByType<EndingDirector>();
            if (puzzle != null)
            {
                puzzle.StateChanged += OnStateChanged;
                puzzle.ReturnedToExplore += OnReturnedToExplore;
                if (LevelFlow.TakePendingFadeIn()) puzzle.FadeIn(LevelFlow.FadeInSeconds);
            }
            if (level != null && level.InSequence)
            {
                GameProgress.Current.MarkReached(level.LevelId);
                m_Chapter = Chapters.Of(level.LevelId);
                if (m_Chapter != null && Chapters.IndexInChapter(level.LevelId) == 0) BeginChapter();
                else if (m_Chapter != null && (s_RunChapter != m_Chapter.Id || s_RunLevels.Contains(level.LevelId)))
                    StartPartialRun(); // level select / replay: the chapter totals cover this run only
                if (m_Chapter != null) BeginWingIfNeeded();
            }
            if (ending != null) ending.Finished += OnEndingFinished;
        }

        void OnDestroy()
        {
            if (m_StreetLoad != null) m_StreetLoad.allowSceneActivation = true;
            if (puzzle != null)
            {
                puzzle.StateChanged -= OnStateChanged;
                puzzle.ReturnedToExplore -= OnReturnedToExplore;
            }
            if (ending != null) ending.Finished -= OnEndingFinished;
        }

        void BeginChapter()
        {
            StartPartialRun();
            Debug.Log($"{PlaytestLog.Prefix} chapter_start level={level.LevelId} chapter={m_Chapter.Id}");
        }

        /// <summary>
        /// Starts a new chapter run: zero totals. A run is the levels of one chapter played one after another in this
        /// session; entering a level of another chapter, or one already completed in the current run (level select
        /// replay of the finale), starts a new run, so the chapter-complete stats never add up two playthroughs.
        /// </summary>
        void StartPartialRun()
        {
            s_ChapterSeconds = 0f;
            s_ChapterRotations = 0;
            s_ChapterConnects = 0;
            s_ChapterFolds = 0;
            s_ChapterCuts = 0;
            s_RunChapter = m_Chapter.Id;
            s_RunLevels.Clear();
        }

        // Chapters_V2_Design §5: entering a wing's first level starts a new wing run (and logs wing_start).
        void BeginWingIfNeeded()
        {
            WingInfo wing = Chapters.WingOf(level.LevelId);
            if (wing == null || wing.Levels.Count == 0 || wing.Levels[0] != level.LevelId) return;
            if (s_WingId == wing.Id) return;
            s_WingId = wing.Id;
            s_WingSeconds = 0f;
            Debug.Log($"{PlaytestLog.Prefix} wing_start level={level.LevelId} wing={wing.Id}");
        }

        void OnStateChanged(PuzzleState state)
        {
            if (level == null) return;
            if (level.LevelId == OperaSanctuaryProgress.Opera && GoalScene == OperaSanctuaryProgress.Street)
            {
                Advancing = state == PuzzleState.Completing || state == PuzzleState.Complete;
                if (state == PuzzleState.Completing && m_StreetLoad == null)
                {
                    // V12: warm the street's pipeline states during the changeover. Request it before the scene: async
                    // loads run in request order, and behind the scene it only arrived after the crossing.
                    Rendering.PsoWarmup.Prewarm(GoalScene);
                    m_StreetLoad = LevelFlow.PrepareHandoff(GoalScene);
                }
                if (state == PuzzleState.Complete)
                {
#if !NULLSPACE_OPERA_REVIEW
                    OperaSanctuaryProgress.Begin(puzzle.CompletionSeconds, puzzle.Moves);
#endif
                    NullSpace.Playtests.ParadoxStreetArrival.CarryView(puzzle.Player);
                    puzzle.Graph.GetComponent<Audio.OperaChangeoverAudio>()?.CarryStreetLoop();
                    LevelFlow.ActivateHandoff(GoalScene, m_StreetLoad);
                    m_StreetLoad = null;
                }
                return;
            }
            if (!level.InSequence)
            {
                if (!string.IsNullOrEmpty(GoalScene))
                {
                    Advancing = state == PuzzleState.Completing || state == PuzzleState.Complete;
                    if (state == PuzzleState.Complete) LevelFlow.LoadLevel(GoalScene);
                }
                return;
            }
            if (state == PuzzleState.Completing)
            {
                int moves = puzzle.Moves;
                GameProgress.LevelRecord previous = GameProgress.Current.Record(level.LevelId);
                RecordImproved = previous == null || previous.bestSeconds <= 0f
                    || puzzle.CompletionSeconds < previous.bestSeconds
                    || previous.bestMoves < 0 || moves < previous.bestMoves;
                GameProgress.Current.MarkCompleted(level.LevelId, puzzle.CompletionSeconds, moves);
                if (m_Chapter != null) s_RunLevels.Add(level.LevelId);
                s_ChapterSeconds += puzzle.CompletionSeconds;
                s_ChapterRotations += puzzle.Rotations;
                s_ChapterConnects += puzzle.Connects;
                s_ChapterFolds += puzzle.Folds;
                s_ChapterCuts += puzzle.Cuts;
                // Wing totals: every completed wing level adds its time to the current wing run, which begins at the
                // wing's first level (BeginWingIfNeeded) and survives a puzzle reset (Chapters_V2_Design §5).
                WingInfo completedWing = m_Chapter != null ? Chapters.WingOf(level.LevelId) : null;
                if (completedWing != null) s_WingSeconds += puzzle.CompletionSeconds;
                bool chapterEnd = NextLevelInChapter == null;
                // V12 (01): warm the next scene's recorded pipeline states on a worker job while this level's
                // completion / results screen is still up, so its first rendered frame does not create them.
                Rendering.PsoWarmup.Prewarm(!string.IsNullOrEmpty(GoalScene) ? GoalScene
                    : !chapterEnd ? AdvanceTarget
                    : Chapters.NextChapter(m_Chapter)?.Levels.FirstOrDefault());
                // A wing-select point stops here: no auto-advance, the wing select screen takes over
                // (Chapters_V2_Design §3). Everything else with a v2 next level advances as before.
                Advancing = !string.IsNullOrEmpty(GoalScene) || (!chapterEnd && !WingSelectPoint && AdvanceTarget != null);
                // An ending goal moves on to the EndingDirector right after this state; the chapter is marked
                // complete when the show is over (OnEndingFinished), not here.
                bool endingGoal = puzzle.Goals.Any(g => g != null && g.IsEnding);
                if (chapterEnd && m_Chapter != null && !endingGoal) CompleteChapter();
                CompleteWingIfNeeded();
            }
            else if (state == PuzzleState.Complete && Advancing)
            {
                LevelFlow.LoadLevel(AdvanceTarget, fadeIn: true);
            }
            else if (state == PuzzleState.Playing) RecordImproved = false;
        }

        // Chapters_V2_Design §5: finishing a wing's last level logs wing_complete with the whole run's time
        // (every wing level added its CompletionSeconds when completed; also when the wing is replayed).
        void CompleteWingIfNeeded()
        {
            if (m_Chapter == null || !m_Chapter.HasStructure) return;
            WingInfo wing = Chapters.WingOf(level.LevelId);
            if (wing == null || wing.Levels.Count == 0 || wing.Levels[wing.Levels.Count - 1] != level.LevelId)
                return;
            if (!GameProgress.Current.IsWingCompleted(m_Chapter.Id, wing.Id)) return;
            Debug.Log($"{PlaytestLog.Prefix} wing_complete level={level.LevelId} wing={wing.Id} " +
                      $"time={s_WingSeconds:F2} levels={wing.Levels.Count}");
            s_WingId = null;
        }

        /// <summary>
        /// Post-game "return to the hall" (user 2026-11-29): Continue opens this level again (a chapter end may have moved
        /// it on to the next chapter; the chapter stays completed and the next one unlocked). The chapter totals start
        /// over, so a later completion does not add the first run's time twice.
        /// </summary>
        void OnReturnedToExplore(string checkpointId)
        {
            if (level == null || !level.InSequence) return;
            GameProgress.Current.MarkReached(level.LevelId);
            if (m_Chapter != null) StartPartialRun();
            Debug.Log($"{PlaytestLog.Prefix} chapter_explore level={level.LevelId} checkpoint={checkpointId}");
        }

        void OnEndingFinished()
        {
            if (level == null || !level.InSequence || m_Chapter == null) return;
            if (Chapters.NextLevelInChapter(level.LevelId) == null) CompleteChapter();
        }

        void CompleteChapter()
        {
            GameProgress.Current.MarkChapterCompleted(m_Chapter.Id);
            // Continue moves on to the next published chapter (2026-11-18): after 06 the main menu offers chapter 2,
            // not the finished finale.
            ChapterInfo next = Chapters.NextChapter(m_Chapter);
            if (next != null && next.Levels.Count > 0) GameProgress.Current.MarkReached(next.Levels[0]);
            Debug.Log($"{PlaytestLog.Prefix} chapter_complete level={level.LevelId} chapter={m_Chapter.Id} " +
                      $"time={s_ChapterSeconds:F2} levels={m_Chapter.Levels.Count}");
        }

        // Domain reload may be off in the Editor.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            s_ChapterSeconds = 0f;
            s_ChapterRotations = 0;
            s_ChapterConnects = 0;
            s_ChapterFolds = 0;
            s_ChapterCuts = 0;
            s_WingId = null;
            s_WingSeconds = 0f;
            s_RunChapter = null;
            s_RunLevels.Clear();
        }
    }
}
