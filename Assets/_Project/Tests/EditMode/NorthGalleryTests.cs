using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests
{
    public class NorthGalleryTests
    {
        [TestCase(ParadoxCampaignScene.Path)]
        [TestCase("Assets/_Project/Scenes/Sandbox_ParadoxSanctuary_V103.unity")]
        public void NorthGallery_KeepsRouteAndLampDatum(string file)
        {
            var scene = EditorSceneManager.OpenPreviewScene(file);
            try
            {
                var roots = scene.GetRootGameObjects();
                var root = roots.Single(o => o.name == "Paradox Sanctuary V10.3").transform;
                var lamp = roots.Single(o => o.name == "North arcade double lamp").transform;
                Assert.AreEqual(new Vector3(-34.3f,10.5f,-33.12f),lamp.position);
                var box = lamp.GetComponent<BoxCollider>();
                Assert.AreEqual(new Vector3(.36f,2.75f,.36f),box.size);
                Assert.AreEqual(1.375f,box.center.y);
                Assert.AreEqual(1,lamp.childCount);
                var head = lamp.Find("NorthLamp");
                var mesh = head.GetComponent<MeshFilter>().sharedMesh;
                var uv = mesh.uv;
                var panes = mesh.vertices.Where((_,i) => Mathf.FloorToInt(uv[i].x/4)==6)
                    .Select(head.TransformPoint).ToArray();
                foreach (int side in new[] { -1, 1 })
                {
                    var group = panes.Where(p => side*(p.z-lamp.position.z)>0).ToArray();
                    Assert.IsNotEmpty(group);
                    Assert.That((group.Min(p=>p.z)+group.Max(p=>p.z))*.5f,
                        Is.EqualTo(-33.12f+side*.54f).Within(.001f));
                    Assert.That(group.Min(p=>p.y), Is.EqualTo(13.575f+(side>0?.37f:0)).Within(.001f));
                }
                foreach (var part in new[] {head,root.Find("NorthBridge"),root.Find("NorthDoor")})
                {
                    var r = part.GetComponent<MeshRenderer>();
                    Assert.IsTrue(r.enabled);
                    Assert.AreEqual("NullSpace/Sanctuary/NorthGallery",r.sharedMaterial.shader.name);
                    Assert.IsFalse(ShaderUtil.ShaderHasError(r.sharedMaterial.shader));
                    Assert.IsEmpty(part.GetComponentsInChildren<Collider>());
                }
                int Triangles(Mesh m) => m.triangles.Length / 3;
                const string tower = "SM_PS_Tower_Landings_And_Stairs";
                const string bridge = "SM_PS_North_High_Arcade";
                var deck = root.Find("ParadoxV103/"+bridge).GetComponent<MeshFilter>();
                Assert.AreEqual(235*44,Triangles(PrefabUtility.GetCorrespondingObjectFromSource(deck).sharedMesh)
                    - Triangles(deck.sharedMesh));
                var bed = root.Find("ParadoxV103/"+tower).GetComponent<MeshFilter>().sharedMesh;
                var source = AssetDatabase.LoadAssetAtPath<Mesh>(
                    "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/InteriorLighting/"+tower+"_Lightmap.asset");
                // First 28 stones plus the remaining stair, landings, roof and parapets.
                Assert.AreEqual((28+18+38+97+24)*44,Triangles(source)-Triangles(bed));
                CollectionAssert.AreEqual(source.uv2,bed.uv2);
                foreach (string name in new[] {tower,bridge})
                {
                    var collision = root.Find("ParadoxV103_Collision/"+name).GetComponent<MeshCollider>();
                    StringAssert.EndsWith("ParadoxV103_Collision.fbx",AssetDatabase.GetAssetPath(collision.sharedMesh));
                }
                var door = root.Find("NorthDoor");
                var points = door.GetComponent<MeshFilter>().sharedMesh.vertices.Select(door.TransformPoint).ToArray();
                for (int i=1; i<=18; i++)
                {
                    var top = points.Where(p => Mathf.Abs(p.y-(10.5f+i/6f))<.0001f &&
                        p.x>=-10.871f && p.x<=-7.099f && p.z < -33.5f).ToArray();
                    Assert.IsNotEmpty(top);
                    Assert.That(top.Min(p=>p.x), Is.EqualTo(-10.87f).Within(.018f));
                    Assert.That(top.Max(p=>p.x), Is.EqualTo(-7.10f).Within(.018f));
                }
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
        }
    }
}
