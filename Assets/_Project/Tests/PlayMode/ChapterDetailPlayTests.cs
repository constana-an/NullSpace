using System.Collections;
using System.Linq;
using NullSpace.Core;
using NullSpace.Puzzles;
using NullSpace.Rendering;
using NullSpace.Rooms;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace NullSpace.Tests.PlayMode
{
    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ChapterDetailFoldTests : LevelC3TPlayTests
    {
        protected override string SceneName => LevelC3T1Autoplay.Id;

        [UnityTest]
        public IEnumerator TurnFollowsHoldAndStopsOnPause()
        {
            yield return LoadRobot();
            const string a = "Socket_H_f1", b = "Socket_P_f1";
            yield return SeeFrom(new Vector3(-3.64f, 0, -1.64f), b);
            yield return AimAt(Graph.FrameOf(a).Center);
            var edge = Graph.FoldRenderers(a).Single(r => r.GetComponent<ComicPaperEdge>());
            int rest = edge.GetComponent<MeshFilter>().sharedMesh.vertexCount;
            var audio = Fold.FeedbackAudio;
            var original = audio.GetComponents<AudioSource>();
            var eye = Fold.PlayerCamera.transform;
            float pan = Vector3.Dot(eye.right, (Graph.FrameOf(b).Center - eye.position).normalized);
            Assert.IsTrue(Fold.Enter());
            Fold.Confirm();
            Assert.IsTrue(Fold.SelectTarget(b));
            Fold.Confirm();
            yield return WaitUntil(() => Fold.FoldProgress > .12f, 1);
            Assert.IsTrue(Graph.IsHeldClosed(a) && Graph.IsHeldClosed(b));
            GamePause.Pause();
            try
            {
                yield return null;
                float progress = Fold.FoldProgress;
                yield return null;
                Assert.AreEqual(progress, Fold.FoldProgress);
                Assert.Greater(edge.GetComponent<MeshFilter>().sharedMesh.vertexCount, rest);
            }
            finally { GamePause.Resume(); }
            yield return WaitUntil(() => Fold.Mode == FoldMode.Idle, 2);
            yield return null;
            Assert.IsFalse(edge.enabled);
            Assert.IsTrue(Graph.IsTraversable(a));
            var response = audio.GetComponents<AudioSource>().Except(original).Single();
            Assert.AreEqual(pan * .78f, response.panStereo, .01f, "the answering leaf lies in the target direction");
            Assert.That(original.All(s => Mathf.Approximately(s.panStereo, 0)), "other cues remain centred");
            Assert.AreEqual(rest, edge.GetComponent<MeshFilter>().sharedMesh.vertexCount);
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ChapterDetailMirrorTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C5_Monument";

        [UnityTest]
        public IEnumerator HandWheelCoastsWithoutMovingOpticsAndResets()
        {
            yield return LoadAndSettle();
            var mirror = MirrorSystem.Find().Mirror("M_H");
            var art = mirror.GetComponent<BoulleeMirrorArt>();
            var comfort = ComfortSettings.Rotation;
            try
            {
                foreach (var mode in new[] { RotationComfort.Smooth, RotationComfort.ReducedMotion })
                {
                    ComfortSettings.Rotation = mode;
                    mirror.TryGrab("Crank_H_Island");
                    Assert.IsTrue(mirror.IsCranking);
                    for (int i = 0; i < 6; i++)
                    {
                        mirror.Crank(1f, Time.deltaTime);
                        yield return null;
                    }
                    Assert.Greater(Mathf.Abs(art.WheelDegrees), 0);
                    mirror.ReleaseCrank();
                    float yaw = mirror.Yaw;
                    var light = mirror.CurrentLight;
                    var plate = mirror.PlatePivot.rotation;
                    yield return null;
                    Assert.AreEqual(mode == RotationComfort.Smooth, Mathf.Abs(art.CoastDegrees) > .001f);
                    yield return new WaitForSeconds(BoulleeMirrorArt.SettleSeconds + .1f);
                    Assert.Zero(art.CoastDegrees);
                    Assert.AreEqual(yaw, mirror.Yaw);
                    Assert.AreEqual(yaw, mirror.CommittedYaw);
                    Assert.AreEqual(light, mirror.CurrentLight);
                    Assert.AreEqual(plate, mirror.PlatePivot.rotation);
                    mirror.SetYawImmediate(mirror.InitialYaw);
                    yield return null;
                    Assert.Zero(art.WheelDegrees);
                }
            }
            finally { ComfortSettings.Rotation = comfort; }
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ChapterDetailSchoolTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C4_School";

        [UnityTest]
        public IEnumerator CasesShareModelsWithoutExtraColliders()
        {
            yield return LoadAndSettle();
            var boxes = MovableBody.All.Where(b => b.Id.StartsWith("Box_") && b.Id != "Box_B401").ToArray();
            Assert.AreEqual(5, boxes.Length);
            Assert.AreEqual(2, boxes.Select(b => b.GetComponent<MeshFilter>().sharedMesh).Distinct().Count());
            foreach (var b in boxes)
            {
                Assert.AreEqual(4, b.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
                Assert.IsFalse(b.GetComponentsInChildren<Renderer>(true).Any(r => r.name.StartsWith("Batten_")));
            }
            var lt = Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None).Single(r => r.RoomId == "Room_LT");
            var detail = lt.transform.Find("SchoolStudy Enamel");
            Assert.IsNotNull(detail);
            Assert.IsEmpty(detail.GetComponentsInChildren<Collider>(true));
        }
    }

    [PrebuildSetup(typeof(GeneratedScenesSetup))]
    public class ChapterDetailInnTests : LevelRobotFixture
    {
        protected override string SceneName => "Level_C6_SnowInn";

        [UnityTest]
        public IEnumerator WeatherBatchesStayWithTheirRooms()
        {
            yield return LoadAndSettle();
            var batches = Object.FindObjectsByType<FirstLightAir>(FindObjectsInactive.Include, FindObjectsSortMode.None)
                .Where(r => r.name == "Inn Air").ToArray();
            CollectionAssert.AreEquivalent(new[] { "Room_GATE", "Room_YARD", "Room_COURT", "Room_POND", "Room_BATH" },
                batches.Select(b => b.GetComponentInParent<RoomShell>().RoomId));
            foreach (var batch in batches)
            {
                Assert.IsNull(batch.GetComponent<Collider>());
                Assert.IsNotNull(batch.GetComponent<MeshRenderer>().sharedMaterial.GetTexture("_Puff"));
                Assert.AreEqual(1, batch.GetComponent<MeshFilter>().sharedMesh.subMeshCount);
            }
        }
    }
}
