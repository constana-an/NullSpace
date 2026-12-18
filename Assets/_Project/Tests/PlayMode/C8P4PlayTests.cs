#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Audio;
using UnityEngine.UIElements;
using NullSpace.Player;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.InputSystem.Controls;
using Piece = NullSpace.Playtests.C8Window.Piece;
using Zone = NullSpace.Playtests.C8Trial.Zone;

namespace NullSpace.Tests.PlayMode
{
    public class C8P4Setup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            var generate = builder.GetMethod("GenerateFirstPlay");
            generate.Invoke(null,null);
            generate.Invoke(null,null);
            CollectionAssert.AreEqual(list,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P4Setup))]
    public class C8P4PlayTests : InputTestFixture
    {
        string file;
        Keyboard keys;
        UiLanguage initialLanguage;
        C8Courtyard court;
        C8Window A => court.window;
        PlayerMotor M => A.input.Motor;
        C8Trial Trial => court.trial;

        public override void Setup()
        {
            base.Setup();
            initialLanguage = UiText.Language;
            keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
            file = Path.Combine(Application.temporaryCachePath,"trial-" + System.Guid.NewGuid() + ".json");
            Directory.CreateDirectory(file);
            file = Path.Combine(file,"save.json");
            C8Trial.TestPath = file;
        }

        public override void TearDown()
        {
            GamePause.Resume();
            if (UiText.LanguageInMemory) UiText.Language = initialLanguage;
            C8Trial.TestPath = null;
            C8Trial.TestMenu = false;
            Directory.Delete(Path.GetDirectoryName(file),true);
            base.TearDown();
        }



        IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P4.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(.25f);
            court = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.IsTrue(M.IsGrounded);
            Assert.IsFalse(A.input.Level.InSequence);
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Assert.AreEqual(verb==PlayerVerb.Scan,LevelInfo.IsAllowed(A.input.Level,verb));
        }

        IEnumerator Tap(ButtonControl key)
        {
            Press(key);
            yield return null;
            Release(key);
            yield return null;
        }

        IEnumerator Face(float yaw, float pitch=0)
        {
            A.input.PlayerCamera.AddLookDegrees(new Vector2(Mathf.DeltaAngle(M.transform.eulerAngles.y,yaw),0));
            A.input.PlayerCamera.SetPitch(pitch);
            yield return null;
            yield return null;
        }

        IEnumerator Walk(float coordinate, bool alongZ=false)
        {
            float Position() => alongZ ? M.FeetPosition.z : M.FeetPosition.x;
            float sign = Mathf.Sign(coordinate - Position());
            yield return Face(alongZ ? (sign > 0 ? 0 : 180) : sign*90);
            Press(keys.wKey);
            float end = Time.time + 26;
            while (sign*(coordinate-Position()) > .19f && Time.time < end) yield return null;
            Release(keys.wKey);
            yield return new WaitForSeconds(.25f);
            Assert.That(Position(),Is.EqualTo(coordinate).Within(.2f),M.FeetPosition.ToString());
            Assert.IsTrue(M.IsGrounded);
        }

        IEnumerator Menu(string button)
        {
            C8Trial.TestMenu = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P4.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            court = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.IsTrue(GamePause.IsPaused);
            GamePause.Back();
            Assert.IsTrue(GamePause.IsPaused);
            Submit(button);
            yield return GameClock.WaitUnscaled(.25f);
        }

        void Submit(string id)
        {
            var button = court.hud.rootVisualElement.Q<Button>(id);
            Assert.AreEqual(DisplayStyle.Flex,button.resolvedStyle.display);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        Label Label(string name) => court.hud.rootVisualElement.Q<Label>(name);

        [UnityTest]
        public IEnumerator ScanReadsSupportWithoutChangingSelectionOrEnablingOtherVerbs()
        {
            yield return Load();
            yield return Walk(-1.38f);
            yield return Face(180);
            var scan=Label("C8Scan");
            yield return Tap(keys.tabKey);
            Assert.AreEqual(DisplayStyle.Flex,scan.style.display.value);
            Assert.Greater(scan.resolvedStyle.width,350);
            StringAssert.Contains(UiText.Get("c8.fixed"),scan.text);
            StringAssert.Contains(UiText.Get("c8.bridge"),scan.text);
            StringAssert.Contains(UiText.Get("c8.stairs"),scan.text);
            Assert.AreEqual(Piece.None,A.Current);
            yield return Tap(keys.eKey);
            Assert.IsTrue(A.Framing);
            yield return Tap(keys.tabKey);
            Assert.AreEqual(DisplayStyle.None,scan.style.display.value);
            Assert.AreEqual(Piece.Stairs,A.Selection);
            yield return Tap(keys.dKey);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Bridge,A.Current);
            yield return Walk(6);
            yield return Tap(keys.tabKey);
            StringAssert.Contains(UiText.Get("c8.onLoan","A",UiText.Get("c8.bridge")), scan.text);
            Assert.IsFalse(A.TryCommit(Piece.None));
            Assert.AreEqual(SoundId.Reject,SoundPlayer.LastId);
            Press(keys.backspaceKey);
            yield return new WaitForSeconds(1.6f);
            Release(keys.backspaceKey);
            yield return null;
            Assert.AreEqual(Zone.Near,Trial.SafeZone);
            Assert.AreEqual(Piece.None,A.Current);
            Assert.AreEqual(DisplayStyle.None,scan.style.display.value);
        }

        [UnityTest]
        public IEnumerator PromptsAndLocatorAreTaughtOnceThenScanStillPoints()
        {
            // User 2026-12-18: tutorial lines only the first time. Feedback and Scan stay.
            yield return Load();
            yield return Walk(-1.38f);
            var hint=Label("C8Hint");
            var locator=Label("C8Locator");
            yield return Face(0);
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex,locator.style.display.value,"walking locator before the first borrow");
            yield return Face(180);
            yield return null;
            Assert.IsTrue(hint.visible);
            StringAssert.Contains(UiText.Get("c8.frame"),hint.text);
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(Trial.HasBorrowed);
            yield return null;
            yield return null;
            Assert.IsFalse(hint.visible,"interact prompt after the first borrow: "+hint.text);
            yield return Tap(keys.eKey);
            Assert.IsTrue(A.Framing);
            yield return null;
            Assert.IsFalse(hint.visible,"framing key line after the first borrow: "+hint.text);
            A.Cancel();
            yield return Face(0);
            yield return null;
            Assert.AreEqual(DisplayStyle.None,locator.style.display.value);
            yield return Tap(keys.tabKey);
            yield return null;
            Assert.AreEqual(DisplayStyle.Flex,locator.style.display.value,"Scan still points at the window");
            yield return Tap(keys.tabKey);
        }

        [UnityTest]
        public IEnumerator PauseCancelsPreviewAndHintRequiresOptInAcrossResume()
        {
            yield return Menu("NewTrial");
            var run=Trial.RunId;
            yield return Walk(-1.38f);
            yield return Face(180);
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            yield return Tap(keys.eKey);
            Assert.IsTrue(A.Framing);
            GamePause.Pause();
            yield return null;
            Assert.IsFalse(A.Framing);
            var hint=Label("C8Question");
            Assert.AreEqual(DisplayStyle.None,hint.style.display.value);
            Submit("Hint");
            yield return null;
            Assert.AreEqual(UiText.Get("c8.hintA"),hint.text);
            var next = UiText.Language == UiLanguage.English ? UiLanguage.Chinese : UiLanguage.English;
            Submit("Language");
            yield return null;
            Assert.AreEqual(next,UiText.Language);
            Assert.AreEqual(UiText.Get("c8.hintA"),hint.text);
            Submit("Continue");
            yield return null;
            yield return Menu("Continue");
            Assert.AreEqual(run,Trial.RunId);
            Assert.AreEqual(next,UiText.Language);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Assert.IsFalse(A.Framing);
            GamePause.Pause();
            yield return null;
            Assert.AreEqual(DisplayStyle.None,Label("C8Question").style.display.value);
            var segments = Directory.GetFiles(Path.GetDirectoryName(file),"trial-*.tsv");
            Assert.AreEqual(2,segments.Length);
            var rows=segments.SelectMany(path=>File.ReadAllLines(path)).Select(row=>row.Split('\t')).ToArray();
            Assert.IsTrue(rows.All(row=>row.Length==19));
            foreach(var action in new[]{"hint-open","hint-close","language","resume","action borrow A Bridge"})
                Assert.AreEqual(1,rows.Count(row=>row[1]==action),action);
        }

        [UnityTest]
        public IEnumerator BambooScanPointsAtTheWindowAndGuideStopsAfterChangingWidth()
        {
            yield return Load();
            M.Teleport(new Vector3(23.14f,3.62f,-2.65f),Quaternion.Euler(0,90,0));
            yield return new WaitForSeconds(.25f);
            Assert.AreEqual(Zone.Platform,Trial.SafeZone);
            yield return Tap(keys.tabKey);
            var locator=Label("C8Locator");
            Assert.AreEqual(DisplayStyle.Flex,locator.style.display.value);
            StringAssert.Contains("C",locator.text);
            M.Teleport(new Vector3(26.55f,3.62f,-1.64f),Quaternion.Euler(0,146,0));
            yield return new WaitForSeconds(.25f);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Stone,court.tunnel.Selection);
            Assert.AreEqual(DisplayStyle.Flex,locator.style.display.value);
            yield return Tap(keys.dKey);
            Assert.AreEqual(Piece.Passage,court.tunnel.Selection);
            Assert.AreEqual(DisplayStyle.None,locator.style.display.value);
            Assert.AreEqual(Piece.None,court.tunnel.Current);
            court.tunnel.Cancel();
        }

        [UnityTest]
        public IEnumerator OnlyCommittedChangesPlayTheirActionSound()
        {
            yield return Load();
            int before=SoundPlayer.PlayedCount;
            Assert.IsTrue(A.TryCommit(Piece.Stairs));
            Assert.AreEqual(SoundId.MonumentHarpA4,SoundPlayer.LastId);
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.AreEqual(SoundId.ChamberMarimbaF4,SoundPlayer.LastId);
            Assert.IsTrue(A.TryCommit(Piece.None));
            Assert.AreEqual(SoundId.MonumentHarpD4,SoundPlayer.LastId);
            Assert.IsFalse(A.TryCommit(Piece.None));
            Assert.AreEqual(before+3,SoundPlayer.PlayedCount);
        }
    }
}
#endif
