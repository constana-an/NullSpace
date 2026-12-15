using System.Collections;
using UnityEngine;

namespace NullSpace.Core
{
    // The authored level lives in a separate assembly. Keep the dependency one-way.
    public interface ITideRoute
    {
        IEnumerator PlayRoute();
        bool RoutePassed { get; }
    }

    public static class TideCampaign
    {
        public const string LevelId = "Level_C9_AfterTheTide";
        public const string ChapterId = "ch9";
        public const string ScenePath = "Assets/ATTReview/P12/" + LevelId + ".unity";
        static string entryProfile;
        static bool restart;

        public static bool Enter(bool fromSelection = false)
        {
            var p = GameProgress.Current;
            if (!p.IsLevelUnlocked(LevelId) || !Application.CanStreamedLevelBeLoaded(LevelId)
                || !CheckpointStore.Retry() || !p.RetrySave()) return false;
            restart = fromSelection && p.IsCompleted(LevelId);
            entryProfile = GameProgress.FilePath;
            try { LevelFlow.LoadLevel(LevelId); }
            catch { Reset(); throw; }
            return true;
        }

        public static bool Consume(out bool startOver)
        {
            bool entered = entryProfile == GameProgress.FilePath && GameProgress.Current.IsLevelUnlocked(LevelId);
            startOver = entered && restart;
            Reset();
            return entered;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { entryProfile = null; restart = false; }
    }
}
