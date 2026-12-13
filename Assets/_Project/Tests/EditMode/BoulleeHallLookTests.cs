using System.Linq;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using NullSpace.EditorTools;

namespace NullSpace.Tests.EditMode
{
    /// <summary>c5-look3: H1's coffer depth runs over every row, deepest at the open dome, plain at the springing.</summary>
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class BoulleeHallLookTests
    {
        [Test]
        public void SouthApproach_OnlyOnTheNightShell_FollowsTheSolidBridge()
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{BoulleeHallLook.LevelId}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(go => go.GetComponentsInChildren<MeshRenderer>(true)).ToArray();
                var stone = all.Where(r => r.sharedMaterial && r.sharedMaterial.HasProperty("_SouthWalk"));
                var lit = stone.Where(r => r.sharedMaterial.GetVector("_SouthWalk").x > 0).ToArray();
                Assert.AreEqual(1, lit.Length);
                Assert.AreEqual("BoulleeShell@Night", lit[0].name);
                var hall = lit[0].transform.parent.parent;
                Assert.AreEqual(BoulleeHallLook.HallId, hall.name);
                var bridge = hall.Find("Collision/Fixture_H1_BridgeS").GetComponent<BoxCollider>();
                Vector4 limits = lit[0].sharedMaterial.GetVector("_SouthWalk");
                Assert.AreEqual(bridge.bounds.extents.x, limits.x, .001f);
                Assert.AreEqual(bridge.bounds.max.z, limits.y, .001f);
                Assert.AreEqual(bridge.bounds.max.y, limits.w, .001f);
                var brass = hall.Find("Monument Enamel").GetComponent<MeshRenderer>();
                Assert.Greater(brass.sharedMaterial.GetFloat("_MeridianNightGain"), 0f);
                Assert.IsNull(brass.GetComponent<Collider>());
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, removeScene: true); }
        }

        [Test]
        public void CofferDepth_DeepestAtTheOpening_FadingOutward()
        {
            Assert.That(BoulleeHallLook.CofferRings, Is.EquivalentTo(new[] { 0, 1, 2, 3, 4, 5, 6, 7, 8 }));
            Assert.That(BoulleeHallLook.CofferAmount(0), Is.EqualTo(0f).Within(1e-6f), "the springing row stays the plain stone");
            for (int i = BoulleeHallLook.CofferDeepestRow; i <= 8; i++)
                Assert.That(BoulleeHallLook.CofferAmount(i), Is.EqualTo(1f).Within(1e-6f), $"row {i}");
            for (int i = 1; i <= BoulleeHallLook.CofferDeepestRow; i++)
            {
                float step = BoulleeHallLook.CofferAmount(i) - BoulleeHallLook.CofferAmount(i - 1);
                Assert.That(step, Is.GreaterThan(0f), $"row {i} deeper than row {i - 1}");
                Assert.That(step, Is.LessThan(0.3f), $"row {i}: no single dark band (step {step:F2})");
            }
        }
    }
}
