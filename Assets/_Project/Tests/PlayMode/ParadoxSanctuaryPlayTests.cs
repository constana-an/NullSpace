using System.Collections;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Playtests;
using NullSpace.Puzzles;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public sealed class ParadoxSanctuaryPlayTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_ParadoxSanctuary";

        static void Submit(Button button)
        {
            Assert.AreEqual(DisplayStyle.Flex, button.resolvedStyle.display);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTest]
        public IEnumerator PauseAtStreet_SummitRingsOnce_ThenReturnToMenu()
        {
            yield return LoadAndSettle();
            var ending = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            var root = Menu.GetComponent<UIDocument>().rootVisualElement;
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsTrue(GamePause.IsPaused);
            Assert.AreEqual(DisplayStyle.Flex, root.Q("pause-layer").resolvedStyle.display);
            Submit(root.Q<Button>("pause-settings"));
            yield return null;
            Assert.IsTrue(Menu.SettingsOpen);
            yield return Tap(m_Keyboard.escapeKey);
            Assert.IsFalse(Menu.SettingsOpen);
            Submit(root.Q<Button>("pause-resume"));
            yield return null;
            Assert.IsFalse(GamePause.IsPaused);

            var goal = Object.FindAnyObjectByType<GoalZone>();
            var facing = Quaternion.LookRotation(Vector3.back);
            Motor.Teleport(goal.transform.position + Vector3.forward * 1.35f + Vector3.up * .04f, facing);
            yield return null;
            Assert.IsFalse(ending.ReachedSummit);
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => ending.ReachedSummit, 3f);
            Release(m_Keyboard.wKey);
            Assert.IsTrue(ending.ReachedSummit);
            Assert.AreEqual(SoundId.MonumentTubularBell, SoundPlayer.LastId);
            Assert.IsFalse(ending.ChoicesVisible);
            Assert.IsTrue(GamePause.IsPaused);
            yield return WaitUntil(() => ending.ChoicesVisible, 4f);
            yield return null;
            Assert.IsTrue(ending.ChoicesVisible);
            Assert.AreEqual(DisplayStyle.None, root.Q("pause-layer").resolvedStyle.display);
            Assert.AreEqual(UiText.Get("sanctuary.explore"), root.Q<Button>("summit-explore").text);
            Submit(root.Q<Button>("summit-explore"));
            yield return null;
            Assert.IsFalse(GamePause.IsPaused);
            Motor.Teleport(goal.transform.position + Vector3.forward * 2f + Vector3.up * .05f, facing);
            yield return null;
            Motor.Teleport(goal.transform.position + Vector3.up * .05f, facing);
            yield return WaitSeconds(2.2f);
            Assert.IsFalse(GamePause.IsPaused, "crossing the summit again must leave control with the player");
            yield return Tap(m_Keyboard.escapeKey);
            Submit(root.Q<Button>("pause-mainmenu"));
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene, 5f);
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
        }

        [UnityTest]
        public IEnumerator SummitMenuButtonLoadsMainMenu()
        {
            yield return LoadAndSettle();
            var ending = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Motor.Teleport(Object.FindAnyObjectByType<GoalZone>().transform.position + Vector3.up * .05f,
                Quaternion.LookRotation(Vector3.back));
            yield return WaitUntil(() => ending.ChoicesVisible, 5f);
            yield return null;
            Assert.IsTrue(ending.ChoicesVisible);
            Submit(Menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("summit-menu"));
            yield return WaitUntil(() => ActiveScene == LevelSequence.MainMenuScene, 5f);
            Assert.AreEqual(LevelSequence.MainMenuScene, ActiveScene);
            Assert.IsFalse(GamePause.IsPaused);
        }
    }
}
