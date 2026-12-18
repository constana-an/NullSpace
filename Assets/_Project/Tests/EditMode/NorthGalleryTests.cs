using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests.EditMode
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
                const string lookdev = "Assets/_Project/Art/ParadoxSanctuary/V10_3/Lookdev/";
                var bed = root.Find("ParadoxV103/"+tower).GetComponent<MeshFilter>();
                var source = AssetDatabase.LoadAssetAtPath<Mesh>(lookdev+"InteriorLighting/"+tower+"_Lightmap.asset");
                var preWindow = file == ParadoxCampaignScene.Path
                    ? AssetDatabase.LoadAllAssetsAtPath(lookdev+"North.arcadebed").OfType<Mesh>().Single(m=>m.name=="Tower bed")
                    : bed.sharedMesh;
                // First 28 stones plus the remaining stair, landings, roof and parapets.
                Assert.AreEqual((28+18+38+97+24)*44,Triangles(source)-Triangles(preWindow));
                CollectionAssert.AreEqual(source.uv2,preWindow.uv2);
                if (file == ParadoxCampaignScene.Path)
                    AssertRoofWindowOnly(preWindow,bed);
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

        static void AssertRoofWindowOnly(Mesh original,MeshFilter filter)
        {
            var opened = filter.sharedMesh;
            Assert.AreEqual(ParadoxCinematicR7.Folder+"/SkySoffitOpen.asset",AssetDatabase.GetAssetPath(opened));
            Assert.AreEqual(original.subMeshCount,opened.subMeshCount);
            Assert.AreEqual(original.bounds,opened.bounds);
            Assert.Greater(opened.vertexCount,original.vertexCount);
            CollectionAssert.AreEqual(original.vertices,opened.vertices.Take(original.vertexCount));
            CollectionAssert.AreEqual(original.uv2,opened.uv2.Take(original.vertexCount));
            Assert.AreEqual(opened.vertexCount,opened.uv2.Length);
            // The render-only skylight is above the walkable floor; its local boundary is
            // the only place original triangles may be removed or split.
            var lo = new Vector3(-13.405f,19.375f,-44.755f);
            var hi = new Vector3(-7.20f,20.30f,-38.82f);
            var window = new Bounds((lo+hi)*.5f,hi-lo+Vector3.one*.002f);
            var vertices = original.vertices.Select(filter.transform.TransformPoint).ToArray();
            int clipped = 0;
            for (int part=0;part<original.subMeshCount;part++)
            {
                var after = opened.GetIndices(part);
                var retained = new HashSet<(int,int,int)>();
                for (int i=0;i<after.Length;i+=3)
                    retained.Add((after[i],after[i+1],after[i+2]));
                var before = original.GetIndices(part);
                for (int i=0;i<before.Length;i+=3)
                {
                    int a=before[i],b=before[i+1],c=before[i+2];
                    if (retained.Contains((a,b,c))) continue;
                    var triangle = new Bounds(vertices[a],Vector3.zero);
                    triangle.Encapsulate(vertices[b]);
                    triangle.Encapsulate(vertices[c]);
                    Assert.True(window.Intersects(triangle),$"Unrelated tower triangle removed in material slot {part}: {i/3}");
                    clipped++;
                }
            }
            Assert.AreEqual(16,clipped);
            Assert.AreEqual(32,(opened.triangles.Length-original.triangles.Length)/3);
        }
    }
}
