using System;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class ExteriorCandidateReview {
 const string Level="Level_C6_SnowInn";
 static readonly string[] Files={"Exterior.fbx","Light.exr","manifest.json"};
 static readonly (string name, Vector3 eye, Vector3 look, float fov)[] Views={
  ("Gate",new Vector3(0,1.74f,-43),new Vector3(0,1.48f,-35.0f),58),
  ("Courtyard",new Vector3(-3,1.74f,-8),new Vector3(3,1.58f,3.6f),56),
  ("Pond",new Vector3(-2,3.97f,43.0f),new Vector3(-11,3.05f,46.6f),62),
  ("Descent",new Vector3(-40,-1.32f,133.0f),new Vector3(-40,-1.5f,145.0f),57),
 };
 static string ColliderSignature()=>string.Join("\n",Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
  .Select(c=>$"{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.transform.position:F5}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation.eulerAngles:F4}")
  .OrderBy(s=>s,StringComparer.Ordinal));
 static string Generate(bool requireExterior){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne(Level));
  var count=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Count(t=>t.name==SnowInnLevelStyle.ExteriorRootName);
  if(requireExterior && count<1)throw new InvalidOperationException("Compiled exterior not installed in generated level.");
  return ColliderSignature();
 }
 static void Capture(string directory,string variant){
  foreach(var item in Views){
   var obj=new GameObject("Exterior review camera");
   var camera=obj.AddComponent<Camera>();camera.enabled=false;
   camera.nearClipPlane=.05f;camera.farClipPlane=390;camera.fieldOfView=item.fov;
   camera.GetUniversalAdditionalCameraData().renderPostProcessing=true;
   obj.transform.SetPositionAndRotation(item.eye,Quaternion.LookRotation(item.look-item.eye,Vector3.up));
   var rt=new RenderTexture(1400,840,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
   var prev=RenderTexture.active;camera.targetTexture=rt;camera.Render();camera.Render();RenderTexture.active=rt;
   var tex=new Texture2D(1400,840,TextureFormat.RGB24,false);
   tex.ReadPixels(new Rect(0,0,1400,840),0,0);tex.Apply();
   File.WriteAllBytes(Path.Combine(directory,item.name+"_"+variant+".png"),tex.EncodeToPNG());
   RenderTexture.active=prev;camera.targetTexture=null;rt.Release();
   Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(obj);
  }
 }
 public static void Run(){
  string stage=Environment.GetEnvironmentVariable("NS_EXTERIOR_STAGE");
  string project=Directory.GetParent(Application.dataPath).FullName;
  if(string.IsNullOrEmpty(stage) || !project.StartsWith("/private/tmp/nullspace-asset-unity-",StringComparison.Ordinal)){
   Debug.LogError("Exterior comparison requires the disposable review project and a staged candidate.");
   EditorApplication.Exit(2);return;
  }
  string output=Path.Combine(stage,"UnityExteriorQA"), prior=Path.Combine(output,"Prior");
  Directory.CreateDirectory(prior);
  string live=SnowInnCompiledRoom.FolderOf(Level,SnowInnLevelStyle.ExteriorId);
  bool backedUp=false; int status=1;
  try{
   foreach(var f in Files){
    if(!File.Exists(Path.Combine(stage,"Exterior",f)))throw new FileNotFoundException(f);
    if(File.Exists(Path.Combine(live,f)))File.Copy(Path.Combine(live,f),Path.Combine(prior,f),true);
   }
   backedUp=true;
   var baseline=Generate(false);Capture(output,"Before");
   Directory.CreateDirectory(live);
   foreach(var f in Files)File.Copy(Path.Combine(stage,"Exterior",f),Path.Combine(live,f),true);
   AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
   var rebuilt=Generate(true);Capture(output,"Candidate");
   File.WriteAllText(Path.Combine(output,"Collision_Before.txt"),baseline);
   File.WriteAllText(Path.Combine(output,"Collision_Candidate.txt"),rebuilt);
   if(rebuilt!=baseline)throw new InvalidOperationException("Collider signature changed.");
   File.WriteAllText(Path.Combine(output,"Exterior_Review_Passed.txt"),$"Compiled exterior loaded. Verified {baseline.Split('\n').Length} unchanged collider records. Four Unity editor-mode viewpoints.");
   status=0;
  }catch(Exception ex){Debug.LogException(ex);}
  finally{
   if(backedUp)foreach(var f in Files){
    if(File.Exists(Path.Combine(prior,f)))File.Copy(Path.Combine(prior,f),Path.Combine(live,f),true);
    else if(File.Exists(Path.Combine(live,f)))File.Delete(Path.Combine(live,f));
   }
   AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
   EditorApplication.Exit(status);
  }
 }
}
