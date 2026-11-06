using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// SYS-01 level flow: main menu → New Game → 01 → 02 → 03 → 04 in one go (01–03 use the build's autoplay,
    /// 04 uses keyboard input), progress on disk, "restart" (reload the save) → Continue; quitting mid-sequence;
    /// pause menu → main menu. Saves go to a temporary file (see <see cref="LevelRobotFixture"/>).
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelFlowPlayTests : ObjectsRotationRobotFixture
    {
        protected override string SceneName => LevelSequence.MainMenuScene;

        static MainMenuView MainMenu => Object.FindAnyObjectByType<MainMenuView>();

        IEnumerator LoadMenu()
        {
            yield return SceneManager.LoadSceneAsync(LevelSequence.MainMenuScene, LoadSceneMode.Single);
            yield return null;
            Assert.IsNotNull(MainMenu);
        }

        [UnityTest]
        public IEnumerator FromMainMenu_NewGame_PlaysOneToFourInOneGo_ThenAfterRestartContinueOpensFour()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadMenu();
            Assert.IsFalse(MainMenu.ContinueAvailable, "fresh save: no Continue");
            Assert.IsTrue(MainMenu.IsUnlocked("Level_01_Entry"));
            Assert.IsFalse(MainMenu.IsUnlocked("Level_02_Rotation"));
            Assert.IsFalse(MainMenu.ChooseLevel("Level_03_Connection"), "locked levels cannot be opened");

            MainMenu.ChooseNewGame();
            var autoplayLevels = new[] { "Level_01_Entry", "Level_02_Rotation", "Level_03_Connection" };
            // Autoplay has no 04 runner yet. Keep its 01–03 routes, then finish 04 through the Input System.
            // The full-sequence save assertions below include 04 after its input route completes.
            AutoplaySession session = AutoplaySession.Begin(autoplayLevels, startFromMenu: false, freshProgress: false);
            yield return WaitUntil(() => session.Passed.HasValue, 300f);
            Assert.IsTrue(session.Passed == true, $"01 -> 03 run failed: {session.FailReason}");
            CollectionAssert.AreEqual(autoplayLevels, session.PassedLevels);
            Object.Destroy(session.gameObject);
            yield return ExpectAdvanceTo("Level_04_Gravity");
            yield return RunMainSolution(loadScene: false);
            Assert.AreEqual("Level_04_Gravity", ActiveScene);
            Assert.IsTrue(Menu.CompleteScreenVisible, "end-of-sequence completion screen");
            StringAssert.Contains("LEVEL 04 COMPLETE", Menu.CompleteTitle);

            // "Quit and relaunch": drop the in-memory progress, back to the menu, which reads the file.
            Menu.ChooseMainMenu();
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene, 3f);
            yield return null;
            GameProgress.Reload();
            Assert.IsTrue(MainMenu.ContinueAvailable);
            Assert.AreEqual("Level_04_Gravity", MainMenu.ContinueLevel);
            StringAssert.Contains("THE GRAVITY", MainMenu.ContinueText);
            foreach (string level in LevelSequence.Levels)
            {
                Assert.IsTrue(MainMenu.IsUnlocked(level), $"{level} in level select");
                Assert.IsTrue(GameProgress.Current.IsCompleted(level));
                Assert.Greater(GameProgress.Current.Record(level).bestSeconds, 0f, "best time recorded");
            }
            MainMenu.ChooseContinue();
            yield return WaitUntil(() => ActiveScene == "Level_04_Gravity", 5f);
            Assert.AreEqual("Level_04_Gravity", ActiveScene);
        }

        [UnityTest]
        public IEnumerator QuitDuringLevel02_ContinueResumesLevel02_LevelSelectShowsReachedLevels()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadMenu();
            MainMenu.ChooseNewGame();
            yield return WaitUntil(() => ActiveScene == "Level_01_Entry" && Puzzle != null, 5f);
            Assert.AreEqual("Level_01_Entry", ActiveScene);
            yield return WaitSeconds(0.2f);
            Assert.AreEqual("Level_01_Entry", GameProgress.Current.CurrentLevel);

            AutoplaySession session = AutoplaySession.Begin(new[] { "Level_01_Entry" }, startFromMenu: false, freshProgress: false);
            yield return WaitUntil(() => session.Passed.HasValue, 120f);
            Assert.IsTrue(session.Passed == true, session.FailReason);
            Object.Destroy(session.gameObject);
            yield return WaitUntil(() => ActiveScene == "Level_02_Rotation" && Puzzle != null, 8f);
            Assert.AreEqual("Level_02_Rotation", ActiveScene, "01 complete -> 02");
            yield return WaitSeconds(0.5f);

            // Quit from the pause menu to the main menu (as good as quitting the app: the save is already on disk).
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.IsTrue(Menu.PauseMenuVisible);
            Menu.ChooseMainMenu();
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene, 3f);
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreEqual(1f, Time.timeScale);

            GameProgress.Reload();
            yield return LoadMenu();
            Assert.AreEqual("Level_02_Rotation", MainMenu.ContinueLevel);
            Assert.IsTrue(MainMenu.IsUnlocked("Level_01_Entry"));
            Assert.IsTrue(MainMenu.IsUnlocked("Level_02_Rotation"));
            Assert.IsFalse(MainMenu.IsUnlocked("Level_03_Connection"));
            MainMenu.ShowLevelSelect(true);
            Assert.IsTrue(MainMenu.LevelSelectOpen);
            MainMenu.ChooseContinue();
            yield return WaitUntil(() => ActiveScene == "Level_02_Rotation" && Puzzle != null, 5f);
            Assert.AreEqual("Level_02_Rotation", ActiveScene);
            yield return null;
            Assert.IsTrue(Puzzle.FadingIn || Puzzle.FadeAlpha > 0f, "levels opened from the menu fade in");
        }

        [UnityTest]
        public IEnumerator Prototype_IsOutsideTheSequence_NothingIsSaved()
        {
            yield return SceneManager.LoadSceneAsync("Prototype_01", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(Object.FindAnyObjectByType<LevelInfo>().InSequence);
            Assert.IsNull(Object.FindAnyObjectByType<LevelFlowDirector>().NextLevel);
            Assert.IsFalse(GameProgress.Current.HasContinue, "playing the prototype saves no progress");
            StringAssert.Contains("PROTOTYPE COMPLETE", Menu.CompleteTitle);
        }
    }
}
