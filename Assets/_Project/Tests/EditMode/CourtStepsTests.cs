using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests
{
    public class CourtStepsTests
    {
        [TestCase(ParadoxCampaignScene.Path)]
        [TestCase("Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity")]
        public void StairAndVaults_ReplaceSurveyedStones_KeepTheOriginalCollision(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var root = scene.GetRootGameObjects().Single(g => g.name == "Paradox Sanctuary V10.3").transform;
                var floor = root.Find("ParadoxV103/" + CourtBedImporter.Floor).GetComponent<MeshFilter>();
                var source = PrefabUtility.GetCorrespondingObjectFromSource(floor).sharedMesh;
                var visual = floor.sharedMesh;
                Assert.AreEqual(source.subMeshCount, visual.subMeshCount);
                long Count(Mesh mesh) => Enumerable.Range(0, mesh.subMeshCount).Sum(i => (long)mesh.GetIndexCount(i));
                Assert.AreEqual((34 * 12 + 60 * 44) * 3, Count(source) - Count(visual));
                var collision = root.Find("ParadoxV103_Collision/" + CourtBedImporter.Floor).GetComponent<MeshCollider>();
                StringAssert.EndsWith("ParadoxV103_Collision.fbx", AssetDatabase.GetAssetPath(collision.sharedMesh));
                var gallery = root.Find("ParadoxV103/" + CourtBedImporter.Passage).GetComponent<MeshFilter>();
                Assert.AreEqual(24 * 44 * 3, Count(PrefabUtility.GetCorrespondingObjectFromSource(gallery).sharedMesh)
                    - Count(gallery.sharedMesh));
                var galleryCollision = root.Find("ParadoxV103_Collision/" + CourtBedImporter.Passage).GetComponent<MeshCollider>();
                StringAssert.EndsWith("ParadoxV103_Collision.fbx", AssetDatabase.GetAssetPath(galleryCollision.sharedMesh));
                var steps = root.Find("Watercourt stair and vaults");
                Assert.IsEmpty(steps.GetComponentsInChildren<Collider>());
                var renderer = steps.GetComponent<MeshRenderer>();
                Assert.IsTrue(renderer.enabled);
                Assert.IsFalse(ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader));
                foreach (var property in new[] {"_BaseMap", "_BumpMap", "_MetallicGlossMap"})
                    Assert.IsNotNull(renderer.sharedMaterial.GetTexture(property));
                var vertices = steps.GetComponent<MeshFilter>().sharedMesh.vertices.Select(steps.TransformPoint).ToArray();
                Assert.That(vertices.Max(v => v.y), Is.GreaterThan(6.8f), "upper portal");
                foreach (float x in new[] { -18.93f, -22.05f, -25.19f, -28.35f })
                    Assert.IsTrue(vertices.Any(v => Mathf.Abs(v.x - x) < .25f && v.y > -1.15f),
                        "gallery crown at " + x);
                for (int i = 1; i <= 35; i++)
                {
                    float height = -4.5f + i * 6f / 35;
                    float front = -13.36f + i * 11.32f / 35 + .006f;
                    var top = vertices.Where(v => Mathf.Abs(v.y - height) < .0001f &&
                        v.x >= front && v.x <= front + .324f && v.z >= 6.549f && v.z <= 10.151f).ToArray();
                    Assert.That(top.Length, Is.GreaterThanOrEqualTo(20), "step " + i);
                    Assert.That(top.Min(v => v.z), Is.EqualTo(6.55f).Within(.015f));
                    Assert.That(top.Max(v => v.z), Is.EqualTo(10.15f).Within(.015f));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
