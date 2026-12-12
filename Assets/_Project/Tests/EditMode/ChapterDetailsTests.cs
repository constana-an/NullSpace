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
        [TestCase("Level_C1M_02_ShedHall", "Opening Enamel", 2)]
        [TestCase("Level_C1M_02_ShedHall", "Opening Air", 2)]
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
                if (level == "Level_C1M_02_ShedHall")
                {
                    var exterior = sheets.Single(r => r.transform.parent.name == "Room_Y");
                    var mesh = exterior.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, mesh.subMeshCount);
                    if (label == "Opening Enamel")
                    {
                        // The door film is 2.2 m square. Floor inlays may reach it,
                        // but upright ornaments must leave the viewing path open.
                        foreach (var v in mesh.vertices)
                            if (Mathf.Abs(v.z) > 1.6f && v.y > .05f && v.y < 2.2f)
                                Assert.GreaterOrEqual(Mathf.Abs(v.x), 1.1f, "portal clearance");
                    }
                }
                if (level == "Level_C3_F2_LightCut")
                {
                    var cut = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
                        .Where(f => f.name.StartsWith("CutPanel_") && f.name.EndsWith("_Sheet")).ToArray();
                    Assert.IsNotEmpty(cut);
                    foreach (var f in cut)
                    {
                        Assert.That(f.sharedMesh.bounds.size.z, Is.InRange(.015f, .025f), "shallow paper return");
                        Assert.IsNull(f.GetComponent<Collider>());
                    }
                }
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
