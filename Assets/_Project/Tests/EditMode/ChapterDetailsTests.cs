using System.Linq;
using NullSpace.EditorTools;
using NUnit.Framework;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace NullSpace.Tests.EditMode
{
    [PrebuildSetup(typeof(ExteriorArtTests.GeneratedScenesSetup))]
    public class ChapterDetailsTests
    {
        [TestCase("Level_04_Gravity", "Inlay Enamel", 1)]
        [TestCase("Level_C1M_05_Parcel", "Inlay Enamel", 3)]
        [TestCase("Level_C3_T3_TwoTickets", "Inlay Enamel", 4)]
        [TestCase("Level_C3_F2_LightCut", "Inlay Enamel", 6)]
        [TestCase("Level_C4_School", "SchoolStudy Air", 1)]
        [TestCase("Level_C6_SnowInn", "Inlay Air", 1)]
        [TestCase("MenuBackdrop_ch7", "Inlay Enamel", 1)]
        public void PrintedDetailsFollowTheRoomAndAddNoPhysics(string level, string label, int expected)
        {
            string path = $"{LevelSceneGenerator.ScenesFolder}/{level}.unity";
            Scene scene = SceneManager.GetSceneByPath(path);
            bool opened = !scene.IsValid() || !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var sheets = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshRenderer>(true))
                    .Where(r => r.name == label).ToArray();
                Assert.AreEqual(expected, sheets.Length, level);
                foreach (var sheet in sheets)
                {
                    Assert.IsNotNull(sheet.transform.parent);
                    Assert.IsTrue(sheet.enabled);
                    Assert.IsNotNull(sheet.sharedMaterial);
                    Assert.Greater(sheet.GetComponent<MeshFilter>().sharedMesh.vertexCount, 3);
                    Assert.AreEqual(ShadowCastingMode.Off, sheet.shadowCastingMode);
                    Assert.IsNull(sheet.GetComponent<Collider>());
                    Assert.IsNull(sheet.GetComponent<Light>());
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
