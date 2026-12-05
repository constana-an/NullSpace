using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class ComicSchoolPlateReview {
 static readonly (string level,string env,string[] sockets,string mesh)[] Levels={
   ("Level_C3_T1_FirstCrease","NULLSPACE_CH3_BOARDS_OFF",new[]{"Socket_H_f1","Socket_P_f2"},"C3_FoldedPaperPlate"),
   ("Level_C4_School","NULLSPACE_CH4_BOARDS_OFF",new[]{"Socket_304_n","Socket_403_n"},"C4_EnamelWayfinding"),
 };
 static void Open(string level,string setting,bool preview){
   Environment.SetEnvironmentVariable(setting,preview?null:"1");
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne(level));
 }
 static DoorNameplate[] Plates()=>Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include,FindObjectsSortMode.None);
 static string State(){
   var c=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
       .Select(x=>$"C|{x.name}|{x.GetType().Name}|{x.enabled}|{x.isTrigger}|{x.bounds.center:F4}|{x.bounds.size:F4}");
   var frames=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
       .Where(x=>x.name.StartsWith("DoorFrame_",StringComparison.Ordinal))
       .Select(x=>$"F|{x.name}|{x.enabled}|{string.Join(",",x.sharedMaterials.Select(m=>m?.name??""))}|{x.bounds.center:F4}|{x.bounds.size:F4}");
   var txt=Plates().SelectMany(p=>p.GetComponentsInChildren<TextMesh>(true).Select(x=>
       $"T|{p.transform.parent.name}|{x.name}|{x.text.Replace("\n","/")}|{x.color}|{x.gameObject.activeSelf}|{x.transform.position:F4}|{p.HideLink}"));
   return string.Join("\n",c.Concat(frames).Concat(txt).OrderBy(x=>x,StringComparer.Ordinal));
 }
 static void Shot(string file,DoorNameplate plate){
   var t=plate.transform;
   var name=t.Find(GreyboxRoomBuilder.NameplateNameLine);
   if(name==null)return;
   var look=name.position-t.up*.12f;
   var eye=look-t.forward*2.02f+t.right*.20f+Vector3.up*.02f;
   var go=new GameObject("Wayfinding QA camera");var cam=go.AddComponent<Camera>();
   cam.enabled=false;cam.farClipPlane=120;cam.nearClipPlane=.05f;cam.fieldOfView=50;
   cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
   go.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(look-eye,t.up));
   var rt=new RenderTexture(1060,720,24,RenderTextureFormat.ARGB32);
   var old=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
   var img=new Texture2D(1060,720,TextureFormat.RGB24,false);
   img.ReadPixels(new Rect(0,0,1060,720),0,0);img.Apply();
   File.WriteAllBytes(file,img.EncodeToPNG());cam.targetTexture=null;RenderTexture.active=old;rt.Release();
   Object.DestroyImmediate(rt);Object.DestroyImmediate(img);Object.DestroyImmediate(go);
 }
 public static void Run(){
   string output=Environment.GetEnvironmentVariable("NS_COMIC_SCHOOL_PLATE_OUT");
   if(string.IsNullOrEmpty(output) || !Directory.GetParent(Application.dataPath).FullName.StartsWith("/private/tmp/nullspace-asset-unity-",StringComparison.Ordinal)){
     Debug.LogError("Chapter plate review requires disposable project.");EditorApplication.Exit(2);return;
   }
   try{
     Directory.CreateDirectory(output);
     var facts=new List<string>();
     foreach(var l in Levels){
       string key=l.level.Split('_')[1];
       Open(l.level,l.env,false);
       var before=State();
       foreach(var p in Plates().Where(x=>l.sockets.Contains(x.transform.parent.name)))
          Shot(Path.Combine(output,key+"_"+p.transform.parent.name+"_Before.png"),p);
       Open(l.level,l.env,true);
       var after=State();
       var boards=Plates().SelectMany(p=>p.GetComponentsInChildren<MeshFilter>(true))
         .Where(x=>x.sharedMesh!=null && x.sharedMesh.name.Contains(l.mesh)).ToArray();
       if(boards.Length<1 || boards.Any(b=>b.GetComponentInChildren<Collider>(true)!=null))
          throw new InvalidOperationException("Missing crafted board or board collided: "+l.level+" count="+boards.Length);
       foreach(var p in Plates().Where(x=>l.sockets.Contains(x.transform.parent.name)))
           Shot(Path.Combine(output,key+"_"+p.transform.parent.name+"_Candidate.png"),p);
       File.WriteAllText(Path.Combine(output,key+"_Before.txt"),before);
       File.WriteAllText(Path.Combine(output,key+"_Candidate.txt"),after);
       if(before!=after)throw new InvalidOperationException("Live nameplate text / pose, frame, or collider signature changed: "+l.level);
       facts.Add($"{l.level}: {boards.Length} boards; {before.Split('\n').Length} unchanged text/frame/collision records.");
       Environment.SetEnvironmentVariable(l.env,null);
     }
     File.WriteAllLines(Path.Combine(output,"Wayfinding_QA_Passed.txt"),facts);
     EditorApplication.Exit(0);
   }catch(Exception ex){Debug.LogException(ex);EditorApplication.Exit(1);}
 }
}
