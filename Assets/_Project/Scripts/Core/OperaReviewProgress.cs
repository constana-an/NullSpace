#if NULLSPACE_OPERA_REVIEW
using System;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Core
{
    // Only the chapter review player uses this save or these menu destinations.
    internal static class OperaReviewProgress
    {
        internal const string Opera = "Level_C7_Opera";
        internal const string Street = "Level_ParadoxSanctuary";
        const string StreetSeen = "opera.review.street";
#if NULLSPACE_OPERA_BACKSTAGE
        const string SaveName = "progress-opera-backstage.json";
#else
        const string SaveName = "progress-opera-review.json";
#endif
        internal static bool Tracking { get; private set; }
        internal static bool CanContinue => CheckpointStore.Exists || GameProgress.Current.HasSeen(StreetSeen);
        internal static string ResumeScene => GameProgress.Current.HasSeen(StreetSeen) ? Street : Opera;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Install()
        {
            var args = Environment.GetCommandLineArgs();
            if (Array.IndexOf(args, "-tour") >= 0) return;
            if (Array.IndexOf(args, "-autoplay") >= 0)
            {
                // AutoplaySession owns the rehearsal save and initializes it after scene load.
                Tracking = Array.IndexOf(args, "-operaChapterRoute") >= 0;
                if (Tracking) SceneManager.sceneLoaded += (scene, mode) =>
                {
                    if (scene.name == Street) GameProgress.Current.MarkSeen(StreetSeen);
                };
                return;
            }
            int profile = Array.IndexOf(args, "-operaReviewProfile");
            string directory = profile >= 0 && profile + 1 < args.Length ? args[profile + 1] : Application.persistentDataPath;
            GameProgress.FilePathOverride = Path.Combine(directory, SaveName);
            Tracking = true;
            GameProgress.Reload();
            bool first = true;
            SceneManager.sceneLoaded += (scene, mode) =>
            {
                bool boot = first;
                first = false;
                if (scene.name == Street) GameProgress.Current.MarkSeen(StreetSeen);
                if (boot && scene.name == Opera && ResumeScene == Street && LevelCommandLine.Find(args) == null)
                    SceneManager.LoadSceneAsync(Street);
            };
        }
    }
}
#endif
