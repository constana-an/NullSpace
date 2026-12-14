using System;
using UnityEngine;

namespace NullSpace.Core
{
    // The street is the second scene of the same chapter entry. Its checkpoint carries
    // the theatre run's counters until the player reaches the tower.
    [Serializable]
    public sealed class OperaSanctuaryProgress
    {
        public const string Opera = "Level_C7_Opera";
        public const string Street = "Level_ParadoxSanctuary";
        const string Version = "opera-street-v1";

        public string levelId = Street;
        public string layoutHash = Version;
        public string landing;
        public float seconds;
        public int moves;
        public int previousCompletions;

        public bool Finished => (GameProgress.Current.Record(Opera)?.completions ?? 0) > previousCompletions;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void SelectCandidateProfile()
        {
            var args = Environment.GetCommandLineArgs();
            int i = Array.IndexOf(args, "-operaCandidateProfile");
            // BuildTour and autoplay both select their own files within the candidate profile.
            if (i < 0 || i + 1 >= args.Length || Array.IndexOf(args, "-autoplay") >= 0
                || Array.IndexOf(args, "-tour") >= 0) return;
            GameProgress.FilePathOverride = System.IO.Path.Combine(args[i + 1], GameProgress.FileName);
            GameProgress.Reload();
        }

        public static void Begin(float elapsed, int moveCount)
        {
            new OperaSanctuaryProgress {
                seconds = elapsed,
                moves = moveCount,
                previousCompletions = GameProgress.Current.Record(Opera)?.completions ?? 0
            }.Save();
        }

        public static OperaSanctuaryProgress Load() =>
            CheckpointStore.TryLoad(Street, Version, out string json, quietOtherLevel: true)
                ? JsonUtility.FromJson<OperaSanctuaryProgress>(json) : null;

        public void Save() => CheckpointStore.Save(JsonUtility.ToJson(this));

        public void Complete()
        {
            var progress = GameProgress.Current;
            if (!Finished) progress.MarkCompleted(Opera, seconds, moves, advance: false);
            var chapter = Chapters.Of(Opera);
            if (chapter != null && !progress.IsChapterCompleted(chapter.Id))
                progress.MarkChapterCompleted(chapter.Id);
        }
    }
}
