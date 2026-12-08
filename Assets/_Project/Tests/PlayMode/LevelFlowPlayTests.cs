using System.Collections;
using System.Linq;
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
    /// SYS-01 level flow: main menu → New Game → complete 01–04 → enter 05 (01–03 use the build's autoplay,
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

        // 31 runs since ch5 (ch1 8 + ch2 11 + ch3 9 + ch4 1 + ch5 1 + Prototype_01); the default 180 s cap failed under CPU load.
        // ch5 (2026-11-24) is one level of about 7 game minutes, so the caps grew by that much.
        [UnityTest, Timeout(3600000)]
        [Exhaustive] // 227 s (2026-12-03)
        public IEnumerator Autoplay_FromNewGame_AllPublishedLevelsThenPrototype_PassesWithoutChapterUiStalling()
        {
            Chapters.OverrideForTests(null);
            yield return LoadMenu();
            var plan = LevelSequence.Levels.Concat(new[] { "Prototype_01" }).ToArray();
            AutoplaySession session = AutoplaySession.Begin(plan, startFromMenu: true, freshProgress: true);
            yield return WaitUntil(() => session.Passed.HasValue, 2700f);   // 31 runs since ch5 (was 1800 s for 29)
            Assert.IsTrue(session.Passed == true, session.FailReason);
            CollectionAssert.AreEqual(plan, session.PassedLevels);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch1"));
            Assert.IsTrue(GameProgress.Current.GameCompleted);
            foreach (string id in LevelSequence.Levels) Assert.IsTrue(GameProgress.Current.IsCompleted(id), id);
            // Continue opens the last published level (06 until ch2 shipped, now the end of the last chapter)
            Assert.AreEqual(LevelSequence.Levels.Last(), GameProgress.Current.CurrentLevel);
            Object.Destroy(session.gameObject);
        }

        [Exhaustive] // 27 s (audit 2026-12-08)
        [UnityTest]
        public IEnumerator FromMainMenu_NewGame_PlaysOneToFourThenEntersFive_AfterRestartContinueOpensFive()
        {
            LogAssert.ignoreFailingMessages = true;
            yield return LoadMenu();
            Assert.IsFalse(MainMenu.ContinueAvailable, "fresh save: no Continue");
            Assert.IsTrue(MainMenu.IsUnlocked("Level_01_Entry"));
            Assert.IsFalse(MainMenu.IsUnlocked("Level_C1M_02_ShedHall"));
            Assert.IsFalse(MainMenu.ChooseLevel("Level_03_Connection"), "locked levels cannot be opened");

            MainMenu.ChooseNewGame();
            var autoplayLevels = new[] { "Level_01_Entry", "Level_C1M_02_ShedHall", "Level_02_Rotation", "Level_03_Connection" };
            // Keep 01–03 autoplay and 04's established keyboard route; Level05PlayTests covers the 05 → 06 handoff.
            AutoplaySession session = AutoplaySession.Begin(autoplayLevels, startFromMenu: false, freshProgress: false);
            yield return WaitUntil(() => session.Passed.HasValue, 300f);
            Assert.IsTrue(session.Passed == true, $"01 -> 03 run failed: {session.FailReason}");
            CollectionAssert.AreEqual(autoplayLevels, session.PassedLevels);
            Object.Destroy(session.gameObject);
            yield return ExpectAdvanceTo("Level_04_Gravity");
            yield return RunMainSolution(loadScene: false);
            yield return ExpectAdvanceTo("Level_C1M_05_Parcel");
            Assert.IsFalse(Menu.CompleteScreenVisible, "05 is playing, not completed");

            // "Quit and relaunch": drop the in-memory progress, back to the menu, which reads the file.
            Menu.ChooseMainMenu();
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene, 3f);
            yield return null;
            GameProgress.Reload();
            Assert.IsTrue(MainMenu.ContinueAvailable);
            Assert.AreEqual("Level_C1M_05_Parcel", MainMenu.ContinueLevel);
            StringAssert.Contains("PARCEL", MainMenu.ContinueText);
            foreach (string level in LevelSequence.Levels)
            {
                int index = LevelSequence.IndexOf(level);
                int current = LevelSequence.IndexOf("Level_C1M_05_Parcel");
                Assert.AreEqual(index <= current, MainMenu.IsUnlocked(level), $"{level} in level select");
                bool completed = index < current;
                Assert.AreEqual(completed, GameProgress.Current.IsCompleted(level), level);
                if (completed) Assert.Greater(GameProgress.Current.Record(level).bestSeconds, 0f, "best time recorded");
            }
            Assert.IsFalse(MainMenu.IsUnlocked("Level_06_Outside"), "06 stays locked");
            MainMenu.ChooseContinue();
            yield return WaitUntil(() => ActiveScene == "Level_C1M_05_Parcel", 5f);
            Assert.AreEqual("Level_C1M_05_Parcel", ActiveScene);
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
            yield return WaitUntil(() => ActiveScene == "Level_C1M_02_ShedHall" && Puzzle != null, 8f);
            Assert.AreEqual("Level_C1M_02_ShedHall", ActiveScene, "01 complete -> 1-02 BIGGER INSIDE");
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
            Assert.AreEqual("Level_C1M_02_ShedHall", MainMenu.ContinueLevel);
            Assert.IsTrue(MainMenu.IsUnlocked("Level_01_Entry"));
            Assert.IsTrue(MainMenu.IsUnlocked("Level_C1M_02_ShedHall"));
            Assert.IsFalse(MainMenu.IsUnlocked("Level_03_Connection"));
            MainMenu.ShowLevelSelect(true);
            Assert.IsTrue(MainMenu.LevelSelectOpen);
            MainMenu.ChooseContinue();
            yield return WaitUntil(() => ActiveScene == "Level_C1M_02_ShedHall" && Puzzle != null, 5f);
            Assert.AreEqual("Level_C1M_02_ShedHall", ActiveScene);
            yield return null;
            Assert.IsTrue(Puzzle.FadingIn || Puzzle.FadeAlpha > 0f, "levels opened from the menu fade in");
        }

        [UnityTest]
        public IEnumerator Prototype_IsOutsideTheSequence_NothingIsSaved()
        {
            // Unload the previous level before clearing this fixture's temporary save: its Start/flow callbacks
            // must not repopulate progress while the prototype is loading.
            yield return LoadMenu();
            GameProgress.Current.Clear();
            GameProgress.Reload();
            Assert.IsFalse(GameProgress.Current.HasContinue);
            yield return SceneManager.LoadSceneAsync("Prototype_01", LoadSceneMode.Single);
            yield return WaitSeconds(0.3f);
            Assert.IsFalse(Object.FindAnyObjectByType<LevelInfo>().InSequence);
            Assert.IsNull(Object.FindAnyObjectByType<LevelFlowDirector>().NextLevel);
            GameProgress.Reload();
            Assert.IsFalse(GameProgress.Current.HasContinue, "playing the prototype saves no progress");
            Assert.IsEmpty(GameProgress.Current.Levels);
            StringAssert.Contains("PROTOTYPE COMPLETE", Menu.CompleteTitle);
        }
    }
}
