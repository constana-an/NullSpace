using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.Build.Reporting;
using UnityEngine.Rendering;
using NullSpace.Player;
using Object=UnityEngine.Object;
namespace ATT {
 public static class ATTBuild {
 const string Root="Assets/ATTReview/", Scene=Root+"ATT_P0_Walk.unity";
 [MenuItem("Tools/After the Tide/Generate P0 Walk")]
 public static void Generate(){
  if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
  var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
  var go=new GameObject("ATT_P0_Walk");var w=go.AddComponent<ATTWalk>();
  w.tuning=AssetDatabase.LoadAssetAtPath<PlayerTuning>("Assets/_Project/ScriptableObjects/SO_Player_Default.asset");
  w.map=AssetDatabase.LoadAssetAtPath<TextAsset>(Root+"Map.json");
  var data=JsonUtility.FromJson<Survey>(w.map.text);
  var g=w.geography=new GameObject("01_Geography").transform;g.SetParent(go.transform);
  var labels=new GameObject("03_Portal survey").transform;labels.SetParent(go.transform);
  foreach(var a in data.anchors){var loc=new GameObject(a.id).transform;loc.SetParent(labels);loc.position=a.p;if(a.dir.sqrMagnitude>.1f)loc.rotation=Quaternion.LookRotation(a.dir,Math.Abs(a.dir.y)>.95f?Vector3.forward:Vector3.up);}
  var mats=new Dictionary<string,Material>();
  if(!AssetDatabase.IsValidFolder(Root+"Palette"))AssetDatabase.CreateFolder("Assets/ATTReview","Palette");
  foreach(var a in data.palette){
   string path=Root+"Palette/"+a.id+".mat";
   var m=AssetDatabase.LoadAssetAtPath<Material>(path);
   if(!m){m=new Material(Shader.Find("Universal Render Pipeline/Lit"));AssetDatabase.CreateAsset(m,path);}
   var c=new Color(a.color[0],a.color[1],a.color[2]);
   m.SetColor("_BaseColor",c.gamma);m.SetFloat("_Smoothness",a.id=="Sea"?.47f:.16f);
   if(a.id=="Lamp"||a.id=="Bronze"||a.id=="Basin"){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",c*.35f);}
   EditorUtility.SetDirty(m);mats[a.id]=m;
  }
  w.deck=mats["Dry"];w.ochre=mats["Bronze"];w.seaGreen=mats["Teal"];w.vermilion=mats["Red"];
  float max=0;
  foreach(var item in data.parts){
   var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"Geo/"+item.id+".fbx");
   var inst=Object.Instantiate(prefab,g,false);inst.name=item.id;
   var r=inst.GetComponentInChildren<MeshRenderer>();var b=r.bounds;
   float err=Mathf.Max((b.center-item.center).magnitude,(b.size-item.size).magnitude,(inst.transform.position-item.p).magnitude);
   max=Mathf.Max(max,err);
   if(err>.005f)throw new Exception("Import mismatch "+item.id+" "+err);
   r.sharedMaterials=r.sharedMaterials.Select(m=>mats[m.name]).ToArray();
   if(item.id=="Wall")inst.SetActive(false);
  }
  w.BakeScenery();
  var cam=new GameObject("Review camera");cam.tag="MainCamera";w.eye=cam.AddComponent<Camera>();
  cam.transform.SetPositionAndRotation(data.views[0].p,Quaternion.LookRotation(data.views[0].dir));w.eye.fieldOfView=75;w.eye.nearClipPlane=.04f;w.eye.farClipPlane=2100;
  w.eye.clearFlags=CameraClearFlags.SolidColor;w.eye.backgroundColor=new Color(.70f,.86f,.93f);
  var sun=new GameObject("Noon").AddComponent<Light>();sun.type=LightType.Directional;sun.intensity=1.45f;sun.color=new Color(1,.94f,.84f);sun.transform.rotation=Quaternion.Euler(46,32,0);sun.shadows=LightShadows.Soft;
  RenderSettings.ambientMode=AmbientMode.Flat;RenderSettings.ambientLight=new Color(.69f,.76f,.84f);
  RenderSettings.fog=true;RenderSettings.fogMode=FogMode.Linear;RenderSettings.fogStartDistance=100;RenderSettings.fogEndDistance=1050;RenderSettings.fogColor=w.eye.backgroundColor;
  foreach(var p in new[]{new Vector3(-201,5.9f,5),new Vector3(62,0,75),new Vector3(-37,5,64)}){
   var l=new GameObject("Interior bounce").AddComponent<Light>();l.type=LightType.Point;l.range=p.x>0?26:9;l.transform.position=p;l.intensity=p.x>0?20:2;
  }
  if(!EditorSceneManager.SaveScene(scene,Scene))throw new Exception("Scene save failed");
  AssetDatabase.SaveAssets();
  Debug.Log("ATT_IMPORT parts="+g.childCount+" anchors="+labels.childCount+" maxError="+max);
 }
 public static void ReviewBuild(){ Verify();Build(); }
 public static void Verify(){
  for(int n=0;n<2;n++){
   foreach(var f in Directory.GetFiles(Root+"Geo","*.fbx"))AssetDatabase.ImportAsset(f,ImportAssetOptions.ForceUpdate|ImportAssetOptions.ForceSynchronousImport);
   Generate();
   EditorSceneManager.OpenScene(Scene);
   var w=Object.FindFirstObjectByType<ATTWalk>();if(w.geography.childCount!=36||Object.FindObjectsByType<ATTWalk>(FindObjectsSortMode.None).Length!=1)throw new Exception("Unexpected duplicate");
  }
  Smoke();
 }
 public static void Smoke(){
  EditorSceneManager.OpenScene(Scene);
  Object.FindFirstObjectByType<ATTWalk>().Check();
  EditorSceneManager.OpenScene(Scene);
  Debug.Log("ATT_VERIFIED");
 }
 [MenuItem("Tools/After the Tide/Build P0 Walk (Mac)")]
 public static void Build(){
  if(!Application.isBatchMode&&!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())return;
  Generate();Smoke();
  var report=BuildPipeline.BuildPlayer(new BuildPlayerOptions{scenes=new[]{Scene},locationPathName="Builds/ATTReview/ATT_P0_Walk.app",target=BuildTarget.StandaloneOSX,options=BuildOptions.None});
  Debug.Log("ATT_BUILD "+report.summary.result+" "+report.summary.totalErrors);if(report.summary.result!=BuildResult.Succeeded)throw new Exception("Build failed");
 }
 }
}
