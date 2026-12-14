using System;
using UnityEngine;

namespace NullSpace.Core
{
    // Keep the original envelope so v1 landings remain readable.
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
        public bool separate, opened;

        public bool Finished => (GameProgress.Current.Record(Street)?.completions ?? 0) > previousCompletions;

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
            var progress = GameProgress.Current;
            progress.MarkCompleted(Opera, elapsed, moveCount);
            progress.MarkChapterCompleted(Chapters.Of(Opera).Id);
            StartSanctuary();
        }

        public static void StartSanctuary()
        {
            var progress = GameProgress.Current;
            if (progress.CurrentLevel != Street) progress.MarkReached(Street);
            new OperaSanctuaryProgress {
                separate = true,
                previousCompletions = progress.Record(Street)?.completions ?? 0
            }.Save();
        }

        public static OperaSanctuaryProgress Load() =>
            CheckpointStore.TryLoad(Street, Version, out string json, quietOtherLevel: true)
                ? JsonUtility.FromJson<OperaSanctuaryProgress>(json) : null;

        // Upgrade only on actual entry. Looking at Continue must not overwrite a save.
        public void Resume()
        {
            if (separate) return;
            var progress = GameProgress.Current;
            if (!progress.IsChapterCompleted("ch7"))
            {
                progress.MarkCompleted(Opera, seconds, moves);
                progress.MarkChapterCompleted(Chapters.Of(Opera).Id);
            }
            progress.MarkReached(Street);
            opened = separate = true;
            seconds = 0f;
            moves = 0;
            Save();
        }

        public void Save() => CheckpointStore.Save(JsonUtility.ToJson(this));

        public void Complete()
        {
            var progress = GameProgress.Current;
            if (!Finished)
            {
                Save();
                progress.MarkCompleted(Street, seconds, moves, advance: false);
            }
            var chapter = Chapters.Of(Street);
            if (chapter != null && !progress.IsChapterCompleted(chapter.Id))
                progress.MarkChapterCompleted(chapter.Id);
        }
    }
}
