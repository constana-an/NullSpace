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

public static class ChapterPlateReview {
 static readonly (string level,string shot,int count,Vector3 eye,Vector3 look)[] Scenes={
  ("Level_01_Entry","C1_Entry",3,new Vector3(-2.55f,1.77f,7.6f),new Vector3(-2.5f,2.6f,9.86f)),
  ("Level_C2_T1_Parcel","C2_Parcel",2,new Vector3(0,1.74f,1.6f),new Vector3(0,2.62f,3.96f)),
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
   string stage=Environment.GetEnvironmentVariable("NS_CHAPTER_PLATE_STAGE");
   if(string.IsNullOrEmpty(stage) || !Directory.GetParent(Application.dataPath).FullName.StartsWith("/private/tmp/nullspace-asset-unity-",StringComparison.Ordinal)){
     Debug.LogError("Chapter plate review requires disposable project.");EditorApplication.Exit(2);return;
   }
   try{
     Directory.CreateDirectory(stage);
     var facts=new List<string>();
     foreach(var s in Scenes){
       Environment.SetEnvironmentVariable("NULLSPACE_CHAPTER_PLATES_OFF","1");
       Generate(s.level);
       string baseline=State();
       int roomSigns=Object.FindObjectsByType<Transform>(FindObjectsInactive.Include,FindObjectsSortMode.None).Count(t=>t.name.StartsWith("RoomPlate_",StringComparison.Ordinal));
       Shot(Path.Combine(stage,s.shot+"_Before.png"),s.eye,s.look);
       Environment.SetEnvironmentVariable("NULLSPACE_CHAPTER_PLATES_OFF",null);
       Generate(s.level);
       var after=State();
       var pieces=Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None).Where(m=>m.name=="ChapterPlateFace").ToArray();
       if(pieces.Length!=roomSigns || roomSigns<1 || pieces.Any(m=>m.GetComponentInChildren<Collider>(true)!=null))
          throw new InvalidOperationException("Chapter plate count or presentation contract failed: "+s.level);
       Shot(Path.Combine(stage,s.shot+"_Candidate.png"),s.eye,s.look);
       if(baseline!=after)throw new InvalidOperationException("Collider or live TextMesh records differ: "+s.level);
       facts.Add($"{s.level}: {roomSigns} chapter plate faces; {baseline.Split('\n').Length} unchanged combined collision and live-text records.");
     }
     File.WriteAllLines(Path.Combine(stage,"ChapterPlate_QA_Passed.txt"),facts);
     EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
}
