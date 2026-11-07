using System.Linq;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Level-to-level flow inside a level scene (SYS-01; chapter-aware per Chapters_Design §3). For a level in
    /// <see cref="LevelSequence"/>:
    ///  - on start: saves it as the level Continue opens, and fades in when it was loaded from black; a chapter's
    ///    first level also starts a new chapter run (resets the chapter totals, logs <c>[Playtest] chapter_start</c>);
    ///  - on completion (the PuzzleDirector has already faded to black): saves the result. The next level inside the
    ///    chapter loads at once, as before. At a chapter end the flow stops: an ending goal hands the scene to the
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

        /// <summary>Completed and loading the next in-chapter level: no completion screen is shown.</summary>
        public bool Advancing { get; private set; }

        // Chapter totals: one run across the levels of a chapter, reset when a chapter starts (Chapters_Design §4
        // shows them on the chapter-complete screen).
        static float s_ChapterSeconds;
        static int s_ChapterRotations;
        static int s_ChapterConnects;

        public static float ChapterSeconds => s_ChapterSeconds;
        public static int ChapterRotations => s_ChapterRotations;
        public static int ChapterConnects => s_ChapterConnects;

        ChapterInfo m_Chapter;

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (level == null) level = LevelInfo.Find();
            if (ending == null) ending = puzzle != null ? puzzle.Ending : FindAnyObjectByType<EndingDirector>();
            if (puzzle != null)
            {
                puzzle.StateChanged += OnStateChanged;
                if (LevelFlow.TakePendingFadeIn()) puzzle.FadeIn(LevelFlow.FadeInSeconds);
            }
            if (level != null && level.InSequence)
            {
                GameProgress.Current.MarkReached(level.LevelId);
                m_Chapter = Chapters.Of(level.LevelId);
                if (m_Chapter != null && Chapters.IndexInChapter(level.LevelId) == 0) BeginChapter();
            }
            if (ending != null) ending.Finished += OnEndingFinished;
        }

        void OnDestroy()
        {
            if (puzzle != null) puzzle.StateChanged -= OnStateChanged;
            if (ending != null) ending.Finished -= OnEndingFinished;
        }

        void BeginChapter()
        {
            s_ChapterSeconds = 0f;
            s_ChapterRotations = 0;
            s_ChapterConnects = 0;
            Debug.Log($"{PlaytestLog.Prefix} chapter_start level={level.LevelId} chapter={m_Chapter.Id}");
        }

        void OnStateChanged(PuzzleState state)
        {
            if (level == null || !level.InSequence) return;
            if (state == PuzzleState.Completing)
            {
                GameProgress.Current.MarkCompleted(level.LevelId, puzzle.CompletionSeconds);
                s_ChapterSeconds += puzzle.CompletionSeconds;
                s_ChapterRotations += puzzle.Rotations;
                s_ChapterConnects += puzzle.Connects;
                bool chapterEnd = NextLevelInChapter == null;
                Advancing = !chapterEnd && NextLevel != null;
                // An ending goal moves on to the EndingDirector right after this state; the chapter is marked
                // complete when the show is over (OnEndingFinished), not here.
                bool endingGoal = puzzle.Goals.Any(g => g != null && g.IsEnding);
                if (chapterEnd && m_Chapter != null && !endingGoal) CompleteChapter();
            }
            else if (state == PuzzleState.Complete && Advancing)
            {
                LevelFlow.LoadLevel(NextLevelInChapter, fadeIn: true);
            }
        }

        void OnEndingFinished()
        {
            if (level == null || !level.InSequence || m_Chapter == null) return;
            if (Chapters.NextLevelInChapter(level.LevelId) == null) CompleteChapter();
        }

        void CompleteChapter()
        {
            GameProgress.Current.MarkChapterCompleted(m_Chapter.Id);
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
        }
    }
}
