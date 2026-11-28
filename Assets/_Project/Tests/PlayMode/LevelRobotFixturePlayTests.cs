using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>
    /// Issue #59: a completed level's automatic move to the next level must not replace the scene the next test loads,
    /// and if any other load does win, <see cref="LevelRobotFixture.LoadAndSettle"/> must say so.
    /// </summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class LevelRobotFixturePlayTests : LevelRobotFixture
    {
        const string NextScene = "Level_C3_A2_Gimbal";

        protected override string SceneName => "Level_C3_A1_Crosswise";

        IEnumerator LoadAndComplete()
        {
            yield return LoadAndSettle();
            Assert.AreEqual(NextScene, Object.FindAnyObjectByType<LevelFlowDirector>().AdvanceTarget);
            Motor.Teleport(Object.FindAnyObjectByType<GoalZone>().transform.position, Motor.transform.rotation);
            yield return WaitUntil(() => Puzzle.State == PuzzleState.Completing, 3f);
            Assert.AreEqual(PuzzleState.Completing, Puzzle.State);
        }

        /// <summary>The real TearDown and Setup around a load slower than the completion fade (activation held back).</summary>
        [UnityTest]
        public IEnumerator TearDown_AfterCompletion_NextTestsSlowLoadKeepsItsScene()
        {
            yield return LoadAndComplete();
            PuzzleDirector completed = Puzzle;
            TearDown();
            AsyncOperation load = null;
            try
            {
                // Only TearDown may be what stops the old level: Setup runs after the load.
                load = SceneManager.LoadSceneAsync(SceneName, LoadSceneMode.Single);
                load.allowSceneActivation = false;
                yield return WaitSeconds(2.5f);
                Assert.IsTrue(completed != null, "the completed level is still loaded while the next load is held back");
                Assert.AreEqual(PuzzleState.Completing, completed.State, "the completed level must not move on");
            }
            finally
            {
                if (load != null) load.allowSceneActivation = true;
                Setup(); // the runner calls TearDown again
            }
            yield return load;
            yield return WaitSeconds(0.3f);
            Assert.AreEqual(SceneName, ActiveScene);
            Assert.IsTrue(Puzzle.enabled, "the new level's own flow runs");
            Assert.AreEqual(PuzzleState.Playing, Puzzle.State);
        }

        /// <summary>
        /// Another load requested right after LoadAndSettle's own always wins, whatever the load times (the same order
        /// as in the race, without depending on frame counts): the failure must name both scenes.
        /// </summary>
        [UnityTest]
        public IEnumerator LoadAndSettle_WhenAnotherLoadWins_FailsNamingBothScenes()
        {
            AssertionException failure = null;
            IEnumerator load = LoadAndSettle();
            bool competing = false;
            while (true)
            {
                try
                {
                    if (!load.MoveNext()) break;
                }
                catch (AssertionException e)
                {
                    failure = e;
                    break;
                }
                if (!competing)
                {
                    competing = true;
                    LevelFlow.LoadLevel(NextScene);
                }
                yield return load.Current;
            }
            Assert.AreEqual(NextScene, ActiveScene, "the competing load must really win here");
            Assert.IsNotNull(failure, "LoadAndSettle accepted the wrong scene");
            StringAssert.Contains($"asked for {SceneName}, but {NextScene} is active", failure.Message);
        }
    }
}
