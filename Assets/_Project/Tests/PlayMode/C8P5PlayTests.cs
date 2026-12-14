using System.Collections;
using System.IO;
using NullSpace.Core;
using NullSpace.Playtests;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public sealed class C8P5PlayTests : LevelRobotFixture
    {
        protected override string SceneName => C8Trial.LevelId;
        static C8Courtyard Yard => Object.FindAnyObjectByType<C8Courtyard>();
        static MainMenuView Main => Object.FindAnyObjectByType<MainMenuView>();

        static void Submit(Button button)
        {
            Assert.IsNotNull(button);
            Assert.AreEqual(DisplayStyle.Flex,button.resolvedStyle.display);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        static IEnumerator Settle(string scene)
        {
            yield return WaitUntil(()=>ActiveScene==scene,12);
            Assert.AreEqual(scene,ActiveScene);
            yield return GameClock.WaitUnscaled(.35f);
        }

        static IEnumerator SaveExit()
        {
            GamePause.Pause();
            yield return GameClock.WaitUnscaled(.2f);
            Submit(Yard.hud.rootVisualElement.Q<Button>("SaveExit"));
            yield return Settle(LevelSequence.MainMenuScene);
        }

        [UnityTest]
        public IEnumerator StreetOffersGardenOnlyAfterBellAndKeepsContinueUntilChosen()
        {
            var progress=GameProgress.Current;
            Assert.IsFalse(LevelFlow.EnterGarden());
            progress.MarkReached(OperaSanctuaryProgress.Opera);
            OperaSanctuaryProgress.Begin(35,4);
            LevelFlow.LoadLevel(OperaSanctuaryProgress.Street);
            yield return Settle(OperaSanctuaryProgress.Street);
            var arrival=Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Assert.IsTrue(arrival.TryPullCurtain());
            yield return WaitUntil(()=>arrival.CurtainOpen,3);
            var button=Menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("summit-garden");
            Assert.AreEqual(DisplayStyle.None,button.resolvedStyle.display);
            Motor.Teleport(Object.FindAnyObjectByType<GoalZone>().transform.position+Vector3.up*.05f,Quaternion.identity);
            yield return WaitUntil(()=>arrival.ChoicesVisible,6);
            yield return null;
            Assert.IsTrue(arrival.ReachedSummit);
            Assert.AreEqual(OperaSanctuaryProgress.Street,LevelFlow.ContinueTarget);
            Assert.IsTrue(progress.IsLevelUnlocked(SceneName));
            Assert.IsNull(progress.Record(SceneName));
            Assert.IsTrue(OperaSanctuaryProgress.Load().Finished);
            Submit(button);
            yield return Settle(SceneName);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreEqual(SceneName,LevelFlow.ContinueTarget);
            Assert.IsNull(OperaSanctuaryProgress.Load());
            Assert.AreEqual(C8Trial.Zone.Outside,Yard.trial.SafeZone);
            Assert.IsTrue(Yard.window.TryCommit(Piece.Bridge));
            yield return null;
            Yard.window.Interact();
            Assert.IsTrue(Yard.window.Framing);
            yield return SaveExit();
            Assert.AreEqual(SceneName,Main.ContinueLevel);
            Main.ChooseContinue();
            yield return Settle(SceneName);
            Assert.AreEqual(Piece.Bridge,Yard.window.Current);
            Assert.IsFalse(Yard.window.Framing);
            Assert.IsFalse(Yard.Reached);
        }

        [UnityTest]
        public IEnumerator LegacyOperaSaveWinsOnceAcrossReloadAndLevelSelectReplays()
        {
            File.WriteAllText(GameProgress.FilePath,
                "{\"version\":1,\"currentLevel\":\"Level_C7_Opera\",\"gameCompleted\":true,"+
                "\"levels\":[{\"levelId\":\"Level_C7_Opera\",\"completed\":true,\"completions\":2}],"+
                "\"chaptersCompleted\":[\"ch1\",\"ch3\",\"ch4\",\"ch5\",\"ch6\",\"ch7\"]}");
            GameProgress.Reload();
            LevelFlow.LoadMainMenu();
            yield return Settle(LevelSequence.MainMenuScene);
            Assert.IsFalse(GameProgress.Current.GameCompleted);
            Assert.AreEqual(OperaSanctuaryProgress.Opera, Main.ContinueLevel);
            Assert.IsTrue(Main.ChooseChapter("ch8"));
            Assert.IsTrue(Main.IsUnlocked(SceneName));
            Assert.IsTrue(Main.ChooseLevel(SceneName));
            yield return Settle(SceneName);
            Motor.Teleport(new Vector3(28.4f,8.02f,19.55f), Quaternion.identity);
            yield return WaitSeconds(.35f);
            var h=Yard.model;
            Assert.IsTrue(h.axis.CanInteract);
            h.axis.Interact();
            h.Cycle(1);
            h.Confirm();
            Assert.IsTrue(h.axis.Aligned);
            Assert.IsTrue(h.TryCommit(Piece.Garden));
            yield return null;
            Assert.IsFalse(GameProgress.Current.IsCompleted(SceneName));
            string beforeWin=File.ReadAllText(GameProgress.FilePath);
            Motor.Teleport(new Vector3(23.4f,8.02f,64),Quaternion.identity);
            yield return WaitSeconds(.6f);
            Assert.IsTrue(Yard.Reached);
            Assert.IsTrue(GameProgress.Current.GameCompleted);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            Assert.AreEqual(2,GameProgress.Current.Record(SceneName).bestMoves);
            yield return SaveExit();
            // Simulate process loss between the two atomic file writes.
            File.WriteAllText(GameProgress.FilePath,beforeWin);
            GameProgress.Reload();
            LevelFlow.Continue();
            yield return Settle(SceneName);
            Assert.AreEqual(C8Trial.Zone.Tower,Yard.trial.SafeZone);
            Assert.IsTrue(Yard.model.axis.Aligned);
            Assert.AreEqual(Piece.Garden,Yard.model.Current);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            yield return SaveExit();
            Main.ChooseContinue();
            yield return Settle(SceneName);
            Assert.IsTrue(Yard.Reached);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            yield return SaveExit();
            Assert.IsTrue(Main.ChooseLevel(SceneName));
            yield return Settle(SceneName);
            Assert.AreEqual(C8Trial.Zone.Outside,Yard.trial.SafeZone);
            Assert.IsFalse(Yard.Reached);
            Assert.AreEqual(Piece.None,Yard.model.Current);
            Assert.AreEqual(1,GameProgress.Current.Record(SceneName).completions);
            Assert.AreEqual(2,GameProgress.Current.Record(OperaSanctuaryProgress.Opera).completions);
        }

        [UnityTest]
        public IEnumerator DirectScenePreviewNeverConsumesTheOperaCheckpoint()
        {
            GameProgress.Current.MarkReached(OperaSanctuaryProgress.Opera);
            OperaSanctuaryProgress.Begin(12,3);
            var saved=File.ReadAllText(CheckpointStore.FilePath);
            yield return SceneManager.LoadSceneAsync(SceneName);
            yield return WaitSeconds(.3f);
            Assert.IsTrue(Yard.window.TryCommit(Piece.Bridge));
            yield return null;
            Assert.AreEqual(saved,File.ReadAllText(CheckpointStore.FilePath));
            Assert.AreEqual(OperaSanctuaryProgress.Street,LevelFlow.ContinueTarget);
            Assert.IsNull(GameProgress.Current.Record(SceneName));
        }
    }
}
