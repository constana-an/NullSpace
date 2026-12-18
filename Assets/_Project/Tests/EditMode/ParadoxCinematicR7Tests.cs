using System.Linq;
using NUnit.Framework;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace NullSpace.Tests.EditMode
{
    public sealed class ParadoxCinematicR7Tests
    {
        static bool HitsPanelWithin(MeshFilter panel,Vector3 origin,Vector3 axis,float span)
        {
            var mesh=panel.sharedMesh;
            var verts=mesh.vertices.Select(panel.transform.TransformPoint).ToArray();
            for(int k=0;k<mesh.subMeshCount;k++)
            {
                var tris=mesh.GetIndices(k);
                for(int i=0;i<tris.Length;i+=3)
                {
                    var a=verts[tris[i]];
                    var e=verts[tris[i+1]]-a;
                    var f=verts[tris[i+2]]-a;
                    var cross=Vector3.Cross(axis,f);
                    var det=Vector3.Dot(e,cross);
                    if(Mathf.Abs(det)<1e-6f)continue;
                    var start=origin-a;
                    var u=Vector3.Dot(start,cross)/det;
                    if(u<0f||u>1f)continue;
                    var skew=Vector3.Cross(start,e);
                    var v=Vector3.Dot(axis,skew)/det;
                    if(v<0f||u+v>1f)continue;
                    var depth=Vector3.Dot(f,skew)/det;
                    if(depth>0f&&depth<span)return true;
                }
            }
            return false;
        }

        [Test]
        public void BridgeView_ExteriorFinishDoesNotCoverApprovedOpening()
        {
            var scene=EditorSceneManager.OpenPreviewScene(ParadoxCampaignScene.Path);
            try
            {
                var root=scene.GetRootGameObjects().Single(r=>r.name=="Paradox Sanctuary V10.3");
                var all=root.GetComponentsInChildren<MeshFilter>(true);
                var bridge=new Vector3(-27.2f,12.17f,-34.03f);
                var throughTerrace=(new Vector3(-13.012f,18.347f,-41.619f)-bridge).normalized;
                var survivingWing=(new Vector3(-13.012f,17.55f,-46.99f)-bridge).normalized;
                foreach(string name in new[]{"Tower distant east ashlar","Tower recessed mortar bed"})
                {
                    var surface=all.Single(f=>f.name==name);
                    Assert.False(HitsPanelWithin(surface,bridge,throughTerrace,20f),surface.name);
                    Assert.True(HitsPanelWithin(surface,bridge,survivingWing,24f),"Unrelated old face removed "+surface.name);
                }
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        // Cinematic v2 (2026-12-17): every opera review build ran ParadoxArcadeLamp.UpdateCampaign, which re-mounted
        // the tower fittings and saved the campaign with three uncut meshes (InnerFriezeOpen, RetainedFittings,
        // SkySoffitOpen), so review players silently lost part of the approved R7 opening.
        [Test]
        public void CampaignLampUpdate_KeepsApprovedR7Cuts()
        {
            var scene=EditorSceneManager.OpenPreviewScene(ParadoxCampaignScene.Path);
            try
            {
                CollectionAssert.IsEmpty(ParadoxCinematicR7.MissingCuts(scene),"saved campaign");
                ParadoxCinematicR7.RunCampaignLampUpdate(scene);
                CollectionAssert.IsEmpty(ParadoxCinematicR7.MissingCuts(scene),"after the campaign lamp update");
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }

        [Test]
        public void CampaignUsesApprovedCinematicTowerWithoutNewCollision()
        {
            var scene=EditorSceneManager.OpenPreviewScene(ParadoxCampaignScene.Path);
            try
            {
                var root=scene.GetRootGameObjects().Single(r=>r.name=="Paradox Sanctuary V10.3").transform;
                var stage=root.Find(ParadoxCinematicR7.GroupName);
                Assert.IsNotNull(stage);
                CollectionAssert.AreEquivalent(new[]{"BelfryHigh","BellVoice","BellCrossBeam","StairFacadeTerrace"},
                    stage.Cast<Transform>().Select(x=>x.name).ToArray());
                Assert.AreEqual(4,stage.GetComponentsInChildren<MeshRenderer>().Count(r=>r.enabled));
                Assert.AreEqual(0,stage.GetComponentsInChildren<Collider>(true).Length);
                Assert.AreEqual(66,root.GetComponentsInChildren<Collider>(true).Length);
                Assert.False(root.GetComponentsInChildren<MeshCollider>(true)
                    .Any(c=>AssetDatabase.GetAssetPath(c.sharedMesh).StartsWith(ParadoxCinematicR7.Folder+"/")));
                Assert.False(root.Find("ParadoxV103/SM_PS_V3_Tower_Belfry_Bells_And_Sconces").GetComponent<MeshRenderer>().enabled);
                var fbxs=AssetDatabase.GetDependencies(ParadoxCampaignScene.Path,true).Where(p=>
                    p.StartsWith(ParadoxCinematicR7.Folder+"/")&&p.EndsWith(".fbx")).ToArray();
                Assert.AreEqual(4,fbxs.Length);
                Assert.True(AssetDatabase.GetDependencies(ParadoxCampaignScene.Path,true).Any(p=>p.EndsWith("/OperaStreetLighting.asset")));
            }
            finally{EditorSceneManager.ClosePreviewScene(scene);}
        }
    }
}
