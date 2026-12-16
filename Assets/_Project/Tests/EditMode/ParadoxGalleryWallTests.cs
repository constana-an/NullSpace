using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public sealed class ParadoxGalleryWallTests
    {
        const string Folder = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev";
        const string Gallery = "SM_PS_V2_Tower_Machinery_Gallery_And_Soffits";

        static (int,int,int)[] Triangles(Mesh mesh)
        {
            var flat = mesh.triangles;
            return Enumerable.Range(0,flat.Length/3).Select(i => (flat[3*i],flat[3*i+1],flat[3*i+2]))
                .OrderBy(t=>t).ToArray();
        }

        [Test]
        public void GalleryFinish_KeepsTopologyUvsAndCollision()
        {
            var before = AssetDatabase.LoadAssetAtPath<Mesh>($"{Folder}/InteriorLighting/{Gallery}_Lightmap.asset");
            var finish = AssetDatabase.LoadAssetAtPath<Mesh>($"{Folder}/TowerGallery.gallerywall");
            Assert.IsNotNull(before);
            Assert.IsNotNull(finish);
            CollectionAssert.AreEqual(before.vertices,finish.vertices);
            CollectionAssert.AreEqual(before.normals,finish.normals);
            CollectionAssert.AreEqual(before.tangents,finish.tangents);
            CollectionAssert.AreEqual(before.uv,finish.uv);
            CollectionAssert.AreEqual(before.uv2,finish.uv2);
            CollectionAssert.AreEqual(Triangles(before),Triangles(finish));
            Assert.AreEqual(before.bounds,finish.bounds);
            bool reused = finish.subMeshCount == before.subMeshCount;
            if (!reused)
            {
                Assert.AreEqual(before.subMeshCount+1,finish.subMeshCount);
                Assert.AreEqual(836*3,(int)finish.GetIndexCount(before.subMeshCount));
            }
            Assert.AreEqual(-484*3,(int)finish.GetIndexCount(2)-(int)before.GetIndexCount(2));
            Assert.AreEqual(-176*3,(int)finish.GetIndexCount(9)-(int)before.GetIndexCount(9));
            Assert.AreEqual((reused?660:-176)*3,(int)finish.GetIndexCount(1)-(int)before.GetIndexCount(1));
            foreach (var scenePath in new[] {ParadoxCampaignScene.Path,"Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity"})
            {
                var scene = EditorSceneManager.OpenPreviewScene(scenePath);
                try
                {
                    var root = scene.GetRootGameObjects().Single(r=>r.name=="Paradox Sanctuary V10.3").transform;
                    var wall = root.Find("ParadoxV103/"+Gallery);
                    var assigned = wall.GetComponent<MeshFilter>().sharedMesh;
                    Assert.True(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(finish,out string finishGuid,out long finishId),
                        "The finish must be a persistent mesh asset.");
                    Assert.True(AssetDatabase.TryGetGUIDAndLocalFileIdentifier(assigned,out string assignedGuid,out long assignedId),scenePath);
                    // Preview scene loading can give an imported subasset a different managed wrapper.
                    Assert.AreEqual((finishGuid,finishId),(assignedGuid,assignedId),scenePath);
                    var mats = wall.GetComponent<MeshRenderer>().sharedMaterials;
                    Assert.AreEqual(finish.subMeshCount,mats.Length);
                    Assert.AreEqual("M_PS_LimestoneGrey",mats[1].name);
                    Assert.AreEqual("M_PS_BlueBasaltDoorway",mats[2].name);
                    Assert.AreEqual("M_PS_LimestoneCool",mats[9].name);
                    if (!reused) Assert.AreEqual("TowerGallery_Quiet",mats[mats.Length-1].name);
                    Assert.False(root.GetComponentsInChildren<MeshCollider>(true).Any(c=>
                        AssetDatabase.TryGetGUIDAndLocalFileIdentifier(c.sharedMesh,out string guid,out long id)&&
                        (guid,id)==(finishGuid,finishId)),scenePath);
                }
                finally { EditorSceneManager.ClosePreviewScene(scene); }
            }
        }
    }
}
