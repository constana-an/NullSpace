using System.Collections;
using System.IO;
using NullSpace.Audio;
using NullSpace.Core;
using NullSpace.Playtests;
using NullSpace.Puzzles;
using NullSpace.Rendering;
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
            var street = GameObject.Find("Night street damp reflections").GetComponent<PlanarMirror>();
            Assert.IsNotNull(street);
            Assert.AreEqual(486, street.MaxTextureHeight);
            foreach (var mirror in Object.FindObjectsByType<PlanarMirror>(FindObjectsSortMode.None))
                if (mirror != street) Assert.AreEqual(0, mirror.MaxTextureHeight);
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
        [Exhaustive] // 160+ s (2026-12-10)
        public IEnumerator CampaignMenu_NewGame_ContinueFromLanding_CompleteAndReplay()
        {
            LevelFlow.LoadMainMenu();
            yield return null;
            var main = Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>();
            Assert.IsFalse(main.ContinueAvailable);
            Submit(main.GetComponent<UIDocument>().rootVisualElement.Q<Button>("menu-new"));
            yield return WaitUntil(() => ActiveScene == LevelSequence.First, 8f);
            Assert.AreEqual(LevelSequence.First, ActiveScene);

            LevelFlow.LoadMainMenu();
            yield return null;
            main = Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>();
            Assert.IsFalse(main.IsUnlocked(OperaSanctuaryProgress.Opera));
            GameProgress.Current.MarkChapterCompleted("ch6");
            var buttons = main.GetComponent<UIDocument>().rootVisualElement;
            Submit(buttons.Q<Button>("menu-chapters"));
            yield return null;
            Submit(buttons.Q<Button>("menu-chapter-ch7"));
            yield return null;
            Submit(buttons.Q<Button>("menu-level-" + OperaSanctuaryProgress.Opera));
            yield return WaitUntil(() => ActiveScene == OperaSanctuaryProgress.Opera, 8f);
            Assert.AreEqual(OperaSanctuaryProgress.Opera,ActiveScene);
            yield return WaitSeconds(.6f);

            // The actual painted-door crossing is exercised in OperaStreetPassageTests.
            OperaSanctuaryProgress.Begin(50f, 4);
            LevelFlow.LoadLevel(SceneName);
            yield return WaitSeconds(.7f);
            var arrival = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Assert.IsFalse(arrival.CurtainOpen);
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("ch7"));
            Assert.IsFalse(GameProgress.Current.IsChapterCompleted("chSanctuary"));
            Assert.IsTrue(GameProgress.Current.IsLevelUnlocked(SceneName));
            Assert.IsFalse(GameProgress.Current.IsLevelUnlocked(C8Trial.LevelId));
            var pavement = GameObject.Find("Night street damp reflections").GetComponent<PlanarMirror>();
            var eye = Camera.ViewCamera;
            Camera.SetPitch(0);
            Assert.IsFalse(pavement.Gate(eye), "closed curtain hides the distant wet street");
            Camera.SetPitch(65);
            Assert.IsTrue(pavement.Gate(eye), "the paving at the player’s feet remains visible");
            Camera.SetPitch(0);
            yield return Tap(m_Keyboard.eKey);
            Assert.IsTrue(pavement.Gate(eye), "reflect as soon as the curtains start moving");
            yield return WaitUntil(() => arrival.CurtainOpen, 3f);
            Assert.IsTrue(OperaSanctuaryProgress.Load().opened);
            var route = arrival.Route;
            int index = System.Array.IndexOf(route.names,"Cistern entrance");
            Motor.Teleport(route.main[index] + Vector3.up * .04f, Quaternion.identity);
            yield return WaitUntil(() => OperaSanctuaryProgress.Load()?.landing == "Cistern entrance", 4f);
            Assert.AreEqual("Cistern entrance", OperaSanctuaryProgress.Load().landing);
            LevelFlow.LoadMainMenu();
            yield return null;
            GameProgress.Reload();
            main = Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>();
            Submit(main.GetComponent<UIDocument>().rootVisualElement.Q<Button>("menu-continue"));
            yield return WaitSeconds(.8f);
            Assert.AreEqual(SceneName,ActiveScene);
            Assert.Less(Vector3.Distance(Motor.FeetPosition, route.main[index]), .65f);

            arrival = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Motor.Teleport(Object.FindAnyObjectByType<GoalZone>().transform.position + Vector3.up * .05f, Quaternion.identity);
            yield return WaitUntil(() => arrival.ChoicesVisible, 5f);
            Assert.IsTrue(GameProgress.Current.IsChapterCompleted("chSanctuary"));
            Assert.AreEqual(1, GameProgress.Current.Record(SceneName).completions);
            Assert.AreEqual(1,GameProgress.Current.Record(OperaSanctuaryProgress.Opera).completions);
            Submit(Menu.GetComponent<UIDocument>().rootVisualElement.Q<Button>("summit-menu"));
            yield return null;
            GameProgress.Reload();
            main = Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>();
            main.ChooseContinue();
            yield return WaitSeconds(.6f);
            Assert.IsTrue(Object.FindAnyObjectByType<ParadoxStreetArrival>().ReachedSummit);
            Assert.IsFalse(GamePause.IsPaused);

            LevelFlow.LoadMainMenu();
            yield return null;
            main = Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>();
            GameProgress.Current.MarkSeen("c7.opera.dressing.mask");
            GameProgress.Current.MarkSeen("c5.dome");
            Assert.IsTrue(main.ChooseLevel(OperaSanctuaryProgress.Opera));
            yield return WaitSeconds(.8f);
            Assert.AreEqual(OperaSanctuaryProgress.Opera, ActiveScene);
            Assert.AreEqual("overture", ActDirector.Active.CurrentId);
            Assert.IsNull(OperaSanctuaryProgress.Load());
            Assert.IsFalse(GameProgress.Current.HasSeen("c7.opera.dressing.mask"));
            Assert.IsTrue(GameProgress.Current.HasSeen("c5.dome"));
            Assert.AreEqual(1, GameProgress.Current.Record(OperaSanctuaryProgress.Opera).completions);
        }

        [UnityTest]
        public IEnumerator SelectSanctuary_WalkIntoClosedCurtain_PullAndWalkThrough()
        {
            GameProgress.Current.MarkChapterCompleted("ch7");
            LevelFlow.LoadMainMenu();
            yield return WaitSeconds(.6f);
            GameProgress.Reload();
            var main = Object.FindAnyObjectByType<NullSpace.UI.MainMenuView>();
            Assert.IsTrue(main.ChooseChapter("chSanctuary"));
            Assert.IsTrue(main.ChooseLevel(SceneName));
            yield return WaitSeconds(.9f);
            var arrival = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Assert.IsFalse(arrival.CurtainOpen);
            Assert.IsFalse(GameProgress.Current.IsLevelUnlocked(C8Trial.LevelId));
            Vector3 start = Motor.FeetPosition;
            Shot("01-closed");
            FaceToward(start + Vector3.forward);
            yield return null;
            yield return Tap(m_Keyboard.eKey);
            Assert.IsFalse(arrival.CurtainOpen);
            FaceToward(start + Vector3.back);
            yield return null;
            Press(m_Keyboard.wKey);
            yield return WaitSeconds(1f);
            Release(m_Keyboard.wKey);
            Assert.That(start.z - Motor.FeetPosition.z, Is.InRange(.5f, 1.13f));
            Press(m_Keyboard.sKey);
            yield return WaitUntil(() => Motor.FeetPosition.z >= start.z, 1f);
            Release(m_Keyboard.sKey);
            yield return WaitSeconds(.15f);
            yield return Tap(m_Keyboard.eKey);
            yield return WaitSeconds(.28f);
            Shot("02-pulling");
            yield return WaitUntil(() => arrival.CurtainOpen, 3);
            Assert.IsTrue(arrival.CurtainOpen);
            Assert.IsFalse(arrival.TryPullCurtain());
            Shot("03-open");
            Press(m_Keyboard.wKey);
            yield return WaitUntil(() => Motor.FeetPosition.z < start.z - 5, 3f);
            Release(m_Keyboard.wKey);
            Assert.Less(Motor.FeetPosition.z, start.z - 4);
            FaceToward(start);
            yield return WaitSeconds(.2f);
            Shot("04-return");
            GameProgress.Reload();
            LevelFlow.Continue();
            yield return WaitSeconds(.8f);
            Assert.IsTrue(Object.FindAnyObjectByType<ParadoxStreetArrival>().CurtainOpen);
            Assert.IsFalse(GameProgress.Current.IsChapterCompleted("chSanctuary"));
        }

        [UnityTest]
        public IEnumerator LegacyLanding_ResumesBeyondCurtain_WithoutUnlockingGarden()
        {
            GameProgress.Current.MarkReached(OperaSanctuaryProgress.Opera);
            CheckpointStore.Save("{\"levelId\":\"Level_ParadoxSanctuary\",\"layoutHash\":\"opera-street-v1\"," +
                "\"landing\":\"Cistern entrance\",\"moves\":4,\"seconds\":178}");
            LevelFlow.Continue();
            yield return WaitSeconds(.9f);
            var arrival = Object.FindAnyObjectByType<ParadoxStreetArrival>();
            Assert.IsTrue(arrival.CurtainOpen);
            var route = arrival.Route;
            Assert.Less(Vector3.Distance(Motor.FeetPosition,route.main[System.Array.IndexOf(route.names,"Cistern entrance")]), .65f);
            GameProgress.Reload();
            Assert.AreEqual(SceneName, GameProgress.Current.CurrentLevel);
            Assert.AreEqual(1, GameProgress.Current.Record(OperaSanctuaryProgress.Opera).completions);
            Assert.IsFalse(GameProgress.Current.IsLevelUnlocked(C8Trial.LevelId));
        }

        // Optional, isolated renders. Frame-time runs never request these.
        static void Shot(string name)
        {
            string path = System.Environment.GetEnvironmentVariable("NULLSPACE_CURTAIN_SHOTS");
            if (string.IsNullOrEmpty(path)) return;
            var eye = Camera.ViewCamera;
            var previous = eye.targetTexture;
            var active = RenderTexture.active;
            var target = RenderTexture.GetTemporary(1280, 720, 24);
            var pixels = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            try
            {
                eye.targetTexture = target;
                eye.Render();
                RenderTexture.active = target;
                pixels.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
                pixels.Apply();
                Directory.CreateDirectory(path);
                using var output = new FileStream(Path.Combine(path, name+".png"), FileMode.CreateNew);
                var bytes = pixels.EncodeToPNG();
                output.Write(bytes, 0, bytes.Length);
            }
            finally
            {
                eye.targetTexture = previous;
                RenderTexture.active = active;
                RenderTexture.ReleaseTemporary(target);
                Object.Destroy(pixels);
            }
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
