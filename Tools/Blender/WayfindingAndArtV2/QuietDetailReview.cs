using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class QuietDetailReview {
 static readonly (string level,string shot,int count,Vector3 eye,Vector3 look)[] Scenes={
  ("Level_01_Entry","C1_Entry",3,new Vector3(-1.45f,1.78f,-4.72f),new Vector3(-4.34f,1.98f,.75f)),
  ("Level_C2_T1_Parcel","C2_Parcel",2,new Vector3(-1.50f,1.72f,-2.65f),new Vector3(-3.96f,2.05f,2.23f)),
 };
 static string State(){
  var coll=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
   .Select(c=>$"{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.transform.position:F5}|{c.bounds.center:F5}|{c.bounds.size:F5}|{c.transform.rotation.eulerAngles:F4}");
  var txt=Object.FindObjectsByType<TextMesh>(FindObjectsInactive.Include,FindObjectsSortMode.None)
   .Select(t=>$"LABEL|{t.name}|{t.text}|{t.transform.position:F5}|{t.color}");
  return string.Join("\n",coll.Concat(txt).OrderBy(s=>s,StringComparer.Ordinal));
 }
 static UnityEngine.SceneManagement.Scene Generate(string level){
  EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  return EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne(level));
 }
 static void Shot(string file,Vector3 eye,Vector3 look){
  var go=new GameObject("Quiet detail review camera");
  var c=go.AddComponent<Camera>();c.enabled=false;c.farClipPlane=175;c.fieldOfView=57;c.nearClipPlane=.05f;
  c.GetUniversalAdditionalCameraData().renderPostProcessing=true;
  go.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye,Vector3.up));
  var rt=new RenderTexture(1350,820,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
  var prev=RenderTexture.active;c.targetTexture=rt;c.Render();c.Render();RenderTexture.active=rt;
  var tex=new Texture2D(1350,820,TextureFormat.RGB24,false);
  tex.ReadPixels(new Rect(0,0,1350,820),0,0);tex.Apply();
  File.WriteAllBytes(file,tex.EncodeToPNG());
  c.targetTexture=null;RenderTexture.active=prev;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);
 }
 public static void Run(){
  string stage=Environment.GetEnvironmentVariable("NS_QUIET_DETAIL_STAGE");
  string project=Directory.GetParent(Application.dataPath).FullName;
  if(string.IsNullOrEmpty(stage) || !project.StartsWith("/private/tmp/nullspace-asset-unity-",StringComparison.Ordinal)){
   Debug.LogError("Quiet detail review requires disposable project and staged catalog.");
   EditorApplication.Exit(2);return;
  }
  string dir=Path.Combine(stage,"UnityQuietDetailQA");
  Directory.CreateDirectory(dir);
  string catalog="Assets/_Project/Data/Styles/ArtParts.json";
  byte[] old=File.ReadAllBytes(catalog);
  int status=1;
  string[] baseline=new string[Scenes.Length];
  var notes=new List<string>();
  try{
   for(int i=0;i<Scenes.Length;++i){
    var s=Scenes[i];Generate(s.level);baseline[i]=State();
    Shot(Path.Combine(dir,s.shot+"_Before.png"),s.eye,s.look);
   }
   File.Copy(Path.Combine(stage,"ArtParts.c1c2-review.json"),catalog,true);
   AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
   for(int i=0;i<Scenes.Length;++i){
    var s=Scenes[i];Generate(s.level);
    if(State()!=baseline[i])throw new InvalidOperationException(s.level+" collision or live text signature changed.");
    var props=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None)
       .Where(t=>t.name.StartsWith("ArtPart_QuietDetail_",StringComparison.Ordinal)).ToArray();
    if(props.Length!=s.count)throw new InvalidOperationException(s.level+" unexpected prop count "+props.Length);
    foreach(var prop in props){
      var render=prop.GetComponentsInChildren<Renderer>();
      if(render.Length!=1 || prop.GetComponentsInChildren<Collider>(true).Length!=0)
        throw new InvalidOperationException("Invalid renderer-only fixture "+prop.name);
      var b=render[0].bounds;
      if(b.center.x-prop.position.x<.012f || b.max.x-prop.position.x>.15f ||
         b.min.y<2.5f || b.max.y>3.5f || b.size.z<.64f || b.size.z>1.84f)
        throw new InvalidOperationException("Incorrect mount facing, dimensions, or height "+prop.name+" "+b);
      notes.Add(s.level+" "+prop.name+" size "+b.size.ToString("F4"));
    }
    Shot(Path.Combine(dir,s.shot+"_Candidate.png"),s.eye,s.look);
    notes.Add(s.level+" unchanged colliders and TextMesh labels: "+baseline[i].Split('\n').Length);
   }
   File.WriteAllLines(Path.Combine(dir,"ArtV2_Detail_QA_Passed.txt"),notes);
   status=0;
  }catch(Exception ex){Debug.LogException(ex);}
  finally{
    File.WriteAllBytes(catalog,old);
    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport|ImportAssetOptions.ForceUpdate);
    EditorApplication.Exit(status);
  }
 }
}
