using System.Collections;
using System.Linq;
using NullSpace.Playtests;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Piece = NullSpace.Playtests.C8Window.Piece;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public sealed class C8PicturePlayTests : LevelRobotFixture
    {
        protected override string SceneName => C8Trial.LevelId;

        [UnityTest]
        public IEnumerator EachFrameKeepsItsPreviewSeparateAndRestoresTheCameraOnCancel()
        {
            yield return LoadAndSettle();
            var yard = Object.FindAnyObjectByType<C8Courtyard>();
            foreach (var frame in new[] { yard.window, yard.secondWindow, yard.tunnel,
                yard.leaf, yard.crossing, yard.moon, yard.pavilion, yard.model })
            {
                var camera = frame.overview;
                var mask = camera.cullingMask;
                var pose = camera.transform.position;
                var size = camera.orthographicSize;
                frame.Interact();
                yield return null;
                Assert.AreSame(frame,yard.Frame);
                Assert.AreNotEqual(mask,camera.cullingMask,frame.Id);
                Assert.IsFalse(frame.detail && frame.detail.enabled);
                frame.Cycle(1);
                yield return null;
                Assert.IsTrue(frame.Of(frame.Selection).preview.activeSelf);
                Assert.IsNull(frame.Active);
                frame.Cancel();
                yield return null;
                Assert.IsFalse(camera.enabled);
                Assert.IsTrue(frame.input.PlayerCamera.ViewCamera.enabled);
                Assert.AreEqual(mask,camera.cullingMask);
                Assert.AreEqual(pose,camera.transform.position);
                Assert.AreEqual(size,camera.orthographicSize);
            }
        }

        [UnityTest]
        public IEnumerator RevisitingTheCurrentCropAndPreviewingReturnPreservesSupport()
        {
            yield return LoadAndSettle();
            var frame = Object.FindAnyObjectByType<C8Courtyard>().tunnel;
            Assert.IsTrue(frame.TryCommit(Piece.Passage));
            var support = frame.Active;
            frame.Interact();
            yield return null;
            Assert.AreEqual(Piece.Passage,frame.Selection);
            Assert.IsTrue(support.GetComponentsInChildren<Renderer>().All(r=>!r.enabled));
            frame.Cycle(-1);
            frame.Cycle(-1);
            yield return null;
            Assert.AreEqual(Piece.None,frame.Selection);
            Assert.AreSame(support,frame.Active);
            Assert.IsTrue(support.GetComponentsInChildren<BoxCollider>().Any(c=>c.enabled));
            frame.Cancel();
            yield return null;
            Assert.AreSame(support,frame.Active);
            Assert.IsTrue(support.GetComponentsInChildren<Renderer>().All(r=>r.enabled));
        }
    }
}
