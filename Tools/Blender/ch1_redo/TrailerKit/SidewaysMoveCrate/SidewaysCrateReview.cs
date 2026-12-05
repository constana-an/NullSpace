using System;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Puzzles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;
public static class SidewaysCrateReview {
 static string Out=>Environment.GetEnvironmentVariable("NS_SIDEWAYS_CRATE_QA");
 static string Signature()=>string.Join("\n",Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
    .Select(c=>$"{c.transform.parent?.name}|{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.transform.position:F5}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation.eulerAngles:F5}")
    .OrderBy(s=>s,StringComparer.Ordinal));
 static void Shot(Camera cam,string name,Vector3 p,Vector3 t){
   cam.transform.SetPositionAndRotation(p,Quaternion.LookRotation(t-p,Vector3.right));
   var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var old=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
   var tex=new Texture2D(1280,720,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,1280,720),0,0);tex.Apply();
   File.WriteAllBytes(Path.Combine(Out,name+".png"),tex.EncodeToPNG());
   cam.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);
 }
 static string Case(bool candidate){
   var label=candidate?"Candidate":"Before";
   Environment.SetEnvironmentVariable("NULLSPACE_SIDEWAYS_CRATE_PREVIEW",candidate?"1":null);
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne("Sandbox_Impossible_03"));
   Physics.SyncTransforms();
   var box=Object.FindObjectsByType<MovableBody>(FindObjectsSortMode.None).Single(o=>o.Id=="Box_B");
   var r=box.GetComponent<MeshRenderer>();var mesh=box.GetComponent<MeshFilter>().sharedMesh;var col=box.GetComponent<BoxCollider>();
   if(candidate!=mesh.name.Contains("SidewaysMoveCrate") || col.size!=Vector3.one ||
      box.GetComponentsInChildren<Collider>(true).Length!=1 || !box.GetComponent<Rigidbody>().isKinematic ||
      (candidate && (r.sharedMaterials.Length!=5 || mesh.bounds.size.x>1.0f)))
     throw new Exception("crate binding, footprint or renderer not as expected");
   var g=new GameObject("crate review");var cam=g.AddComponent<Camera>();cam.enabled=false;cam.nearClipPlane=.04f;
   cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
   Shot(cam,"Approach_"+label,new Vector3(6.83f,1.68f,-2.83f),box.transform.position);
   Shot(cam,"Detail_"+label,new Vector3(7.23f,1.12f,-.66f),box.transform.position);
   Object.DestroyImmediate(g);
   string sig=Signature();File.WriteAllText(Path.Combine(Out,"Colliders_"+label+".txt"),sig);
   return sig;
 }
 public static void Run(){
   if(string.IsNullOrWhiteSpace(Out)||!Directory.GetParent(Application.dataPath).FullName.StartsWith("/private/tmp/nullspace-asset-unity-")){EditorApplication.Exit(2);return;}
   try{Directory.CreateDirectory(Out);string a=Case(false),b=Case(true);
       if(a!=b)throw new Exception("collider signature changed");
       File.WriteAllText(Path.Combine(Out,"Passed.txt"),$"Identity, kinematic body and renderer validated. {a.Split('\n').Length} collider records match exactly.");
       EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
}
