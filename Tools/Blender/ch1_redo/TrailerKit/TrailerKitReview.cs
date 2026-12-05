using System;
using System.Linq;
using System.Collections.Generic;
using System.IO;
using System.Globalization;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using NullSpace.EditorTools;
using Obj=UnityEngine.Object;

public static class TrailerKitReview {
 static string F(float f)=>f.ToString("F5",CultureInfo.InvariantCulture);
 static string V(Vector3 v)=>F(v.x)+","+F(v.y)+","+F(v.z);
 static string Rel(Transform t)=>t.parent?Rel(t.parent)+"/"+t.name:t.name;
 static void Shot(string dir,string label,Transform room,Vector3 local,Vector3 look,Vector3 up,float fov=58) {
  var hidden=Obj.FindObjectsByType<Renderer>(FindObjectsInactive.Include,FindObjectsSortMode.None)
    .Where(r=>!r.transform.IsChildOf(room)&&!(label=="03_Shaft" && r.transform.IsChildOf(GameObject.Find("Room_A").transform))&&!r.forceRenderingOff).ToArray();
  foreach(var h in hidden)h.forceRenderingOff=true;
  var g=new GameObject("QA_Camera");var cam=g.AddComponent<Camera>();
  const int w=1600,hgt=960;
  cam.enabled=false;cam.fieldOfView=fov;cam.farClipPlane=140;cam.nearClipPlane=.02f;
  cam.GetUniversalAdditionalCameraData().renderPostProcessing=true;
  Vector3 p=room.TransformPoint(local);cam.transform.SetPositionAndRotation(p,Quaternion.LookRotation(room.TransformPoint(look)-p,up));
  var rt=new RenderTexture(w,hgt,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);var old=RenderTexture.active;cam.targetTexture=rt;
  cam.Render();cam.Render();RenderTexture.active=rt;
  var tex=new Texture2D(w,hgt,TextureFormat.RGB24,false);tex.ReadPixels(new Rect(0,0,w,hgt),0,0);tex.Apply();
  File.WriteAllBytes(Path.Combine(dir,label+".png"),tex.EncodeToPNG());
  RenderTexture.active=old;cam.targetTexture=null;rt.Release();Obj.DestroyImmediate(tex);Obj.DestroyImmediate(rt);Obj.DestroyImmediate(g);
  foreach(var h in hidden)h.forceRenderingOff=false;
 }
 static bool Found(Transform root,string name)=>root.GetComponentsInChildren<Renderer>(true).Any(r=>r.name==name);
 public static void Run() {
  string dir=Environment.GetEnvironmentVariable("TRAILER_QA_OUT");Directory.CreateDirectory(dir);
  bool expected=Environment.GetEnvironmentVariable("TRAILER_EXPECT")=="yes";
  try {
   var facts=new List<string>();
   foreach(var id in new[]{1,6,2,3}) {
    string level="Sandbox_Impossible_"+id.ToString("00");
    string asset=LevelSceneGenerator.GenerateOne(level);var opened=EditorSceneManager.OpenScene(asset);
    Physics.SyncTransforms();
    var cols=Obj.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None);
    var lines=cols.Where(c=>c.gameObject.scene==opened).Select(c=>{
      var s=c.transform;string shape=c is BoxCollider b?$"{V(b.center)} {V(b.size)}":"";
      return $"{Rel(s)}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{V(s.position)}|{V(s.lossyScale)}|{V(s.rotation.eulerAngles)}|{shape}";
    }).OrderBy(x=>x,StringComparer.Ordinal).ToArray();
    File.WriteAllLines(Path.Combine(dir,level+"_Colliders.txt"),lines);
    if(id==1||id==6){
     var yard=GameObject.Find("Room_Y").transform;
     if(expected && !yard.GetComponentsInChildren<Transform>().Any(t=>t.name=="ArtPart_TR_UtilityShed"))throw new Exception("shed not registered "+level);
     if(id==1)Shot(dir,"01_Shed",yard,new Vector3(-5.85f,2.62f,-7.35f),new Vector3(0,1.47f,0),Vector3.up,43);
     else {
      var hall=GameObject.Find("Room_HALL").transform;
      if(expected&&(!hall.GetComponentsInChildren<Transform>().Any(t=>t.name=="ArtPart_TR_Pillar")||!yard.GetComponentsInChildren<Transform>().Any(t=>t.name=="ArtPart_TR_YardWall")))
        throw new Exception("missing reciprocal gate or pillar");
      Shot(dir,"18_Pillar",hall,new Vector3(.75f,1.92f,-11.35f),new Vector3(6.05f,3.77f,-5.82f),Vector3.up,52);
      Shot(dir,"18_Gate",yard,new Vector3(8.72f,1.93f,3.08f),new Vector3(5.47f,1.31f,6.55f),Vector3.up,65);
     }
    } else if(id==2){
     var r=GameObject.Find("Room_S").transform;
     if(expected && !r.GetComponentsInChildren<Transform>().Any(t=>t.name=="ArtPart_TR_PenroseFlights"))throw new Exception("Penrose flights missing");
     int seen=0;
     foreach(var c in r.GetComponentsInChildren<BoxCollider>(true).Where(c=>c.name.StartsWith("Fixture_Ledge_"))){
       Bounds b=c.bounds;
       Vector3 start=b.center;start.y=b.max.y+.62f;
       if(!c.Raycast(new Ray(start,Vector3.down),out var hit,1f)||Mathf.Abs(hit.point.y-b.max.y)>.001f)
        throw new Exception("Penrose ledge failed "+c.name);seen++;
       facts.Add(c.name+" y="+F(b.max.y)+" span="+V(b.size));
     }
     if(seen!=3)throw new Exception("Expected three ledge colliders");
     Shot(dir,"02_Penrose",r,new Vector3(10.60f,1.86f,-.47f),new Vector3(-4.75f,4.21f,0),Vector3.up,56);
     Shot(dir,"02_Descent",r,new Vector3(-9.45f,6.05f,.43f),new Vector3(6.90f,1.61f,0),Vector3.up,58);
    } else {
     var a=GameObject.Find("Room_A").transform;var b=GameObject.Find("Room_B").transform;
     if(expected&& !b.GetComponentsInChildren<Transform>().Any(t=>t.name=="ArtPart_TR_ShaftLiner"))throw new Exception("shaft liner missing");
     var glass=b.GetComponentsInChildren<BoxCollider>().FirstOrDefault(c=>c.name.Contains("Glass"));
     if(!glass)throw new Exception("Sideways walkable glass collider missing");
     facts.Add("Room_B original glass "+glass.name+" centre="+V(glass.bounds.center)+" size="+V(glass.bounds.size));
     Shot(dir,"03_Shaft",b,new Vector3(-.35f,1.82f,-5.20f),new Vector3(-1.67f,1.85f,3.70f),Vector3.right,58);
    }
    facts.Add(level+" collider records "+lines.Length);
   }
   File.WriteAllLines(Path.Combine(dir,"GeometryQA.txt"),facts);EditorApplication.Exit(0);
  }catch(Exception e){Debug.LogException(e);EditorApplication.Exit(1);}
 }
}
