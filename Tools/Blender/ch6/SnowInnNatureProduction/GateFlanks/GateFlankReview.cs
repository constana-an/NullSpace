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
public static class GateFlankReview {
  static string Out=>Environment.GetEnvironmentVariable("NS_GATE_FLANK_QA_OUT");
  static readonly (string title, Vector3 eye, Vector3 aim)[] Shots={
    ("Gate_Center",new Vector3(0,1.71f,-43),new Vector3(0,1.71f,-34)),
    ("Gate_Left",new Vector3(-2.25f,1.71f,-42),new Vector3(-.15f,1.71f,-33.4f)),
    ("Gate_Right",new Vector3(2.25f,1.71f,-42),new Vector3(.15f,1.71f,-33.4f)),
    ("Yard_South",new Vector3(2,1.76f,-7.6f),new Vector3(0,1.82f,-34f)),
  };
  static void Record(string name) {
    EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
    EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne("Level_C6_SnowInn"));
    Physics.SyncTransforms();
    File.WriteAllLines(Path.Combine(Out,"Colliders_"+name+".txt"),Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
       .Select(c=>$"{c.transform.parent?.name}|{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.transform.position:F5}|{c.transform.lossyScale:F5}|{c.transform.rotation.eulerAngles:F4}|{c.bounds.center:F5}|{c.bounds.size:F5}")
       .OrderBy(s=>s,StringComparer.Ordinal));
    var flanks=Object.FindObjectsByType<Transform>(FindObjectsSortMode.None)
       .Where(t=>t.name.StartsWith("ArtPart_GateFlank_",StringComparison.Ordinal)).ToArray();
    if(name=="Candidate" && flanks.Length!=2)throw new InvalidDataException("Two flanks expected, found "+flanks.Length);
    var rooms=Object.FindObjectsByType<RoomShell>(FindObjectsSortMode.None);
    foreach(var f in flanks) {
      var rr=f.GetComponentsInChildren<Renderer>();
      if(rr.Length!=1 || f.GetComponentsInChildren<Collider>(true).Length!=0) throw new InvalidDataException("Not a renderer only flank.");
      var bb=rr[0].bounds;
      if(bb.min.z<-31f||bb.max.z>-18f||bb.size.x<18f||bb.size.x>25f||bb.max.y>4.45f||
         (f.name.EndsWith("West") ? bb.max.x>-5.3f : bb.min.x<5.3f))
          throw new InvalidDataException("Unexpected size or intrusion: "+f.name+" "+bb);
      foreach(var room in rooms) {
        Bounds roomBounds=new Bounds(room.transform.TransformPoint(room.LocalPivot), Vector3.zero);
        var sz=room.Size*.5f+Vector3.one*.3f;
        for(int x=-1;x<=1;x+=2)for(int y=-1;y<=1;y+=2)for(int z=-1;z<=1;z+=2)
          roomBounds.Encapsulate(room.transform.TransformPoint(room.LocalPivot+new Vector3(x*sz.x,y*sz.y,z*sz.z)));
        if(bb.Intersects(roomBounds))throw new InvalidDataException("Scenery overlaps play space: "+room.RoomId);
      }
      File.AppendAllText(Path.Combine(Out,"Bounds_"+name+".txt"),$"{f.name}: {bb.min:F3} to {bb.max:F3}\n");
    }
    foreach(var s in Shots){
       var g=new GameObject("Gate review camera");var cam=g.AddComponent<Camera>();
       cam.enabled=false;cam.nearClipPlane=.05f;cam.farClipPlane=350;cam.fieldOfView=59;
       cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
       g.transform.SetPositionAndRotation(s.eye,Quaternion.LookRotation(s.aim-s.eye,Vector3.up));
       var rt=new RenderTexture(1280,720,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
       var old=RenderTexture.active;cam.targetTexture=rt;cam.Render();cam.Render();RenderTexture.active=rt;
       var img=new Texture2D(1280,720,TextureFormat.RGB24,false);img.ReadPixels(new Rect(0,0,1280,720),0,0);img.Apply();
       File.WriteAllBytes(Path.Combine(Out,s.title+"_"+name+".png"),img.EncodeToPNG());
       cam.targetTexture=null;RenderTexture.active=old;rt.Release();Object.DestroyImmediate(rt);Object.DestroyImmediate(img);Object.DestroyImmediate(g);
    }
  }
  public static void Run(){
    var variant=Environment.GetEnvironmentVariable("NS_GATE_FLANK_QA_VARIANT");
    if(!Directory.GetParent(Application.dataPath).FullName.StartsWith("/private/tmp/nullspace-asset-unity-")||
       string.IsNullOrWhiteSpace(Out)||(variant!="Before"&&variant!="Candidate")) {EditorApplication.Exit(2);return;}
    try{Directory.CreateDirectory(Out);Record(variant);EditorApplication.Exit(0);}
    catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
  }
}
