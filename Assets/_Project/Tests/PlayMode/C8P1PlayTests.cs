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
    public class C8P1Setup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            var generate = builder.GetMethod("GenerateMountain");
            generate.Invoke(null,null);
            generate.Invoke(null,null);
            CollectionAssert.AreEqual(list,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P1Setup))]
    public class C8P1PlayTests : InputTestFixture
    {
        string file;
        Keyboard keys;
        C8Courtyard court;
        C8Window A => court.window;
        C8Window B => court.secondWindow;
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


        C8Window C => court.tunnel;
        C8Window D => court.leaf;

        IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P1.unity",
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

        [UnityTest]
        public IEnumerator MainSolution_CrossClimbFrameAndWalkBothSpans()
        {
            yield return Load();
            yield return Borrow(A,Piece.Bridge,1);
            yield return Walk(14);
            yield return Walk(-1.8f,true);
            yield return Face(212);
            yield return Borrow(B,Piece.Stairs,0);
            yield return Walk(0,true);
            yield return Walk(26.55f);
            Assert.AreSame(Trial.platform,M.GroundCollider);
            yield return Walk(-1.64f,true);
            yield return Face(180);
            yield return Borrow(C,Piece.Passage,1);
            yield return Walk(0,true);
            yield return Walk(39.5f);
            Assert.AreSame(Trial.cliff,M.GroundCollider);
            yield return Walk(-1.64f,true);
            yield return Face(180);
            yield return Borrow(D,Piece.Leaf,2);
            yield return Walk(0,true);
            yield return Walk(61.3f);
            Assert.IsTrue(court.Reached);
            Assert.AreSame(court.gallery,M.GroundCollider);
        }

        IEnumerator Stand(float x)
        {
            M.Teleport(new Vector3(x,3.62f,0),Quaternion.identity);
            yield return new WaitForSeconds(.28f);
            Assert.IsTrue(M.IsGrounded,M.FeetPosition.ToString());
        }

        [UnityTest]
        public IEnumerator SourceSelectionDoesNotCopyMountainsOrChangeWithBackdrop()
        {
            yield return Load();
            Assert.AreSame(C.crops[1].source,D.crops[1].source);
            Assert.AreEqual(0,D.crops[2].preview.GetComponentsInChildren<Collider>(true).Length);
            Assert.IsFalse(C.TryCommit(Piece.Leaf));
            Assert.IsTrue(C.TryCommit(Piece.Stone));
            Assert.AreEqual(Vector3.one,C.Active.transform.localScale);
            Assert.IsNotNull(C.Active.transform.Find("Geometry/Crest"));
            Assert.IsTrue(C.TryCommit(Piece.Passage));
            Assert.IsNull(C.Active.transform.Find("Geometry/Crest"));
            Assert.AreEqual(2,C.Active.GetComponentsInChildren<Renderer>().Count(r => r.name == "Rill"));
            var floor = C.Active.transform.Find("Collision/Groove").GetComponent<BoxCollider>();
            Assert.AreEqual(10,floor.bounds.size.x,.001f);
            Assert.AreEqual(4,floor.bounds.size.z,.001f);
            Assert.IsTrue(C.TryCommit(Piece.None));
            foreach (var r in court.GetComponentsInChildren<Renderer>().Where(r => r.name == "DistantPeak"))
                r.transform.position = new Vector3(33,5,-17);
            Assert.IsTrue(C.TryCommit(Piece.Passage));
            Assert.IsFalse(C.Active.GetComponentsInChildren<Renderer>().Any(r => r.name == "DistantPeak"));
            Assert.AreEqual(10,floor.bounds.size.x,.001f);
            Assert.IsTrue(D.TryCommit(Piece.Passage));
            Assert.AreNotSame(C.Active,D.Active);
            Assert.IsTrue(D.TryCommit(Piece.Leaf));
            Assert.AreEqual(20,D.Active.transform.localScale.x);
            Assert.IsNull(D.Active.transform.Find("Collision/Groove"));
            var bounds = D.Active.GetComponentsInChildren<BoxCollider>().Select(b => b.bounds).ToArray();
            Assert.AreEqual(16.5f,bounds.Max(b=>b.max.x)-bounds.Min(b=>b.min.x),.001f);
            Assert.IsTrue(C.crops[0].source.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator CropsRejectBodyOtherWindowAndUnsupportedReturn()
        {
            yield return Load();
            yield return Stand(40);
            D.landing.position = M.FeetPosition + Vector3.up*.5f;
            Assert.IsFalse(D.TryCommit(Piece.Leaf));
            Assert.AreEqual("c8.blocked",D.ErrorKey);
            Assert.IsTrue(C.TryCommit(Piece.Passage));
            D.landing.position = C.landing.position;
            Assert.IsFalse(D.TryCommit(Piece.Leaf));
            Assert.AreEqual("c8.overlap",D.ErrorKey);
            Assert.AreEqual(Piece.None,D.LastBorrowed);
            yield return Stand(32);
            Assert.IsFalse(C.TryCommit(Piece.None));
            Assert.AreEqual("c8.support",C.ErrorKey);
            Assert.IsFalse(C.TryCommit(Piece.Stone));
            Assert.AreEqual(Piece.Passage,C.Current);
        }

        [UnityTest]
        public IEnumerator CancelResumeRemoteReborrowAndWalkBackThroughOpening()
        {
            yield return Load();
            Assert.IsTrue(C.TryCommit(Piece.Passage));
            Assert.IsTrue(D.TryCommit(Piece.Leaf));
            yield return Stand(40);
            D.Interact();
            D.Cycle(-1);
            Assert.AreEqual(Piece.Passage,D.Selection);
            Assert.IsTrue(D.detail.enabled);
            D.Cancel();
            Assert.IsFalse(D.detail.enabled);
            Assert.AreEqual(Piece.Leaf,D.Current);
            yield return Walk(39.5f);
            yield return Walk(1.64f,true);
            yield return Face(0,12);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.None,C.Current);
            yield return null;
            yield return Load();
            Assert.AreEqual(Zone.Cliff,Trial.SafeZone);
            Assert.AreSame(Trial.cliff,M.GroundCollider);
            Assert.AreEqual(Piece.None,C.Current);
            Assert.AreEqual(Piece.Leaf,D.Current);
            yield return Walk(39.5f);
            yield return Walk(1.64f,true);
            yield return Face(0,12);
            yield return Tap(keys.eKey);
            Assert.AreEqual(Piece.Passage,C.Current);
            yield return Walk(0,true);
            yield return Walk(26.5f);
            Assert.AreSame(Trial.platform,M.GroundCollider);
            Assert.AreEqual(Piece.Leaf,D.Current);
        }

        [UnityTest]
        public IEnumerator WrongCropsCanBeReplacedAndFirstBridgeStillLeadsHome()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            yield return Stand(26.55f);
            Assert.IsTrue(C.TryCommit(Piece.Stone));
            Assert.IsFalse(C.TryCommit(Piece.Leaf));
            Assert.AreEqual(Piece.Stone,C.Current);
            C.Interact();
            C.Cycle(1);
            C.Confirm();
            Assert.AreEqual(Piece.Passage,C.Current);
            yield return Walk(40);
            Assert.IsTrue(D.TryCommit(Piece.Passage));
            yield return Walk(51);
            Assert.IsTrue(M.GroundCollider.transform.IsChildOf(D.Active.transform));
            Assert.IsFalse(D.TryCommit(Piece.Leaf));
            yield return Walk(40);
            Assert.IsTrue(D.TryCommit(Piece.Leaf));
            yield return Walk(26);
            yield return Walk(14);
            yield return Walk(-1.38f);
            Assert.AreSame(court.nearBank,M.GroundCollider);
            Assert.AreEqual(Piece.Leaf,D.Current);
        }

        [UnityTest]
        public IEnumerator FallAndLocalRetryLeaveFirstActIntact()
        {
            yield return Load();
            Assert.IsTrue(A.TryCommit(Piece.Bridge));
            Assert.IsTrue(B.TryCommit(Piece.Stairs));
            Assert.IsTrue(C.TryCommit(Piece.Passage));
            Assert.IsTrue(D.TryCommit(Piece.Stone));
            yield return Stand(40);
            M.Teleport(new Vector3(51,-1,0),Quaternion.identity);
            yield return new WaitForSeconds(.32f);
            Assert.AreSame(Trial.cliff,M.GroundCollider);
            Press(keys.backspaceKey);
            yield return new WaitForSeconds(.9f);
            Release(keys.backspaceKey);
            Assert.AreSame(Trial.platform,M.GroundCollider);
            Assert.AreEqual(Piece.Bridge,A.Current);
            Assert.AreEqual(Piece.Stairs,B.Current);
            Assert.AreEqual(Piece.None,C.Current);
            Assert.AreEqual(Piece.None,D.LastBorrowed);
        }
    }
}
#endif
