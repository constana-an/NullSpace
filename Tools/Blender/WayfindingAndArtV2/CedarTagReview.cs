using System;
using System.IO;
using System.Linq;
using NullSpace.EditorTools;
using NullSpace.Rooms;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class CedarTagReview {
 static string LevelId="Level_C6_SnowInn";
 static void Open(bool candidate){
   Environment.SetEnvironmentVariable("NULLSPACE_CEDAR_TAGS_OFF",candidate?null:"1");
   EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
   EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne(LevelId));
 }
 static string Record(){
   var c=Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
      .Select(x=>$"COL|{x.name}|{x.GetType().Name}|{x.enabled}|{x.isTrigger}|{x.bounds.center:F4}|{x.bounds.size:F4}");
   var n=Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include,FindObjectsSortMode.None)
      .SelectMany(x=>x.GetComponentsInChildren<TextMesh>(true).Select(t=>
       $"TXT|{x.transform.parent.name}|{t.name}|{t.text.Replace("\n","/")}|{t.color}|{t.characterSize:F5}|{x.HideLink}|{x.transform.localPosition.z:F5}"));
   var a=Object.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
      .Where(r=>r.name.StartsWith("DoorFrame_",StringComparison.Ordinal))
      .Select(r=>$"FRAME|{r.name}|{r.enabled}|{string.Join(",",r.sharedMaterials.Select(m=>m?.name??""))}|{r.bounds.center:F4}|{r.bounds.size:F4}");
   return string.Join("\n",c.Concat(n).Concat(a).OrderBy(x=>x,StringComparer.Ordinal));
 }
 static void Capture(string dir,string variant){
   foreach(string name in new[]{"Socket_YARD_E","Socket_SIDE_01","Socket_GATE_01"}){
      var plate=Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include,FindObjectsSortMode.None)
       .FirstOrDefault(x=>x.transform.parent.name==name);
      if(plate==null)continue;
      var t=plate.transform;
      var o=new GameObject("Cedar tag QA camera");var cam=o.AddComponent<Camera>();
      cam.enabled=false;cam.fieldOfView=51;cam.nearClipPlane=.035f;cam.farClipPlane=160;
      cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
      var center=t.Find("Name").position-t.up*.10f;
      var eye=center-t.forward*1.65f+t.right*.17f+Vector3.up*.06f;
      o.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(center-eye,t.up));
      var rt=new RenderTexture(1160,800,24,RenderTextureFormat.ARGB32);
      var prev=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
      var image=new Texture2D(1160,800,TextureFormat.RGB24,false);
      image.ReadPixels(new Rect(0,0,1160,800),0,0);image.Apply();
      File.WriteAllBytes(Path.Combine(dir,name+"_"+variant+".png"),image.EncodeToPNG());
      cam.targetTexture=null;RenderTexture.active=prev;rt.Release();
      Object.DestroyImmediate(rt);Object.DestroyImmediate(image);Object.DestroyImmediate(o);
   }
 }
 public static void Run(){
   string output=Environment.GetEnvironmentVariable("NS_CEDAR_REVIEW_OUT");
   if(string.IsNullOrEmpty(output) || !Directory.GetParent(Application.dataPath).FullName.StartsWith("/private/tmp/nullspace-asset-unity-",StringComparison.Ordinal)){
     Debug.LogError("Cedar tag review runs only in the Unity project copy.");EditorApplication.Exit(2);return;
   }
   try{
     Directory.CreateDirectory(output);
     Open(false);var original=Record();Capture(output,"Before");
     Open(true);var changed=Record();Capture(output,"Candidate");
     File.WriteAllText(Path.Combine(output,"Recorded_Before.txt"),original);
     File.WriteAllText(Path.Combine(output,"Recorded_Candidate.txt"),changed);
     var originalCube=Resources.GetBuiltinResource<Mesh>("Cube.fbx");
     var boards=Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include,FindObjectsSortMode.None)
       .Where(x=>x.name=="Board" && x.sharedMesh!=null && x.sharedMesh!=originalCube &&
             x.GetComponentInParent<DoorNameplate>()!=null).ToArray();
     if(boards.Length<60 || boards.Any(m=>m.GetComponentInChildren<Collider>(true)!=null))
        throw new InvalidOperationException("Cedar-board count or collider contract failed: "+boards.Length);
     if(original!=changed)throw new InvalidOperationException("Door text, frame, or collider signature changed.");
     foreach(var plate in Object.FindObjectsByType<DoorNameplate>(FindObjectsInactive.Include,FindObjectsSortMode.None))
      foreach(var t in plate.GetComponentsInChildren<TextMesh>(true))
       if(t.TryGetComponent(out MeshRenderer rr) && rr.localBounds.size.x*t.transform.localScale.x>.390f)
          throw new InvalidOperationException("Tag width exceeds the safe type area: "+plate.transform.parent.name+"/"+t.name);

     File.WriteAllText(Path.Combine(output,"CedarTag_QA_Passed.txt"),
        $"{boards.Length} cedar boards; text content, color, live link flags, door frame materials and collision records unchanged.");
     EditorApplication.Exit(0);
   }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
}
