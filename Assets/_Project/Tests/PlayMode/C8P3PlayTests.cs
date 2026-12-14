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
    public class C8P3Setup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            var generate = builder.GetMethod("GenerateGarden");
            generate.Invoke(null,null);
            generate.Invoke(null,null);
            CollectionAssert.AreEqual(list,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P3Setup))]
    public class C8P3PlayTests : InputTestFixture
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
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P3.unity",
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
            float end = Time.time + 26;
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

        C8Window H => court.model;

        IEnumerator Turn(bool change)
        {
            yield return Face(0);
            Assert.AreSame(H.axis,A.input.Interaction.CurrentTarget,M.FeetPosition.ToString());
            yield return Tap(keys.eKey);
            Assert.IsTrue(H.Turning);
            if (change) yield return Tap(keys.dKey);
            yield return Tap(keys.rKey);
            Assert.IsTrue(H.axis.Open);
        }

        IEnumerator Cross()
        {
            yield return Walk(32.4f,true);
            yield return Walk(29.4f);
            yield return Walk(51.6f,true);
            yield return Walk(23.4f);
            Assert.IsFalse(court.Reached);
            yield return Walk(64,true);
            Assert.AreSame(court.tower,M.GroundCollider);
            Assert.IsTrue(court.Reached);
        }

        [UnityTest]
        public IEnumerator MainSolution_WalkFromOutsideThroughAllFiveActsAndBack()
        {
            yield return Load();
            Assert.AreSame(Trial.outside,M.GroundCollider);
            yield return Walk(-1.38f);
            yield return Face(180);
            yield return Borrow(A,Piece.Bridge,1);
            yield return Walk(14);
            yield return Walk(-1.8f,true);
            yield return Face(212);
            yield return Borrow(court.secondWindow,Piece.Stairs,0);
            yield return Walk(0,true);
            yield return Walk(26.55f);
            yield return Walk(-1.64f,true);
            yield return Face(180);
            yield return Borrow(court.tunnel,Piece.Passage,1);
            yield return Walk(0,true);
            yield return Walk(39.5f);
            yield return Walk(-1.64f,true);
            yield return Face(180);
            yield return Borrow(court.leaf,Piece.Leaf,2);
            yield return Walk(0,true);
            yield return Walk(66.5f);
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
            Assert.IsFalse(court.Reached);
            yield return Walk(8,true);
            yield return Walk(28.4f);
            yield return Walk(19.55f,true);
            yield return Turn(true);
            Assert.IsTrue(H.axis.Aligned);
            Assert.AreEqual(Piece.None,H.Current);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            yield return Face(-90);
            yield return Borrow(H,Piece.Garden,1);
            yield return Cross();
            Assert.AreEqual(Zone.Tower,Trial.SafeZone);
            yield return Load();
            Assert.IsTrue(court.Reached);
            Assert.AreSame(court.tower,M.GroundCollider);
            yield return Walk(51.6f,true);
            yield return Walk(29.4f);
            yield return Walk(32.4f,true);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            Assert.AreSame(court.study,M.GroundCollider);
            Assert.IsTrue(court.Reached);
        }

        [UnityTest]
        public IEnumerator HighRoadCanFrameButCannotTurnThenWalkBack()
        {
            yield return Load();
            yield return Walk(-5.6f);
            yield return Walk(18.25f,true);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            yield return Face(-90);
            yield return Borrow(H,Piece.GardenSide,1);
            Assert.IsFalse(H.TryCommit(Piece.Garden));
            Assert.IsFalse(H.axis.CanInteract);
            Assert.IsFalse(H.axis.Open);
            yield return Walk(18.25f,true);
            yield return Walk(-5.6f);
            yield return Walk(0,true);
            Assert.AreSame(court.nearBank,M.GroundCollider);
            Assert.IsFalse(court.Reached);
            Assert.AreEqual(Piece.None,A.Current);
        }

        [UnityTest]
        public IEnumerator SideJumpsAndThroughWallInteractionDoNotOpenShortcut()
        {
            yield return Load();
            yield return Stand(23.4f,8,20.9f);
            Assert.IsTrue(H.TryCommit(Piece.GardenSide));
            foreach(float z in new[]{17.25f,19.55f,21.75f})
            {
                yield return Stand(25.6f,8,z);
                yield return Face(90);
                Press(keys.wKey);
                for(int i=0;i<3;i++)
                {
                    yield return Tap(keys.spaceKey);
                    yield return Tap(keys.eKey);
                    yield return new WaitForSeconds(.55f);
                    Assert.IsFalse(H.Turning || H.axis.Open);
                    Assert.Less(M.FeetPosition.x,26.6f);
                }
                Release(keys.wKey);
            }
            Assert.IsFalse(court.Reached);
        }

        [UnityTest]
        public IEnumerator CancelTurnAndReplaceWrongSpanKeepOriginalUntilConfirmed()
        {
            yield return Load();
            yield return Stand(23.4f,8,20.9f);
            Assert.IsTrue(H.TryCommit(Piece.GardenSide));
            yield return Stand(28.4f,8,19.55f);
            yield return Face(0);
            yield return Tap(keys.eKey);
            yield return Tap(keys.dKey);
            Assert.AreEqual(Piece.Garden,H.Selection);
            H.Cancel();
            Assert.IsFalse(H.axis.Open || H.axis.Aligned);
            yield return Turn(true);
            yield return Load();
            Assert.AreEqual(Piece.GardenSide,H.Current);
            Assert.IsTrue(H.axis.Aligned && H.axis.Open);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            yield return Face(-90);
            yield return Borrow(H,Piece.Garden,0);
            yield return Face(-90);
            yield return Tap(keys.eKey);
            yield return Tap(keys.aKey);
            yield return Tap(keys.rKey);
            Assert.AreEqual(Piece.Single,H.Current);
            yield return Walk(40,true);
            Assert.IsFalse(H.TryCommit(Piece.Garden));
            Assert.IsFalse(court.Reached);
            yield return Walk(20.9f,true);
            yield return Face(-90);
            yield return Borrow(H,Piece.Garden,1);
            yield return Cross();
        }

        [UnityTest]
        public IEnumerator LandingNeedsBothBearingsAndStableFootingThenOnlySettlesOnce()
        {
            yield return Load();
            yield return Stand(28.4f,8,19.55f);
            yield return Turn(true);
            Assert.IsTrue(H.TryCommit(Piece.Garden));
            var road=H.Active.transform;
            var origin=road.position;
            road.position+=Vector3.back;
            Physics.SyncTransforms();
            yield return Stand(23.4f,8,64);
            yield return new WaitForSeconds(.5f);
            Assert.IsFalse(court.Reached);
            road.position=origin;
            Physics.SyncTransforms();
            var middle=road.GetComponentsInChildren<BoxCollider>().Where(c=>c.name=="Walk").ElementAt(2);
            middle.enabled=false;
            yield return new WaitForSeconds(.3f);
            Assert.IsFalse(court.Reached);
            middle.enabled=true;
            yield return new WaitForSeconds(.08f);
            Assert.IsFalse(court.Reached);
            yield return new WaitForSeconds(.2f);
            Assert.IsTrue(court.Reached);
            Assert.AreEqual(Zone.Tower,Trial.SafeZone);
            yield return Stand(23.4f,8,20.9f);
            Press(keys.backspaceKey);
            yield return new WaitForSeconds(.85f);
            Release(keys.backspaceKey);
            Assert.IsTrue(court.Reached);
            Assert.AreEqual(Piece.None,H.Current);
            Assert.IsTrue(H.axis.Open && H.axis.Aligned);
            yield return Load();
            Assert.AreEqual(Zone.Study,Trial.SafeZone);
            Assert.IsTrue(court.Reached);
        }

        [UnityTest]
        public IEnumerator SidewaysGardenCannotEnterRearFromOutsideTheDoor()
        {
            yield return Load();
            yield return Stand(23.4f,8,20.9f);
            Assert.IsTrue(H.TryCommit(Piece.GardenSide));
            yield return Stand(33.4f,8,17.6f);
            yield return Face(-90);
            Press(keys.wKey);
            yield return Tap(keys.spaceKey);
            yield return new WaitForSeconds(1.25f);
            Release(keys.wKey);
            Assert.IsFalse(H.axis.Open || court.Reached);
            Assert.AreNotSame(Trial.rear,M.GroundCollider);
            Assert.AreEqual(Zone.Study,Trial.SafeZone);
        }

        [UnityTest]
        public IEnumerator NoArrivalForWindowProximityOrAnUnconnectedTower()
        {
            yield return Load();
            yield return Stand(23.4f,8,22.2f);
            yield return new WaitForSeconds(.8f);
            Assert.AreSame(court.study,M.GroundCollider);
            foreach (var piece in new[]{Piece.None,Piece.Single,Piece.GardenSide})
            {
                yield return Stand(23.4f,8,20.9f);
                if (piece!=Piece.None) Assert.IsTrue(H.TryCommit(piece));
                yield return Stand(23.4f,8,64);
                yield return new WaitForSeconds(.4f);
                Assert.IsFalse(court.Reached);
                Assert.AreEqual(Zone.Study,Trial.SafeZone);
            }
        }
    }
}
#endif
