using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelParsPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_02_Rotation";
        UiLanguage m_Language;

        public override void Setup()
        {
            base.Setup();
            m_Language = UiText.Language;
            UiText.Language = UiLanguage.English;
        }

        public override void TearDown()
        {
            UiText.Language = m_Language;
            base.TearDown();
        }

        [UnityTest]
        public IEnumerator RobotCompletion_SavesMovesAndTime_ThenMenuShowsParAndBest()
        {
            yield return CompleteShortLevel();
            int moves = Puzzle.Rotations + Puzzle.Connects + Puzzle.Folds + Puzzle.Cuts;
            float seconds = Puzzle.CompletionSeconds;
            Assert.AreEqual(1, moves);
            Assert.IsTrue(Object.FindAnyObjectByType<LevelFlowDirector>().RecordImproved);
            Assert.AreEqual("NEW BEST", Menu.NewBestText);
            StringAssert.Contains("MOVES 1  ·  PAR 1", Menu.StatsText);
            StringAssert.Contains("BEST ", Menu.StatsText);
            GameProgress.Reload();
            Assert.AreEqual(moves, GameProgress.Current.Record(SceneName).bestMoves);
            Assert.AreEqual(seconds, GameProgress.Current.Record(SceneName).bestSeconds);
            yield return OpenMenu();
            MainMenuView menu = Object.FindAnyObjectByType<MainMenuView>();
            string time = $"{(int)(seconds / 60f)}:{(int)(seconds % 60f):00}";
            StringAssert.Contains("BEST " + time, menu.RowText(SceneName));
            StringAssert.Contains("moves 1/1", menu.RowText(SceneName));
            StringAssert.Contains("par reached 1 / ", menu.ChapterParText);
            Assert.IsTrue(Marker(menu, SceneName).ClassListContains("menu-par-marker--reached"));
            StringAssert.DoesNotContain("moves", menu.RowText("Level_03_Connection"));
        }

        [UnityTest]
        public IEnumerator SlowerRunWithSameMoves_DoesNotClaimANewBest()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.1f);
            GameProgress.Current.MarkCompleted(SceneName, 1f, 1);
            yield return CompleteShortLevel();
            Assert.IsFalse(Object.FindAnyObjectByType<LevelFlowDirector>().RecordImproved);
            Assert.AreEqual("", Menu.NewBestText);
            Assert.AreEqual(1, GameProgress.Current.Record(SceneName).bestMoves);
            StringAssert.Contains("BEST 0:01", Menu.StatsText);
            yield return OpenMenu();
        }

        IEnumerator CompleteShortLevel()
        {
            yield return LoadAndSettle();
            yield return WalkThrough(new Vector3(0f, 0f, 13f), 1);
            yield return WalkTo(new Vector3(0f, 0f, 16f));
            yield return RotateByInput(+1);
            yield return WalkThrough(new Vector3(0f, 0f, 22f), 2);
            yield return WalkOntoGoal();
        }

        [UnityTest]
        public IEnumerator Menu_UnknownAndAboveParAreHollow_AndLanguageRefreshKeepsRecords()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.1f);
            GameProgress.Current.MarkCompleted("Level_01_Entry", 65f); // migrated/time-only record
            GameProgress.Current.MarkCompleted(SceneName, 125f, 2);
            yield return OpenMenu();
            MainMenuView menu = Object.FindAnyObjectByType<MainMenuView>();
            StringAssert.Contains("BEST 1:05", menu.RowText("Level_01_Entry"));
            StringAssert.Contains("moves —/0", menu.RowText("Level_01_Entry"));
            StringAssert.Contains("BEST 2:05", menu.RowText(SceneName));
            StringAssert.Contains("moves 2/1", menu.RowText(SceneName));
            Assert.IsFalse(Marker(menu, "Level_01_Entry").ClassListContains("menu-par-marker--reached"));
            Assert.IsFalse(Marker(menu, SceneName).ClassListContains("menu-par-marker--reached"));
            StringAssert.Contains("par reached 0 / ", menu.ChapterParText);
            UiText.Language = UiLanguage.Chinese;
            StringAssert.Contains("步数 2/1", menu.RowText(SceneName));
            StringAssert.Contains("达到标准 0 / ", menu.ChapterParText);
        }

        static VisualElement Marker(MainMenuView menu, string id) => menu.GetComponent<UIDocument>()
            .rootVisualElement.Q("menu-level-" + id).Q("menu-level-par-marker");

        static IEnumerator OpenMenu()
        {
            CancelPendingSceneChange(); // the completed level's auto-advance must not replace the menu (Issue #59)
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return WaitSeconds(0.1f);
            MainMenuView menu = Object.FindAnyObjectByType<MainMenuView>();
            Assert.IsNotNull(menu);
            menu.ShowLevelSelect(true);
        }
    }
}
