#if UNITY_EDITOR
using System.Collections;
using System.IO;
using System.Linq;
using NullSpace.Core;
using NullSpace.Player;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;
using Piece = NullSpace.Playtests.C8Window.Piece;
using Zone = NullSpace.Playtests.C8Trial.Zone;

namespace NullSpace.Tests.PlayMode
{
    public class C8P0cSetup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            var generate = builder.GetMethod("GenerateTrial");
            generate.Invoke(null,null);
            generate.Invoke(null,null);
            CollectionAssert.AreEqual(list,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P0cSetup))]
    public class C8P0cPlayTests : InputTestFixture
    {
        string file;
        Keyboard keys;
        Gamepad pad;
        C8Courtyard yard;
        C8Window A => yard.window;
        C8Window B => yard.secondWindow;
        PlayerMotor Motor => A.input.Motor;
        C8Trial Trial => yard.trial;

        public override void Setup()
        {
            base.Setup();
            keys = InputSystem.AddDevice<Keyboard>();
            pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.AddDevice<Mouse>();
            file = Path.Combine(Application.temporaryCachePath,"trial-" + System.Guid.NewGuid() + ".json");
            C8Trial.TestPath = file;
        }

        public override void TearDown()
        {
            GamePause.Resume();
            C8Trial.TestPath = null;
            C8Trial.TestMenu = false;
            File.Delete(file);
            File.Delete(file + SafeFile.TempSuffix);
            base.TearDown();
        }

        IEnumerator Menu(string button)
        {
            C8Trial.TestMenu = true;
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P0c.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            yard = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.IsTrue(GamePause.IsPaused);
            GamePause.Back();
            Assert.IsTrue(GamePause.IsPaused);
            Submit(button);
            yield return GameClock.WaitUnscaled(.25f);
        }

        void Submit(string id)
        {
            var button = yard.hud.rootVisualElement.Q<Button>(id);
            Assert.AreEqual(DisplayStyle.Flex,button.resolvedStyle.display);
            using var submit = NavigationSubmitEvent.GetPooled();
            submit.target = button;
            button.SendEvent(submit);
        }

        [UnityTest]
        public IEnumerator MenuKeepsRunAcrossResumeAndChangesItOnlyOnConfirmedNewTrial()
        {
            yield return Menu("NewTrial");
            Assert.IsFalse(GamePause.IsPaused);
            string id = Trial.RunId;
            Assert.IsNotEmpty(id);
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            yield return null;
            yield return Menu("Continue");
            Assert.AreEqual(id,Trial.RunId);
            Assert.AreEqual(Piece.Bridge,A.Current);
            string previous = File.ReadAllText(file);
            GamePause.Pause();
            yield return null;
            Submit("NewTrial");
            yield return null;
            Assert.IsTrue(GamePause.IsPaused);
            Assert.AreEqual(previous,File.ReadAllText(file));
            Submit("NewTrial");
            yield return GameClock.WaitUnscaled(.25f);
            Assert.IsFalse(GamePause.IsPaused);
            Assert.AreNotEqual(id,Trial.RunId);
            Assert.AreEqual(Piece.None,A.LastBorrowed);
            Assert.IsFalse(yard.Reached);
            var logs = Directory.GetFiles(Path.GetDirectoryName(file),"trial-*-" + id + ".tsv");
            Assert.AreEqual(2,logs.Length);
            Assert.IsTrue(logs.Any(f => File.ReadAllText(f).Contains("resume")));
            foreach (var path in logs) File.Delete(path);
            foreach (var path in Directory.GetFiles(Path.GetDirectoryName(file),"trial-*-" + Trial.RunId + ".tsv"))
                File.Delete(path);
        }

        IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P0c.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(.18f);
            yard = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.AreEqual(file,Trial.SavePath);
            Assert.IsTrue(Motor.IsGrounded);
            Assert.IsFalse(A.Framing || B.Framing || Motor.InStasis);
            Assert.IsTrue(A.input.PlayerCamera.ViewCamera.enabled);
            Assert.IsFalse(A.input.Level.InSequence);
            Assert.IsTrue(A.input.DisableDebugMovement);
            Assert.AreEqual(3,Object.FindObjectsByType<C8ReturnPanel>(FindObjectsSortMode.None).Length);
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Assert.IsFalse(LevelInfo.IsAllowed(A.input.Level,verb));
        }

        IEnumerator Stand(float x,float y,float z=0,float yaw=0)
        {
            Motor.Teleport(new Vector3(x,y+.02f,z),Quaternion.Euler(0,yaw,0));
            yield return new WaitForSeconds(.25f);
            Assert.IsTrue(Motor.IsGrounded);
        }

        IEnumerator Reload(Zone zone, Piece a, Piece b)
        {
            yield return null;
            yield return Load();
            Assert.AreEqual(zone,Trial.SafeZone);
            Assert.AreEqual(a,A.Current);
            Assert.AreEqual(b,B.Current);
            Assert.AreSame(zone switch {
                Zone.Near => yard.nearBank, Zone.Far => yard.farBank,
                Zone.Platform => Trial.platform, _ => yard.gallery
            }, Motor.GroundCollider);
        }

        [UnityTest]
        public IEnumerator LegacySaveKeepsItsLayoutAndDoesNotFaceReturnPanel()
        {
            File.WriteAllText(file,"{\"layout\":\"P0c.1-fc4a9c84831bba9d4d1bfa8131a2e4ec\",\"zone\":2,\"a\":2,\"lastA\":2,\"b\":1,\"lastB\":1,\"reached\":false}");
            yield return Load();
            Assert.AreSame(yard.farBank,Motor.GroundCollider);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.IsFalse(A.input.Interaction.CurrentTarget is C8ReturnPanel);
            Assert.IsNotEmpty(Trial.RunId);
            StringAssert.Contains(Trial.RunId,File.ReadAllText(file));
        }

        [UnityTest]
        public IEnumerator CrossClimbReturnAndExitResumeOnFixedGround()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            yield return Stand(14,0);
            yield return Reload(Zone.Far,Piece.Bridge,Piece.None);
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            yield return Stand(20.7f,3.6f,1);
            yield return Reload(Zone.Platform,Piece.Bridge,Piece.Stairs);
            Assert.IsTrue(A.TryCommit(Piece.None));
            yield return Reload(Zone.Platform,Piece.None,Piece.Stairs);
            Assert.AreEqual(Piece.Bridge,A.LastBorrowed);
            Assert.IsFalse(Physics.CheckSphere(new(12,4.5f,2.4f),.05f));
            Assert.IsFalse(yard.Reached);
            yield return Stand(11.2f,3.6f,2.4f);
            yield return Reload(Zone.Exit,Piece.None,Piece.Stairs);
            Assert.IsTrue(yard.Reached);
        }

        [UnityTest]
        public IEnumerator PreviewAndRejectedReplacementNeverChangeSave()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            yield return Stand(14,0,-1.8f,212);
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            yield return null;
            var text = File.ReadAllText(file);
            Press(keys.eKey);
            yield return null;
            Release(keys.eKey);
            yield return null;
            Assert.IsTrue(B.Framing && B.bridge.preview.activeSelf);
            Assert.AreEqual(text,File.ReadAllText(file));
            yield return Reload(Zone.Far,Piece.Bridge,Piece.Stairs);
            yield return Stand(6,0);
            Assert.IsFalse(A.TryCommit(Piece.Stairs));
            Assert.AreEqual("c8.support",A.ErrorKey);
            yield return null;
            Assert.AreEqual(text,File.ReadAllText(file));
            yield return Reload(Zone.Far,Piece.Bridge,Piece.Stairs);
        }

        [UnityTest]
        public IEnumerator BothSourcesAndEmptyHistoriesRoundTrip()
        {
            yield return Load();
            foreach (var piece in new[] { Piece.Stairs,Piece.Bridge })
            {
                Assert.IsTrue(A.TryCommit(piece));
                Assert.IsTrue(B.TryCommit(piece));
                yield return Reload(Zone.Near,piece,piece);
                Assert.AreNotSame(A.Active,B.Active);
                Assert.IsTrue(B.TryCommit(Piece.None));
                yield return Reload(Zone.Near,piece,Piece.None);
                Assert.AreEqual(piece,B.LastBorrowed);
                Assert.IsTrue(A.TryCommit(Piece.None));
                yield return Reload(Zone.Near,Piece.None,Piece.None);
                Assert.AreEqual(piece,A.LastBorrowed);
                Assert.AreEqual(piece,B.LastBorrowed);
                var panels = Object.FindObjectsByType<C8ReturnPanel>(FindObjectsSortMode.None);
                foreach (var panel in panels.Where(p => p.window == B))
                {
                    panel.Interact();
                    Assert.AreEqual(piece,B.Current);
                    Assert.AreEqual(Piece.None,A.Current);
                    panel.Interact();
                }
            }
        }

        [UnityTest]
        public IEnumerator RetryCancelsPreviewAndClearsBothWindowsOnlyAfterHold()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            yield return Stand(14,0,-1.8f,212);
            B.Interact();
            Press(keys.backspaceKey);
            yield return new WaitForSeconds(.18f);
            Assert.IsFalse(B.Framing);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Release(keys.backspaceKey);
            yield return null;
            B.Interact();
            Assert.IsTrue(B.Framing);
            Press(keys.backspaceKey);
            yield return new WaitForSeconds(.9f);
            Assert.AreSame(yard.nearBank,Motor.GroundCollider);
            Assert.IsFalse(B.Framing || Motor.InStasis);
            Assert.AreEqual(Piece.None,A.LastBorrowed);
            Assert.AreEqual(Piece.None,B.LastBorrowed);
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            yield return new WaitForSeconds(.8f);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Release(keys.backspaceKey);
            yield return null;
            GamePause.Pause();
            Press(pad.leftStickButton);
            yield return GameClock.WaitUnscaled(.85f);
            Release(pad.leftStickButton);
            Assert.IsFalse(GamePause.IsPaused);
            yield return Reload(Zone.Near,Piece.None,Piece.None);
            Assert.IsFalse(yard.Reached);
            Assert.AreEqual(Piece.None,A.LastBorrowed);
            Assert.AreEqual(Piece.None,B.LastBorrowed);
        }

        [UnityTest]
        public IEnumerator FailedWritePreservesPreviousFileAndRetriesCurrentState()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            yield return null;
            var previous = File.ReadAllText(file);
            var temp = file + SafeFile.TempSuffix;
            Directory.CreateDirectory(temp);
            try
            {
                Assert.IsTrue(B.TryCommit(Piece.Stairs));
                yield return null;
                Assert.IsTrue(Trial.SaveFailed);
                Assert.AreEqual(previous,File.ReadAllText(file));
            }
            finally { Directory.Delete(temp); }
            yield return GameClock.WaitUnscaled(3.2f);
            Assert.IsFalse(Trial.SaveFailed);
            yield return Reload(Zone.Near,Piece.Bridge,Piece.Stairs);
        }

        [UnityTest]
        public IEnumerator InvalidLayoutOrPieceCannotPartiallyRestore()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            yield return null;
            string valid = File.ReadAllText(file);
            foreach (var bad in new[] { "{", valid.Replace(Trial.layout,"obsolete"),
                valid.Replace("\"b\":1","\"b\":99"), valid.Replace("\"lastA\":2","\"lastA\":0") })
            {
                Assert.AreNotEqual(valid,bad);
                File.WriteAllText(file,bad);
                yield return Load();
                Assert.AreEqual(bad,File.ReadAllText(file));
                Assert.AreEqual(Piece.None,A.Current);
                Assert.AreEqual(Piece.None,B.LastBorrowed);
                Assert.AreSame(yard.nearBank,Motor.GroundCollider);
            }
            File.Delete(file);
            File.WriteAllText(file+SafeFile.TempSuffix,valid);
            yield return Reload(Zone.Near,Piece.Bridge,Piece.Stairs);
        }
    }
}
#endif
