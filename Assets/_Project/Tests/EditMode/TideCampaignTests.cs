using System;
using System.IO;
using System.Linq;
using NUnit.Framework;
using NullSpace.Core;
using NullSpace.EditorTools;
using NullSpace.Puzzles;

namespace NullSpace.Tests.EditMode
{
    public class TideCampaignTests
    {
        string previous, folder;
        const string Tide = TideCampaign.LevelId;
        const string Garden = Playtests.C8Trial.LevelId;

        [SetUp] public void Start()
        {
            previous = GameProgress.FilePathOverride;
            folder = Path.Combine(Path.GetTempPath(), "Tide-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            GameProgress.FilePathOverride = Path.Combine(folder, "progress.json");
            GameProgress.Reload();
        }

        [TearDown] public void Stop()
        {
            GameProgress.FilePathOverride = previous;
            GameProgress.Reload();
            Directory.Delete(folder, true);
        }

        [Test] public void AnOldEndingDoesNotAwardTheNewChapter()
        {
            File.WriteAllText(GameProgress.FilePath,
                "{\"version\":1,\"gameCompleted\":true,\"currentLevel\":\"" + Garden +
                "\",\"levels\":[],\"chaptersCompleted\":[\"ch1\",\"ch3\",\"ch4\",\"ch5\",\"ch6\",\"ch7\",\"chSanctuary\",\"ch8\"]}");
            var p = GameProgress.Current;
            Assert.IsFalse(p.GameCompleted);
            Assert.IsTrue(p.IsLevelUnlocked(Tide));
            Assert.IsNull(p.Record(Tide));
            Assert.AreEqual(Garden, LevelFlow.ContinueTarget);
            p.MarkReached(Tide);
            Assert.IsFalse(p.IsCompleted(Tide));
            p.MarkCompleted(Tide, 615, 38);
            p.MarkChapterCompleted("ch9");
            GameProgress.Reload();
            Assert.IsTrue(GameProgress.Current.GameCompleted);
            Assert.AreEqual(Tide, LevelFlow.ContinueTarget);
        }

        [Test] public void GardenRemainsTheGate()
        {
            var p = GameProgress.Current;
            Assert.IsFalse(p.IsLevelUnlocked(Tide));
            p.MarkChapterCompleted("chSanctuary");
            Assert.IsFalse(p.IsLevelUnlocked(Tide));
            p.MarkChapterCompleted("ch8");
            Assert.IsTrue(p.IsLevelUnlocked(Tide));
            Assert.IsFalse(p.IsChapterCompleted("ch9"));
            Assert.IsFalse(p.GameCompleted);
        }

        [Test] public void FinalDoorHasOnePairOfMovingKnockers()
        {
            var scene = UnityEditor.SceneManagement.EditorSceneManager.OpenPreviewScene(TideCampaign.ScenePath);
            try
            {
                var panels = scene.GetRootGameObjects()
                    .SelectMany(root => root.GetComponentsInChildren<UnityEngine.MeshRenderer>(true))
                    .Where(r => r.name == "Battente").ToArray();
                Assert.AreEqual(2, panels.Length);
                foreach (var old in panels)
                {
                    Assert.IsFalse(old.enabled, "Legacy knocker still visible under the bronze ring");
                    var hinge = old.transform;
                    var trim = hinge.Find("Seabed | LeafTrim");
                    Assert.IsTrue(trim && trim.GetComponent<UnityEngine.MeshRenderer>().enabled);
                    var back = hinge.Find("Noon | Cerniera");
                    Assert.IsTrue(back && back.GetComponent<UnityEngine.MeshRenderer>().enabled);
                    Assert.AreEqual(UnityEngine.Vector3.zero, back.localPosition);
                    Assert.AreEqual(UnityEngine.Quaternion.identity, back.localRotation);
                    Assert.IsNull(back.GetComponentInChildren<UnityEngine.Collider>());
                }
            }
            finally { UnityEditor.SceneManagement.EditorSceneManager.ClosePreviewScene(scene); }
        }

        [Test] public void GeneratorAndAutoplayKeepTheAuthoredSceneOnce()
        {
            var order = LevelSceneGenerator.BuildOrder(LevelSceneGenerator.ExpectedScenePaths());
            Assert.AreEqual(1, order.Count(p => p == TideCampaign.ScenePath));
            Assert.AreEqual(Garden, Path.GetFileNameWithoutExtension(order[order.IndexOf(TideCampaign.ScenePath)-1]));
            foreach (var runAll in new[]{false,true})
            {
                var plan = AutoplaySession.BuildPlan(runAll);
                Assert.AreEqual(1, plan.Count(id => id == Tide));
                Assert.AreEqual(Garden, plan[plan.IndexOf(Tide)-1]);
                Assert.AreEqual("Prototype_01", plan[plan.IndexOf(Tide)+1]);
            }
        }
    }
}
