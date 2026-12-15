using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Core
{
    /// <summary>
    /// Scene changes between the main menu and the levels (SYS-01). Every load goes through here so pause is cleared
    /// and the next level knows it should fade in from black (the level it came from has already faded out).
    /// </summary>
    public static class LevelFlow
    {
        public const float FadeInSeconds = 0.6f;

        /// <summary>Set by a load that arrives from black; the next level's <c>LevelFlowDirector</c> takes it.</summary>
        public static bool PendingFadeIn { get; private set; }

        public static bool TakePendingFadeIn()
        {
            bool pending = PendingFadeIn;
            PendingFadeIn = false;
            return pending;
        }

        public static void LoadLevel(string levelId, bool fadeIn = true)
        {
            GamePause.Resume();
            if (levelId == OperaSanctuaryProgress.Street && OperaSanctuaryProgress.Load() == null)
                OperaSanctuaryProgress.StartSanctuary();
            PendingFadeIn = fadeIn;
            Debug.Log($"[LevelFlow] Loading {levelId}");
            SceneManager.LoadScene(levelId);
        }

        // Begin only once the goal has committed, never when the desk merely opens
        // the door. A held asynchronous operation would otherwise block later loads.
        internal static AsyncOperation PrepareHandoff(string levelId)
        {
            Rendering.FrameTimeProbe.Handoff(levelId, false);
            var loading = SceneManager.LoadSceneAsync(levelId);
            if (loading != null) loading.allowSceneActivation = false;
            return loading;
        }

        internal static void ActivateHandoff(string levelId, AsyncOperation loading)
        {
            Rendering.FrameTimeProbe.Handoff(levelId, true);
            if (loading == null) { LoadLevel(levelId); return; }
            GamePause.Resume();
            PendingFadeIn = true;
            Debug.Log($"[LevelFlow] Loading {levelId}");
            loading.allowSceneActivation = true;
            // Only after the player commits. Keep audio generation inside the
            // measured handoff, with no extra frame or activation gate.
            if (levelId == "Level_C6_SnowInn" && !loading.isDone)
            {
                Audio.AmbientDirector.PrepareDrone(levelId, loading);
                Rooms.FallFeedback.PrepareWind(loading);
                Rendering.SnowInnFootprintPresenter.PrepareSounds(loading);
            }
        }

        public static void LoadMainMenu()
        {
            GamePause.Resume();
            PendingFadeIn = false;
            Debug.Log("[LevelFlow] Main menu");
            SceneManager.LoadScene(LevelSequence.MainMenuScene);
        }

        /// <summary>New game: the first level (records of finished levels are kept for level select).</summary>
        public static void NewGame()
        {
            if (!CheckpointStore.TryClear()) return; // Never resume a stale checkpoint on a new run.
            GameProgress.Current.ClearSeen(); // ch5 A8: one-shot moments (the dome closing) play again
#if NULLSPACE_OPERA_REVIEW
            LoadLevel(OperaReviewProgress.Opera);
#else
            LoadLevel(LevelSequence.First);
#endif
        }

        /// <summary>The saved level, or the first one when there is no save.</summary>
        public static string ContinueTarget
        {
            get
            {
                var progress = GameProgress.Current;
                string level = progress.HasContinue ? progress.CurrentLevel : LevelSequence.First;
                return level == OperaSanctuaryProgress.Opera && OperaSanctuaryProgress.Load() != null
                    ? OperaSanctuaryProgress.Street : level;
            }
        }

        // Only a deliberate selection can replace the sanctuary checkpoint.
        static bool? gardenReplay;
        public static bool EnterGarden(bool replay = false)
        {
            const string id = NullSpace.Playtests.C8Trial.LevelId;
            if (!GameProgress.Current.IsLevelUnlocked(id) || !Application.CanStreamedLevelBeLoaded(id) ||
                !GameProgress.Current.RetrySave()) return false;
            gardenReplay = replay;
            LoadLevel(id);
            return true;
        }

        internal static bool TakeGardenEntry(out bool replay)
        {
            bool selected = gardenReplay.HasValue;
            replay = gardenReplay == true;
            gardenReplay = null;
            return selected;
        }

        public static void Continue()
        {
#if NULLSPACE_OPERA_REVIEW
            LoadLevel(OperaReviewProgress.ResumeScene);
#else
            if (ContinueTarget == NullSpace.Playtests.C8Trial.LevelId) EnterGarden();
            else if (ContinueTarget == TideCampaign.LevelId) TideCampaign.Enter();
            else LoadLevel(ContinueTarget);
#endif
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            gardenReplay = null;
            PendingFadeIn = false;
        }
    }
}
