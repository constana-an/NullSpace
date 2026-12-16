using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace NullSpace.Tests
{
    public class CisternDetailTests
    {
        [TestCase(ParadoxCampaignScene.Path)]
        [TestCase("Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity")]
        public void Waterway_SeatsProjectingPierAndPreservesWalkingSurfaces(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var root = scene.GetRootGameObjects().Single(o => o.name == "Paradox Sanctuary V10.3").transform;
                Vector3[] Points(string name)
                {
                    var part = root.Find(name);
                    Assert.IsTrue(part && part.gameObject.activeInHierarchy, name);
                    Assert.IsEmpty(part.GetComponentsInChildren<Collider>(true), name);
                    var renderer = part.GetComponent<MeshRenderer>();
                    Assert.IsTrue(renderer.enabled);
                    Assert.AreEqual("NullSpace/Sanctuary/NorthGallery", renderer.sharedMaterial.shader.name);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(renderer.sharedMaterial.shader));
                    return part.GetComponent<MeshFilter>().sharedMesh.vertices.Select(part.TransformPoint).ToArray();
                }

                var service = Points("ServiceFlights");
                for (int flight = 0; flight < 3; flight++)
                {
                    float x = new[] { -53.75f, -56.075f, -58.455f }[flight];
                    float start = flight == 1 ? 2.966f : flight == 0 ? 9.344f : 9.354f;
                    float run = flight == 1 ? 6.4f : flight == 0 ? -6.4f : -6.9f;
                    for (int i = 0; i < 23; i++)
                    {
                        float y = -4.5f + 4 * flight + 4 * (i + 1) / 23f;
                        float z = start + run * i / 23f;
                        Assert.IsTrue(service.Any(p => Mathf.Abs(p.x - x) < .82f &&
                            Mathf.Abs(p.z - z) < .04f && Mathf.Abs(p.y - y) < .001f),
                            $"Service flight {flight + 1}, nosing {i + 1}");
                    }
                }
                var approach = Points("StreetArrival");
                for (int step = 1; step <= 9; step++)
                    Assert.IsTrue(approach.Any(p => Mathf.Abs(p.y - step / 6f) < .001f && p.x > 1 && p.x < 5));
                var soffit = Points("TowerUndercroft");
                Assert.Greater(soffit.Where(p => p.x < -7).Min(p => p.y), 13.5f + 2.1f);
                Assert.Greater(soffit.Min(p => p.y), 10.5f + 2.1f);
                Assert.IsNotEmpty(Points("PassageLanterns"));
                var pier = Points("CourtBearing").Where(p => p.z > 5f && p.x < -16.32f).ToArray();
                Assert.That(pier.Min(p => p.y), Is.LessThanOrEqualTo(1.055f));
                Assert.That(pier.Max(p => p.y), Is.GreaterThanOrEqualTo(1.47f));
                var canal = Points("UpperCanal");
                Assert.IsFalse(canal.Any(p => p.z < -6.6f && p.z > -9.91f && p.y > 7.5f));
                Assert.IsFalse(canal.Any(p => p.x < -74 && p.x > -77.2f &&
                    p.z < -10.51f && p.z > -13.1f && p.y > 7.5f), "Aqueduct crossing");
                var slit = root.Find("Sanctuary lights/Nave_Slit_Rim").position;
                Assert.That(slit.z, Is.InRange(-24.94f, -24.31f));
                Assert.That(slit.y, Is.LessThan(19.0f));
                var nave = Points("NaveReturn");
                for (int step = 1; step <= 18; step++)
                {
                    float h = 7.5f + step / 6f;
                    Assert.IsTrue(nave.Any(p => Mathf.Abs(p.y - h) < .006f &&
                        p.z < -27.9f && p.z > -33.16f && p.x < -79f && p.x > -83.4f), "Step " + step);
                }
                Assert.That(Points("TowerInlay").Min(p => p.y), Is.GreaterThan(15.6f));
                var bend = root.Find("Walk details/Inspection cast feed bend");
                var mesh = bend.GetComponent<MeshFilter>().sharedMesh;
                Assert.AreSame(mesh, bend.GetComponent<MeshCollider>().sharedMesh);
                Assert.That(mesh.normals.Select(n => Vector3Int.RoundToInt(n * 1000)).Distinct().Count(),
                    Is.GreaterThan(250), "Smooth radial normals");
                Assert.IsFalse(ShaderUtil.ShaderHasError(Resources.Load<Shader>("Sanctuary/TerraceStone")));
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }


        [TestCase(ParadoxCampaignScene.Path)]
        [TestCase("Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity")]
        public void InspectionAndCistern_PreserveDoorwayWaterAndLightmaps(string path)
        {
            var scene = EditorSceneManager.OpenPreviewScene(path);
            try
            {
                var root = scene.GetRootGameObjects().Single(o => o.name == "Paradox Sanctuary V10.3").transform;
                Vector3[] Points(string name)
                {
                    var node = root.Find(name);
                    Assert.IsTrue(node && node.gameObject.activeSelf, name);
                    Assert.IsEmpty(node.GetComponentsInChildren<Collider>(true), name);
                    var renderer = node.GetComponent<MeshRenderer>();
                    Assert.IsTrue(renderer.enabled, name);
                    var shader = renderer.sharedMaterial.shader;
                    Assert.AreEqual("NullSpace/Sanctuary/CisternDetail", shader.name);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(shader));
                    return node.GetComponent<MeshFilter>().sharedMesh.vertices.Select(node.TransformPoint).ToArray();
                }

                var deck = Points("InspectionWorks");
                Assert.IsFalse(deck.Any(p => p.x < -28.5f && Mathf.Abs(p.z - 3.43f) < .7f &&
                    p.y < -2.64f && p.y > -4.46f), "Side doorway");
                Assert.IsFalse(deck.Any(p => p.z < -3 && p.x > -19f), "Keep north court clear");
                var lid = deck.Where(p => Mathf.Abs(p.x + 23.822f) < .89f && Mathf.Abs(p.z - 1.157f) < .89f);
                Assert.That(lid.Max(p => p.y), Is.InRange(-4.49f, -4.46f));
                // The collar bore must meet the sleeve on the 93–103 mm tapered post.
                foreach (var height in new[] { -4.212f, -3.881f, -3.825f, -3.423f })
                {
                    var bore = deck.Where(p => Mathf.Abs(p.y - height) < .045f)
                        .Select(p => Vector2.Distance(new Vector2(p.x, p.z), new Vector2(-25.93f, -2.35f)));
                    Assert.That(bore.Min(), Is.LessThan(.15f), "Unseated valve ring at " + height);
                }
                var film = root.Find("CisternGlaze");
                Assert.IsNotNull(film);
                Assert.IsEmpty(film.GetComponentsInChildren<Collider>(true));
                var glazing = film.GetComponent<MeshRenderer>();
                Assert.AreEqual(ShadowCastingMode.Off, glazing.shadowCastingMode);
                Assert.IsFalse(ShaderUtil.ShaderHasError(glazing.sharedMaterial.shader));
                Assert.That(glazing.bounds.max.y, Is.EqualTo(-4.4972f).Within(.001f));
                var rim = Points("CisternRim");
                var footing = rim.Where(p => p.z < -1.1f && p.y < -4.65f).ToArray();
                Assert.That(footing.Min(p => p.x), Is.LessThan(-52.45f));
                Assert.That(footing.Max(p => p.x), Is.GreaterThan(-29.5f));
                Assert.That(rim.Min(p => p.y), Is.LessThan(-5.09f));
                Assert.IsTrue(rim.Any(p => p.y > -4.34f && p.z > 6.42f && p.x < -47f));
                var arcade = Points("CisternArcade");
                foreach (float x in new[] { 31.76f, 35.85f, 39.94f, 44.03f, 48.12f, 52.18f })
                    Assert.IsTrue(arcade.Any(p => Mathf.Abs(p.x + x) < .2f &&
                        Mathf.Abs(p.z - 10.335f) < .2f && p.y > -.9f));
                var intake = Points("CisternIntake");
                var nozzle = intake.Where(p => Mathf.Abs(p.x + 45f) < .23f &&
                    Mathf.Abs(p.z - 1.55f) < .23f && p.y < -1.89f);
                Assert.That(nozzle.Min(p => Vector2.Distance(new Vector2(p.x, p.z),
                    new Vector2(-45f, 1.55f))), Is.GreaterThan(.042f), "Water jet clearance");

                var art = root.Find("ParadoxV103");
                Assert.IsTrue(art.Find("SM_PS_Cistern_Water").GetComponent<MeshRenderer>().enabled);
                foreach (string name in new[] { "SM_PS_Cistern_Gallery_And_Central_Bay", "SM_PS_Cistern_Roof_Slabs",
                    "SM_PS_V2_Cistern_Vaults_And_Carved_Stones", "SM_PS_V6_Cistern_Intake_Reveal_And_Watermarks" })
                {
                    var filter = art.GetComponentsInChildren<MeshFilter>(true).Single(m => m.name == name);
                    Assert.IsTrue(filter.sharedMesh.HasVertexAttribute(VertexAttribute.TexCoord1), name);
                    Assert.IsTrue(AssetDatabase.GetAssetPath(filter.sharedMesh).EndsWith(".asset"), name);
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
