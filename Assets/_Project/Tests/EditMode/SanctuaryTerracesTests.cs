using NullSpace.Rendering;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NullSpace.Tests.EditMode
{
    /// <summary>V26: the adopted V20 study7 terraces load from Resources as one collider-free mesh.</summary>
    public class SanctuaryTerracesTests
    {
        [Test]
        public void Terraces_LoadAsOneColliderFreeMeshWithTheirSky()
        {
            var scene = EditorSceneManager.NewPreviewScene();
            var skybox = RenderSettings.skybox;
            try
            {
                var terraces = SanctuaryTerraces.Install(scene);
                // canyon.py --terraces 5 --ridge: 117,498 triangles in quads.
                Assert.AreEqual(117498 * 2, terraces.VertexCount);
                Assert.AreEqual(0, terraces.ColliderCount, "decoration only: no colliders");
                Assert.AreEqual(2, terraces.GetComponentsInChildren<Light>().Length, "two stair lights");
                var renderer = terraces.GetComponent<MeshRenderer>();
                Assert.AreEqual(UnityEngine.Rendering.ShadowCastingMode.Off, renderer.shadowCastingMode);
                Assert.GreaterOrEqual(renderer.localBounds.size.x, 250f);
                Assert.AreEqual("NullSpace/Sanctuary/TerraceStone", renderer.sharedMaterial.shader.name);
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
