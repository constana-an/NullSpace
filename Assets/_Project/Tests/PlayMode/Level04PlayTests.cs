using System.Collections;
using NullSpace.Core;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    /// <summary>Level 04 THE GRAVITY: §4.8–4.9 solutions, traps, reset and the 03 → 04 handoff.</summary>
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class Level04PlayTests : ObjectsRotationRobotFixture
    {
        protected override string SceneName => "Level_04_Gravity";

        IEnumerator AssertLevel04CompleteAndAdvance()
        {
            yield return ExpectAdvanceTo("Level_C1M_05_Parcel");
            Assert.IsFalse(Menu.CompleteScreenVisible, "1-06 PARCEL starts playing after 04 completes");
            Assert.AreEqual(LevelSequence.Next(ActiveScene), Object.FindAnyObjectByType<LevelFlowDirector>().NextLevel);
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted("Level_04_Gravity"));
            Assert.IsTrue(GameProgress.Current.IsUnlocked("Level_C1M_05_Parcel"));
            Assert.IsFalse(GameProgress.Current.IsCompleted("Level_C1M_05_Parcel"));
            Assert.AreEqual("Level_C1M_05_Parcel", GameProgress.Current.CurrentLevel);
        }

        [UnityTest]
        public IEnumerator MainSolution_Minus90_PushSouthThenEast_Plus90Twice_ReachGoalByInput()
        {
            yield return RunMainSolution();
            yield return AssertLevel04CompleteAndAdvance();
        }

        [UnityTest]
        public IEnumerator Alternative_Plus90Twice_PushAt180_Minus90_ReachGoalByInput()
        {
            yield return RunAlternativeSolution();
            yield return AssertLevel04CompleteAndAdvance();
        }

        [UnityTest]
        public IEnumerator Trap1_DirectPlus90_CannotPushBoxIntoTray_ThenReset()
        {
            yield return RunTrap1();
        }

        [UnityTest]
        public IEnumerator Trap2_MisalignedBox_RejectsWithoutChangingPose_FlashesAndToasts_ThenReset()
        {
            yield return RunTrap2();
        }

        [UnityTest]
        public IEnumerator Trap3_PlayerLeavesPlate_DoorLosesPowerAndBlocksTraversal_ThenReset()
        {
            yield return RunTrap3();
        }

        [UnityTest]
        public IEnumerator Trap4_At180_OfflineFloorHatchSupportsStandingAndLanding_ThenReset()
        {
            yield return RunTrap4();
        }

        [UnityTest]
        public IEnumerator CompleteLevel03_FlowsIntoLevel04_WithFreshObjectsAndPower()
        {
            AutoplaySession session = AutoplaySession.Begin(new[] { "Level_03_Connection" },
                startFromMenu: false, freshProgress: false);
            try
            {
                yield return WaitUntil(() => session.Passed.HasValue, 150f);
                Assert.IsTrue(session.Passed == true, $"autoplay Passed={session.Passed?.ToString() ?? "(unfinished)"}: {session.FailReason}");
                CollectionAssert.AreEqual(new[] { "Level_03_Connection" }, session.PassedLevels);
            }
            finally
            {
                // Never leave a session (and its level runner) alive for the next test: a runner killed by the next
                // scene load reports "scene unloaded before the run finished" as an error there.
                Object.Destroy(session.gameObject);
                if (session.Passed != true)
                    foreach (AutoplayRunner runner in Object.FindObjectsByType<AutoplayRunner>(UnityEngine.FindObjectsSortMode.None))
                        Object.Destroy(runner.gameObject);
            }
            yield return ExpectAdvanceTo("Level_04_Gravity");
            AssertInitialState();
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.IsCompleted("Level_03_Connection"));
            Assert.IsTrue(GameProgress.Current.IsUnlocked("Level_04_Gravity"));
            Assert.IsFalse(GameProgress.Current.IsCompleted("Level_04_Gravity"));
            Assert.AreEqual("Level_04_Gravity", GameProgress.Current.CurrentLevel);
        }
    }
}
