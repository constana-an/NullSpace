#if UNITY_EDITOR
using System.Collections;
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

namespace NullSpace.Tests.PlayMode
{
    public class C8P2SpanSetup : IPrebuildSetup
    {
        public void Setup()
        {
            var list = EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray();
            var builder = System.Type.GetType("NullSpace.EditorTools.C8P0aBuilder, NullSpace.Editor",true);
            var generate = builder.GetMethod("GenerateSpan");
            generate.Invoke(null,null);
            generate.Invoke(null,null);
            CollectionAssert.AreEqual(list,EditorBuildSettings.scenes.Select(s => (s.path,s.enabled)).ToArray());
        }
    }

    [PrebuildSetup(typeof(C8P2SpanSetup))]
    public class C8P2SpanPlayTests : InputTestFixture
    {
        Keyboard keys;
        C8Courtyard court;
        C8Window A => court.window;
        PlayerMotor M => A.input.Motor;

        public override void Setup()
        {
            base.Setup();
            keys = InputSystem.AddDevice<Keyboard>();
            InputSystem.AddDevice<Mouse>();
        }

        IEnumerator Load()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode("Assets/_Project/Scenes/C8_P2Span.unity",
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

        void Measure(float length, float yaw, float error)
        {
            var shapes = A.Active.GetComponentsInChildren<BoxCollider>();
            var runs = shapes.Where(c=>c.name=="Walk").ToArray();
            var first = runs.First().bounds;
            var last = runs.Last().bounds;
            var tangent = A.Active.transform.forward;
            var start = first.center - Vector3.Scale(first.extents,tangent) + Vector3.up*first.extents.y;
            var end = last.center + Vector3.Scale(last.extents,tangent) + Vector3.up*last.extents.y;
            var goal = new Vector3(23.4f,8,court.farBank.bounds.min.z);
            var clear = shapes.Where(c=>c.name=="Ceiling").Min(c=>c.bounds.min.y)-first.max.y;
            float width = runs.Min(c=>Mathf.Min(c.bounds.size.x,c.bounds.size.z));
            float path = runs.Sum(c=>Mathf.Max(c.bounds.size.x,c.bounds.size.z));
            Debug.Log($"[C8 span] {A.Current} {start:F4}->{end:F4} yaw={A.Active.transform.eulerAngles.y:F1} error={Vector3.Distance(end,goal):F4} width={width:F4} clear={clear:F4} length={path:F4}");
            Assert.That(Vector3.Distance(start,new(23.4f,8,22.4f)),Is.LessThan(.001f));
            Assert.That(Vector3.Distance(end,goal),Is.EqualTo(error).Within(.001f));
            Assert.That(path,Is.EqualTo(length).Within(.001f));
            Assert.That(A.Active.transform.eulerAngles.y,Is.EqualTo(yaw).Within(.001f));
            Assert.That(clear,Is.EqualTo(2.6f).Within(.001f));
            Assert.That(width,Is.EqualTo(1.6f).Within(.001f));
        }

        [UnityTest]
        public IEnumerator GardenJoinsBothBanksInBothDirections()
        {
            yield return Load();
            Assert.AreSame(court.nearBank,M.GroundCollider);
            yield return Borrow(A,Piece.Garden,2);
            Measure(51.2f,0,0);
            yield return Walk(32.4f,true);
            yield return Walk(29.4f);
            yield return Walk(51.6f,true);
            yield return Walk(23.4f);
            yield return Walk(63,true);
            Assert.AreSame(court.farBank,M.GroundCollider);
            Assert.IsTrue(court.Reached);
            yield return Walk(51.6f,true);
            yield return Walk(29.4f);
            yield return Walk(32.4f,true);
            yield return Walk(23.4f);
            yield return Walk(20.9f,true);
            Assert.AreSame(court.nearBank,M.GroundCollider);
        }

        [UnityTest]
        public IEnumerator EmptySingleAndQuarterTurnLeaveNoIntermediateFloor()
        {
            yield return Load();
            foreach (var piece in new[]{Piece.None, Piece.Single, Piece.GardenSide})
            {
                if (piece!=Piece.None) Assert.IsTrue(A.TryCommit(piece),A.ErrorKey);
                if (piece==Piece.Single) Measure(19.2f,0,20);
                if (piece==Piece.GardenSide) Measure(51.2f,90,39.2f*Mathf.Sqrt(2));
                yield return Face(0);
                Press(keys.wKey);
                float limit=Time.time+7;
                float edge=piece==Piece.Single ? 41.6f : 22.4f;
                while (M.FeetPosition.z<edge-.22f && Time.time<limit) yield return null;
                Assert.IsTrue(M.IsGrounded);
                Assert.GreaterOrEqual(M.FeetPosition.z,edge-.22f);
                yield return Tap(keys.spaceKey);
                yield return new WaitForSeconds(.6f);
                Release(keys.wKey);
                yield return new WaitForSeconds(1.5f);
                Assert.IsFalse(court.Reached);
                Assert.AreSame(court.nearBank,M.GroundCollider,M.FeetPosition.ToString());
            }
        }
    }
}
#endif
