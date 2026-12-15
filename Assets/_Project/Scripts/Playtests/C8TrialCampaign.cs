using System;
using NullSpace.Core;
using UnityEngine;

namespace NullSpace.Playtests
{
    public sealed partial class C8Trial
    {
        public const string LevelId = "Level_C8_BorrowedScenery";
        bool campaign, trackProgress;
        int previousCompletions, moves;
        float elapsed;
        bool timeFrozen;

        [Serializable]
        class GardenCheckpoint
        {
            public string levelId, layoutHash;
            public Snapshot state;
            public int previousCompletions, moves;
            public float seconds;
        }

        int CompletionCount => GameProgress.Current.Record(LevelId)?.completions ?? 0;
        float RunSeconds => timeFrozen ? elapsed : elapsed + Mathf.Max(0,Time.timeSinceLevelLoad-started);

        void ResetRun()
        {
            previousCompletions = trackProgress ? CompletionCount : 0;
            moves = 0;
            elapsed = 0;
            timeFrozen = false;
        }

        void OpenCampaign()
        {
            LevelFlow.TakePendingFadeIn();
            // Opening the scene directly in the editor or via -level is a preview.
            trackProgress = LevelFlow.TakeGardenEntry(out bool replay) ||
                (!string.IsNullOrEmpty(GameProgress.FilePathOverride) &&
                    FindAnyObjectByType<NullSpace.Puzzles.AutoplaySession>());
            SavePath = trackProgress ? CheckpointStore.FilePath : null;
            GamePause.Changed += PauseChanged;
            GamePause.BackHandler = Back;
            GamePause.SubScreenOpen = InWelcome;
            ready = true;
            ResetRun();
            Apply(LakeStart());
            Notify(Goal,5);
            if (trackProgress && !replay && CheckpointStore.TryLoad(LevelId,layout,out var json,quietOtherLevel:true))
            {
                var cp = JsonUtility.FromJson<GardenCheckpoint>(json);
                if (cp.state.Valid(layout,true,true,true) && cp.moves>=0 && cp.seconds>=0 &&
                    !float.IsInfinity(cp.seconds) && cp.previousCompletions>=0 &&
                    (cp.previousCompletions==CompletionCount ||
                        (cp.state.reached && cp.previousCompletions==CompletionCount-1)))
                {
                    moves = cp.moves;
                    elapsed = cp.seconds;
                    previousCompletions = cp.previousCompletions;
                    timeFrozen = cp.state.reached;
                    RunId = cp.state.run;
                    Apply(cp.state);
                    Notify("c8.restored",2);
                }
                else Notify("c8.invalid",4);
            }
            BeginLog("start");
            Flush(true);
        }

        void SaveCampaign(Snapshot state)
        {
            // A scene can outlive a temporary profile during teardown.
            if (!trackProgress || SavePath != CheckpointStore.FilePath) return;
            if (state.reached && !timeFrozen)
            {
                elapsed = RunSeconds;
                timeFrozen = true;
            }
            // First persist the run and its pre-win counter. If interrupted before progress.json,
            // continuing finishes that same win. Re-entering after the write cannot award it twice.
            var cp = new GardenCheckpoint {
                levelId=LevelId, layoutHash=layout, state=state,
                previousCompletions=previousCompletions, moves=moves, seconds=RunSeconds
            };
            if (!CheckpointStore.Save(JsonUtility.ToJson(cp))) throw new System.IO.IOException("C8 checkpoint");
            var progress=GameProgress.Current;
            if (progress.CurrentLevel!=LevelId) progress.MarkReached(LevelId);
            if (state.reached)
            {
                if (CompletionCount==previousCompletions) progress.MarkCompleted(LevelId,cp.seconds,moves,advance:false);
                if (!progress.IsChapterCompleted("ch8")) progress.MarkChapterCompleted("ch8");
            }
            if (!progress.RetrySave()) throw new System.IO.IOException("C8 progress");
        }
    }
}
