using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>V26: the adopted V20 study7 terraces load from Resources as collider-free cells.</summary>
    public class SanctuaryTerracesTests
    {
        [Test]
        public void LowerServiceStair_ProtectsTheDoorViewAndRestoresTheTower()
        {
            var scene = EditorSceneManager.OpenPreviewScene(ParadoxCampaignScene.Path);
            var sky = RenderSettings.skybox;
            try
            {
                var root = scene.GetRootGameObjects().Single(o => o.name == "Paradox Sanctuary V10.3");
                var pool = root.transform.Find("ParadoxV103/SM_PS_Cistern_Water").GetComponent<PlanarMirror>();
                var tower = root.transform.Find("TowerCrown").GetComponent<MeshRenderer>();
                var bridge = root.transform.Find("NorthBridge").GetComponent<MeshRenderer>();
                var stairs = root.transform.Find("ServiceFlights").GetComponent<MeshRenderer>();
                var eye = new GameObject("Service stair test");
                SceneManager.MoveGameObjectToScene(eye, scene);
                var camera = eye.AddComponent<Camera>();
                var terraces = SanctuaryTerraces.Install(scene);
                Assert.IsNotNull(pool.Gate);
                Assert.IsTrue(tower.enabled);
                bridge.forceRenderingOff = true;
                eye.transform.position = new Vector3(-53.88f, -2.84f, 9.69f);
                terraces.UpdateServiceVisibility(camera);
                Assert.IsTrue(pool.Gate(camera), "Water is visible through the entrance");
                Assert.IsTrue(tower.forceRenderingOff);
                Assert.IsFalse(stairs.forceRenderingOff);
                eye.transform.position = new Vector3(-53.88f, -.84f, 6.21f);
                Assert.IsFalse(pool.Gate(camera), "Solid wall on the first flight");
                eye.transform.position = new Vector3(-38.14f, -2.84f, 7.61f);
                terraces.UpdateServiceVisibility(camera);
                Assert.IsTrue(pool.Gate(camera));
                Assert.IsFalse(tower.forceRenderingOff);
                Assert.IsTrue(bridge.forceRenderingOff, "Another owner's culling must survive");
                eye.transform.position = new Vector3(-53.88f, 1.15f, 2.95f);
                terraces.UpdateServiceVisibility(camera);
                Assert.IsFalse(pool.Gate(camera));
                Assert.IsTrue(tower.forceRenderingOff);
                eye.transform.position = new Vector3(-58.42f, 9.15f, 2.46f);
                terraces.UpdateServiceVisibility(camera);
                Assert.IsFalse(tower.forceRenderingOff, "Restore before reaching the canal");
            }
            finally
            {
                RenderSettings.skybox = sky;
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }

        [Test]
        public void DrainageWall_StaysBehindTheCisternGallery()
        {
            var data = Resources.Load<TextAsset>("Sanctuary/Terraces").bytes;
            int count = System.BitConverter.ToInt32(data, 4);
            int samples = 0;
            for (int i = 0, start = 44 + 512 * 512; i < count; i++, start += 24)
            {
                float x = System.BitConverter.ToSingle(data, start);
                float y = System.BitConverter.ToSingle(data, start + 4);
                float z = System.BitConverter.ToSingle(data, start + 8);
                if (x < -52.5f || x > -29.5f || y < -4.5f || y > 0 || z < 6.7f || z > 14.25f)
                    continue;
                Assert.GreaterOrEqual(z, 13.84f, "Drainage wall crossing the gallery at " + new Vector3(x, y, z));
                samples++;
            }
            Assert.Greater(samples, 0, "Missing drainage wall");
        }

        [Test]
        public void WesternCliff_StaysOutsideTheSidewaysVault()
        {
            var data = Resources.Load<TextAsset>("Sanctuary/Terraces").bytes;
            // V202014 header, 512 square weather field, then 24-byte vertices.
            int count = System.BitConverter.ToInt32(data, 4);
            int samples = 0;
            for (int i = 0, start = 44 + 512 * 512; i < count; i++, start += 24)
            {
                if (data[start + 15] != 14) continue;
                float x = System.BitConverter.ToSingle(data, start);
                float y = System.BitConverter.ToSingle(data, start + 4);
                float z = System.BitConverter.ToSingle(data, start + 8);
                if (x >= -77 || x <= -110 || z <= -38 || z >= -19.38f || y <= 6.9f || y >= 22.5f)
                    continue;
                // Vault centre at 75.61 m west, outer radius just under 18 m.
                Assert.Less(x, -93.75f, "Cliff crossing the nave at " + new Vector3(x, y, z));
                samples++;
            }
            Assert.Greater(samples, 1000, "Missing nearby cliff face");
        }

        [Test]
        public void Terraces_LoadAsColliderFreeCellsWithTheirSky()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var skybox = RenderSettings.skybox;
            try
            {
                var terraces = SanctuaryTerraces.Install(scene);
                // canyon.py --terraces 5 --ridge --escarpment --district: 231,144 triangles in quads.
                Assert.AreEqual(231144 * 2, terraces.VertexCount);
                Assert.AreEqual(0, terraces.ColliderCount, "decoration only: no colliders");
                Assert.AreEqual(2, terraces.GetComponentsInChildren<Light>().Length, "two stair lights");
                var renderer = terraces.GetComponent<MeshRenderer>();
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode);
                Assert.GreaterOrEqual(renderer.localBounds.size.x, 250f);
                Assert.AreEqual("NullSpace/Sanctuary/TerraceStone", renderer.sharedMaterial.shader.name);
                var cells = terraces.GetComponentsInChildren<MeshRenderer>();
                Assert.AreEqual(26, cells.Length);
                int total = 0;
                foreach (var cell in cells)
                {
                    Assert.AreSame(renderer.sharedMaterial, cell.sharedMaterial);
                    Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, cell.shadowCastingMode);
                    var mesh = cell.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(mesh.bounds, cell.localBounds);
                    Assert.Greater(mesh.bounds.size.sqrMagnitude, 1f);
                    total += mesh.vertexCount;
                }
                Assert.AreEqual(terraces.VertexCount, total);
                Assert.AreEqual(768, renderer.sharedMaterial.GetTexture("_Bank").width);
                Assert.AreEqual("NullSpace/Sanctuary/TerraceSky", terraces.Sky.shader.name);
            }
            finally
            {
                RenderSettings.skybox = skybox;
                EditorSceneManager.ClosePreviewScene(scene);
            }
        }
    }
}
