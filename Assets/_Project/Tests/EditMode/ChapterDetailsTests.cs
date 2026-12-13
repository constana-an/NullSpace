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
                if (level == "Level_C3_T3_TwoTickets")
                {
                    foreach (var sheet in sheets)
                    {
                        Mesh mesh = sheet.GetComponent<MeshFilter>().sharedMesh;
                        Assert.AreEqual(1, mesh.subMeshCount);
                        Vector3 size = mesh.bounds.size;
                        Assert.That(Mathf.Min(size.x, size.z), Is.InRange(.10f, .13f), "raised ticket corners");
                    }
                }
                if (level == "Level_C3_F2_LightCut")
                {
                    var returns = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
                        .Where(f => f.name.StartsWith("CutEdge_") && f.name.EndsWith("_Return")).ToArray();
                    Assert.AreEqual(4, returns.Length, "two upright cuts, both sides");
                    foreach (var lip in returns)
                    {
                        Assert.IsFalse(lip.GetComponent<MeshRenderer>().enabled);
                        Assert.IsNull(lip.GetComponent<Collider>());
                        string id = lip.name.Substring("CutEdge_".Length, lip.name.Length - "CutEdge__Return".Length);
                        Transform socket = lip.transform.parent.parent.Find("DoorSockets/" + id);
                        Assert.IsTrue(lip.sharedMesh.vertices.All(v => Mathf.Abs(v.z - socket.localPosition.z) >= 1.099f || v.y >= 2.199f),
                            "stock must stay outside the East/West doorway");
                    }
                    var cut = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<MeshFilter>(true))
                        .Where(f => f.name.StartsWith("CutPanel_") && f.name.EndsWith("_Sheet")).ToArray();
                    Assert.IsNotEmpty(cut);
                    foreach (var f in cut)
                    {
                        Assert.That(f.sharedMesh.bounds.size.z, Is.InRange(.015f, .025f), "shallow paper return");
                        Assert.IsNull(f.GetComponent<Collider>());
                    }
                }
                if (level == "Level_C1M_02_ShedHall" && label == "Opening Air")
                {
                    var hall = sheets.Single(r => r.transform.parent.name == "Room_HALL");
                    var mesh = hall.GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, mesh.subMeshCount);
                    foreach (float z in new[] { -10f, -2f })
                    {
                        var ends = mesh.vertices.Where(v => Mathf.Abs(v.x - 8.57f) < .001f &&
                            Mathf.Abs(v.z - z) < 2f && v.y < .03f);
                        Assert.GreaterOrEqual(ends.Count(), 6, "three light panes at the pier");
                        Assert.IsFalse(mesh.vertices.Any(v => v.x > 2.8f && v.x < 7.42f &&
                            Mathf.Abs(v.z - z - (v.x - 8f) * (z == -10f ? .75f : 1.25f) / 3.86f) < .6f && v.y < .03f),
                            "centre light must not reappear behind the pier");
                    }
                }
                if (level == "Level_C4_School" && label == "SchoolStudy Air")
                {
                    var light = sheets.Single().GetComponent<MeshFilter>().sharedMesh;
                    Assert.AreEqual(1, light.subMeshCount);
                    for (int row = 0; row < 3; ++row)
                    {
                        float x = .37f - .85f * row, top = .45f * (row + 1) + .775f;
                        var panes = light.vertices.Where(v => v.y > top && v.y < top + .003f &&
                            v.x > x - .52f && v.x < x - .06f).ToArray();
                        Assert.AreEqual(8, panes.Length, "two panes on the writing surface");
                        Assert.IsTrue(panes.All(v => v.z > 2.25f && v.z < 3.75f), "desk edges");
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
