using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Puzzles
{
    /// <summary>
    /// Level-to-level flow inside a level scene (SYS-01). For a level in <see cref="LevelSequence"/>:
    ///  - on start: saves it as the level Continue opens, and fades in when it was loaded from black;
    ///  - on completion (the PuzzleDirector has already faded to black): saves the result and loads the next level,
    ///    which fades in. The last level keeps the completion screen (with "main menu").
    /// Prototype_01 and the sandboxes are not in the sequence: nothing is saved and the completion screen stays, as before.
    /// </summary>
    public class LevelFlowDirector : MonoBehaviour
    {
        [SerializeField] PuzzleDirector puzzle;
        [SerializeField] LevelInfo level;

        public PuzzleDirector Puzzle { get => puzzle; set => puzzle = value; }
        public LevelInfo Level { get => level; set => level = value; }

        /// <summary>The next level when this one is completed; null at the end of the sequence or outside it.</summary>
        public string NextLevel => level != null ? LevelSequence.Next(level.LevelId) : null;

        /// <summary>Completed and loading the next level: the completion screen is not shown.</summary>
        public bool Advancing { get; private set; }

        void Start()
        {
            if (puzzle == null) puzzle = FindAnyObjectByType<PuzzleDirector>();
            if (level == null) level = LevelInfo.Find();
            if (puzzle != null)
            {
                puzzle.StateChanged += OnStateChanged;
                if (LevelFlow.TakePendingFadeIn()) puzzle.FadeIn(LevelFlow.FadeInSeconds);
            }
            if (level != null && level.InSequence) GameProgress.Current.MarkReached(level.LevelId);
        }

        void OnDestroy()
        {
            if (puzzle != null) puzzle.StateChanged -= OnStateChanged;
        }

        void OnStateChanged(PuzzleState state)
        {
            if (level == null || !level.InSequence) return;
            if (state == PuzzleState.Completing)
            {
                GameProgress.Current.MarkCompleted(level.LevelId, puzzle.CompletionSeconds);
                Advancing = NextLevel != null;
            }
            else if (state == PuzzleState.Complete && Advancing)
            {
                LevelFlow.LoadLevel(NextLevel, fadeIn: true);
            }
        }
    }
}
