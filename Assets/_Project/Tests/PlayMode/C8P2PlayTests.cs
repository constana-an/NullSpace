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
using UnityEngine.InputSystem.Controls;
using Piece = NullSpace.Playtests.C8Window.Piece;
using Zone = NullSpace.Playtests.C8Trial.Zone;

namespace NullSpace.Tests.PlayMode
{
    public class C8P2Setup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            var generate = builder.GetMethod("GenerateLake");
            generate.Invoke(null,null);
            generate.Invoke(null,null);
            CollectionAssert.AreEqual(list,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P2Setup))]
    public class C8P2PlayTests : InputTestFixture
    {
        string file;
        Keyboard keys;
        C8Courtyard court;
        C8Window A => court.window;
        C8Window E => court.crossing;
        PlayerMotor M => A.input.Motor;
        C8Trial Trial => court.trial;

        public override void Setup()
        {
            base.Setup();
            keys = InputSystem.AddDevice<Keyboard>();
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


        C8Window F => court.moon;
        C8Window G => court.pavilion;

        IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P2.unity",
                new LoadSceneParameters(LoadSceneMode.Single));
            yield return new WaitForSeconds(.25f);
            court = Object.FindAnyObjectByType<C8Courtyard>();
            Assert.IsTrue(M.IsGrounded);
            Assert.IsFalse(A.input.Level.InSequence);
            foreach (PlayerVerb verb in System.Enum.GetValues(typeof(PlayerVerb)))
                Assert.IsFalse(LevelInfo.IsAllowed(A.input.Level,verb));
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
            float end = Time.time + 7;
            while (sign*(coordinate-Position()) > .19f && Time.time < end) yield return null;
            Release(keys.wKey);
            yield return new WaitForSeconds(.25f);
            Assert.That(Position(),Is.EqualTo(coordinate).Within(.2f),M.FeetPosition.ToString());
            Assert.IsTrue(M.IsGrounded);
        }

        IEnumerator Borrow(C8Window window, Piece piece, int steps)
        {
            Assert.AreSame(window,A.input.Interaction.CurrentTarget, M.FeetPosition.ToString());
            yield return Tap(keys.eKey);
            for (int i=0;i<steps;i++) yield return Tap(keys.dKey);
            Assert.AreEqual(piece,window.Selection);
            yield return Tap(keys.rKey);
            Assert.AreEqual(piece,window.Current,window.ErrorKey);
        }

        IEnumerator Stand(float x,float y,float z=0)
        {
            M.Teleport(new Vector3(x,y+.02f,z),Quaternion.identity);
            yield return new WaitForSeconds(.24f);
            Assert.IsTrue(M.IsGrounded,M.FeetPosition.ToString());
        }

        [UnityTest]
        public IEnumerator MainSolution_KeepBothSpansClimbAndRemovePavilion()
        {
            yield return Load();
            Assert.AreSame(Trial.lakeBank,M.GroundCollider);
            yield return Walk(-1.6f,true);
            yield return Face(180);
            yield return Borrow(E,Piece.Bridge,1);
            yield return Walk(0,true);
            yield return Walk(82);
            yield return Walk(2,true);
            yield return Walk(86);
            yield return Walk(-1.6f,true);
            yield return Face(180);
            Assert.AreSame(F,A.input.Interaction.CurrentTarget);
            yield return Tap(keys.eKey);
            yield return Tap(keys.dKey);
            Assert.AreEqual(Piece.NightBack,F.Selection);
            yield return Tap(keys.wKey);
            Assert.AreEqual(Piece.Night,F.Selection);
            Assert.AreEqual(Piece.None,F.Current);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Night,F.Current);
            yield return Walk(0,true);
            yield return Walk(97.5f);
            Assert.AreSame(Trial.terrace,M.GroundCollider);
            Assert.AreEqual(Piece.Bridge,E.Current);
            yield return Walk(-1.6f,true);
            yield return Face(180);
            yield return Borrow(G,Piece.Pavilion,0);
            yield return Walk(0,true);
            yield return Walk(105);
            Assert.AreSame(Trial.upper,M.GroundCollider);
            yield return Face(0,13);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,G.Current);
            yield return Walk(111);
            Assert.IsTrue(court.Reached);
        }

        [UnityTest]
        public IEnumerator ReverseHitsWallAndEarlyBridgeReturnDoesNotLockStairs()
        {
            yield return Load();
            Assert.IsTrue(E.TryCommit(Piece.Bridge));
            yield return Stand(86,3.6f,2);
            Assert.IsTrue(E.TryCommit(Piece.None));
            Assert.IsTrue(F.TryCommit(Piece.NightBack));
            yield return Walk(87.7f);
            yield return Walk(0,true);
            yield return Face(-90);
            Press(keys.wKey);
            yield return new WaitForSeconds(1.4f);
            Release(keys.wKey);
            Assert.That(M.FeetPosition.x,Is.InRange(83.8f,84.5f));
            Assert.Greater(M.FeetPosition.y,5);
            Assert.Less(M.FeetPosition.y,7.2f);
            Assert.IsFalse(F.TryCommit(Piece.Night));
            yield return Walk(87.7f);
            Assert.IsFalse(F.TryCommit(Piece.Night));
            Assert.AreEqual("c8.blocked",F.ErrorKey);
            yield return Walk(-1.65f,true);
            yield return Walk(86);
            yield return Face(180);
            yield return Tap(keys.eKey);
            yield return Tap(keys.wKey);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Night,F.Current);
            yield return Walk(0,true);
            yield return Walk(94);
            Assert.AreSame(Trial.terrace,M.GroundCollider);
            Assert.AreEqual(Piece.None,E.Current);
        }

        [UnityTest]
        public IEnumerator BridgeReturnFromEitherBankLeavesStairInPlace()
        {
            yield return Load();
            Assert.IsTrue(E.TryCommit(Piece.Bridge));
            Assert.IsTrue(F.TryCommit(Piece.Night));
            yield return Stand(85.75f,3.6f,1.8f);
            yield return Face(0,14);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,E.Current);
            yield return Load();
            Assert.AreEqual(Zone.Island,Trial.SafeZone);
            yield return Face(0,14);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Bridge,E.Current);
            yield return Stand(93.6f,7.2f,1.65f);
            yield return Face(0,14);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,E.Current);
            Assert.AreEqual(Piece.Night,F.Current);
        }

        [UnityTest]
        public IEnumerator RingOnlyRotatesPreviewAndDoesNotUnfoldDay()
        {
            yield return Load();
            yield return Stand(86,3.6f,-1.55f);
            yield return Face(180);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.DayBack,F.Selection);
            Press(keys.sKey);
            yield return new WaitForSeconds(.32f);
            Release(keys.sKey);
            Assert.AreEqual(Piece.Day,F.Selection);
            Assert.AreEqual(Piece.None,F.Current);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Day,F.Current);
            Assert.IsNull(F.Active.transform.Find("Collision/Ramp"));
            Assert.IsTrue(F.Of(Piece.Night).source.activeInHierarchy);
            Assert.IsEmpty(court.transform.Find("NightReflection").GetComponentsInChildren<Collider>(true));
            yield return Load();
            Assert.AreEqual(Piece.Day,F.Current);
            Assert.AreEqual(Zone.Island,Trial.SafeZone);
        }

        [UnityTest]
        public IEnumerator HiddenEaveStillSealsGateAndCanBeReborrowed()
        {
            yield return Load();
            Assert.IsTrue(G.TryCommit(Piece.Pavilion));
            foreach (var renderer in G.Active.GetComponentsInChildren<Renderer>()) renderer.enabled=false;
            foreach (float z in new[]{-.96f,0,.96f})
            {
                yield return Stand(104.7f,10.8f,z);
                yield return Face(90);
                Press(keys.wKey);
                for (int jump=0;jump<3;jump++)
                {
                    yield return Tap(keys.spaceKey);
                    yield return new WaitForSeconds(.53f);
                    Assert.Less(M.FeetPosition.x,106.26f);
                    Assert.IsFalse(court.Reached);
                }
                Release(keys.wKey);
            }
            yield return Stand(105,10.8f);
            yield return Face(0,13);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,G.Current);
            yield return Load();
            Assert.AreEqual(Zone.Upper,Trial.SafeZone);
            yield return Face(0,13);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Pavilion,G.Current);
            yield return Walk(97);
            Assert.AreSame(Trial.terrace,M.GroundCollider);
        }

        [UnityTest]
        public IEnumerator NightPathLeadsToOriginalAndBack()
        {
            yield return Load();
            yield return Walk(13.5f,true);
            yield return Walk(74);
            Assert.AreSame(Trial.nightCourt,M.GroundCollider);
            Assert.AreEqual(Piece.None,F.Current);
            yield return Walk(66.5f);
            yield return Walk(0,true);
            Assert.AreSame(Trial.lakeBank,M.GroundCollider);
            yield return Walk(60);
            Assert.AreSame(court.gallery,M.GroundCollider);
            Assert.IsFalse(court.Reached);
        }

        [UnityTest]
        public IEnumerator RetryAndResumeKeepIndependentlyBorrowedSources()
        {
            yield return Load();
            Assert.IsTrue(E.TryCommit(Piece.Bridge));
            Assert.IsTrue(F.TryCommit(Piece.Night));
            Assert.IsTrue(G.TryCommit(Piece.Pavilion));
            yield return Stand(105,10.8f);
            yield return Load();
            Assert.AreSame(Trial.upper,M.GroundCollider);
            Assert.AreEqual(Piece.Pavilion,G.Current);
            Press(keys.backspaceKey);
            yield return new WaitForSeconds(.9f);
            Release(keys.backspaceKey);
            Assert.AreSame(Trial.terrace,M.GroundCollider);
            Assert.AreEqual(Piece.None,G.LastBorrowed);
            Assert.AreEqual(Piece.Bridge,E.Current);
            Assert.AreEqual(Piece.Night,F.Current);
            Assert.AreEqual(Piece.Leaf,court.leaf.Current);
        }
    }
}
#endif
