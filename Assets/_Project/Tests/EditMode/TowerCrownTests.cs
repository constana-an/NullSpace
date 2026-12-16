using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests
{
    public class TowerCrownTests
    {
        [TestCase(ParadoxCampaignScene.Path)]
        [TestCase("Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity")]
        public void TowerCrown_KeepsReturnFlightAndSightlines(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var root = scene.GetRootGameObjects().Single(o => o.name == "Paradox Sanctuary V10.3").transform;
                Vector3[] Points(string name)
                {
                    var node = root.Find(name);
                    Assert.IsTrue(node && node.gameObject.activeSelf);
                    Assert.IsEmpty(node.GetComponentsInChildren<Collider>());
                    var renderer = node.GetComponent<MeshRenderer>();
                    Assert.IsTrue(renderer.enabled);
                    Assert.AreEqual("NullSpace/Sanctuary/NorthGallery",renderer.sharedMaterial.shader.name);
                    return node.GetComponent<MeshFilter>().sharedMesh.vertices.Select(node.TransformPoint).ToArray();
                }
                var points = Points("TowerFlight");
                for (int i=1; i<=18; i++)
                {
                    float z = -39.47f + (i-.5f)*6.49f/18;
                    var top = points.Where(p => Mathf.Abs(p.y-(13.5f+i/6f))<.0001f &&
                        Mathf.Abs(p.z-z)<.18f && p.x>=.779f && p.x<=4.201f).ToArray();
                    Assert.That(top.Length,Is.GreaterThan(20));
                    Assert.That(top.Min(p=>p.x), Is.EqualTo(.78f).Within(.018f));
                    Assert.That(top.Max(p=>p.x), Is.EqualTo(4.20f).Within(.018f));
                }
                var crown = Points("TowerCrown");
                Assert.IsTrue(crown.Any(p=>p.y>23f));
                // Clear eye-level openings towards the north arcade and the sun.
                Assert.IsFalse(crown.Any(p=>p.x < -10.9f && p.z < -29.6f && p.z > -32.45f &&
                    p.y > 17.55f && p.y < 18.85f));
                var exit = Points("TowerSunset");
                Assert.IsTrue(exit.Any(p=>p.z < -47f));
                Assert.IsFalse(exit.Any(p=>p.z < -46.6f && p.x > -10.46f && p.x < -8.74f &&
                    p.y > 16.53f && p.y < 18.82f));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
