// Place in Assets/Editor of a disposable project copy, not in the source project.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NullSpace.EditorTools;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using Object=UnityEngine.Object;

public static class VisualAssetReview {
 const string Root = "Assets/VisualAssetReview";
 static readonly Dictionary<string,Vector3> sizes=new Dictionary<string,Vector3>();
 static readonly List<string> facts=new List<string>();
 static string V(Vector3 x)=>x.ToString("F4");
 static Bounds BoundsOf(GameObject go){
  var rr=go.GetComponentsInChildren<Renderer>();
  if(rr.Length==0)throw new Exception("Missing renderers "+go.name);
  Bounds b=rr[0].bounds;
  foreach(var r in rr.Skip(1))b.Encapsulate(r.bounds);
  return b;
 }
 static GameObject Place(string name,Vector3 position,float yaw=0,float scale=1){
  var model=AssetDatabase.LoadAssetAtPath<GameObject>(Root+"/"+name+".fbx");
  if(!model)throw new Exception("Missing FBX "+name);
  var o=(GameObject)PrefabUtility.InstantiatePrefab(model);
  if(o.GetComponentsInChildren<Collider>(true).Length!=0)throw new Exception("Collider imported with a visual asset");
  var b=BoundsOf(o);
  if((b.size-sizes[name]).magnitude>.015f)throw new Exception(name+" imported at "+V(b.size)+" expected "+V(sizes[name]));
  // All wayfinding origins are on the wall; orient the face toward local +Z.
  if(name.StartsWith("SM_NSW_") && b.center.z<0)yaw+=180;
  o.transform.SetPositionAndRotation(position,Quaternion.Euler(0,yaw,0));
  // Match the production placement rule; do not mask non-unit FBX root transforms.
  o.transform.localScale=Vector3.one*scale;
  var unrotated=o.transform.rotation;
  o.transform.rotation=Quaternion.identity;
  var placed=BoundsOf(o).size;
  if ((placed-sizes[name]*scale).magnitude>.005f)
      throw new Exception(name+" metre-scale changed when placed: "+V(placed));
  o.transform.rotation=unrotated;
  facts.Add($"{name} world {V(position)} size {V(BoundsOf(o).size)}");
  return o;
 }
 static string Colliders(){
  return string.Join("\n",Object.FindObjectsByType<Collider>(FindObjectsInactive.Include,FindObjectsSortMode.None)
   .Select(c=>$"{c.name}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{V(c.transform.position)}|{V(c.bounds.size)}|{V(c.transform.rotation.eulerAngles)}")
   .OrderBy(s=>s,StringComparer.Ordinal));
 }
 static void Shot(string file,Vector3 p,Vector3 t,float fov,float far=190){
  var go=new GameObject("Review Camera");var c=go.AddComponent<Camera>();
  c.enabled=false;c.fieldOfView=fov;c.farClipPlane=far;c.nearClipPlane=.03f;
  c.GetUniversalAdditionalCameraData().renderPostProcessing=true;
  c.transform.SetPositionAndRotation(p,Quaternion.LookRotation(t-p,Vector3.up));
  const int w=1450,h=900;
  var rt=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
  var old=RenderTexture.active;c.targetTexture=rt;
  c.Render();c.Render();RenderTexture.active=rt;
  var tex=new Texture2D(w,h,TextureFormat.RGB24,false);
  tex.ReadPixels(new Rect(0,0,w,h),0,0);tex.Apply();
  File.WriteAllBytes(file,tex.EncodeToPNG());RenderTexture.active=old;c.targetTexture=null;rt.Release();
  Object.DestroyImmediate(rt);Object.DestroyImmediate(tex);Object.DestroyImmediate(go);
 }
 static void Verify(string name,string old){
  var after=Colliders();if(after!=old)throw new Exception("Collision records changed in "+name);
  facts.Add(name+": unchanged collider records "+old.Split('\n').Length);
 }
 static void Load(string name)=>EditorSceneManager.OpenScene(LevelSceneGenerator.GenerateOne(name));
 public static void Run(){
  try {
   string output=Environment.GetEnvironmentVariable("VISUAL_REVIEW_OUT");Directory.CreateDirectory(output);
   var nat=JObject.Parse(File.ReadAllText(Root+"/NatureQA.json"));
   foreach(var p in nat.Properties()){
    var a=p.Value["bounds_m"];sizes[p.Name]=new Vector3((float)a[1][0]-(float)a[0][0],(float)a[1][2]-(float)a[0][2],(float)a[1][1]-(float)a[0][1]);
   }
   foreach(var p in JObject.Parse(File.ReadAllText(Root+"/WayfindingQA.json")).Properties()){
    var a=p.Value["dimensions_WDH_m"];sizes[p.Name]=new Vector3((float)a[0],(float)a[2],(float)a[1]);
   }
   Load("Level_C6_SnowInn");
   var old=Colliders();
   // Review in the existing exterior yard, avoiding its central gate / floor puzzle.
   Shot(Path.Combine(output,"C6_Nature_Before.png"),new Vector3(-3,1.84f,-8),new Vector3(3.0f,1.7f,3.6f),53,220);
   Place("SM_SIN_Pine_Courtyard",new Vector3(7.0f,.02f,3.9f),14,.79f);
   Place("SM_SIN_Pine_Windward",new Vector3(8.11f,.02f,6.65f),71,.80f);
   Place("SM_SIN_Rock_Layered",new Vector3(7.2f,.01f,5.2f),24,.66f);
   Place("SM_SIN_Rock_Talus",new Vector3(6.65f,.01f,6.42f),15,.78f);
   Place("SM_SIN_Pine_Backline",new Vector3(13.5f,-.10f,14.2f),10,.86f);
   Place("SM_SIN_Massif_Ridge",new Vector3(56,-5,103),168,1.02f);
   Place("SM_SIN_Massif_Double",new Vector3(-45,-5,123),205,1.02f);
   Verify("Level_C6_SnowInn",old);
   Shot(Path.Combine(output,"C6_Nature_After.png"),new Vector3(-3,1.84f,-8),new Vector3(3.0f,1.7f,3.6f),53,220);
   Load("Level_01_Entry");
   old=Colliders();
   // Room A is x=-2.5 ±2.0 m; west wall is unbroken. Match the wall's inward normal.
   Vector3 camera=new Vector3(-1.45f,1.78f,-4.72f), aim=new Vector3(-4.34f,1.98f,.75f);
   Shot(Path.Combine(output,"C1_Detail_Before.png"),camera,aim,59);
   Place("SM_NSW_ArtV2_RecessedWallLamp",new Vector3(-4.48f,2.79f,.72f),90);
   Place("SM_NSW_ArtV2_ReturnVent",new Vector3(-4.48f,2.85f,2.15f),90);
   Place("SM_NSW_ArtV2_ServiceConduit",new Vector3(-4.48f,3.38f,.76f),90);
   var seam=Place("SM_NSW_ArtV2_FloorJoint",new Vector3(-3.55f,.005f,.05f),0);
   var positive=BoundsOf(seam).center.z>=seam.transform.position.z;
   seam.transform.rotation=Quaternion.Euler(positive?-90:90,0,0);
   var plaque=Place("SM_NSW_C1_ArchitecturalPlate",new Vector3(-4.48f,1.62f,.72f),90);
   var title=new GameObject("Review label (visual only)");
   title.transform.SetPositionAndRotation(new Vector3(-4.421f,1.63f,.72f),Quaternion.Euler(0,270,0));
   var txt=title.AddComponent<TextMesh>();txt.text="GALLERY A";txt.fontSize=64;txt.characterSize=.031f;
   txt.anchor=TextAnchor.MiddleCenter;txt.alignment=TextAlignment.Center;txt.color=new Color(.10f,.14f,.22f);
   Verify("Level_01_Entry",old);
   Shot(Path.Combine(output,"C1_Detail_After.png"),camera,aim,59);
   foreach(var name in sizes.Keys.OrderBy(x=>x)){var tmp=Place(name,new Vector3(0,1000,0));Object.DestroyImmediate(tmp);}
   File.WriteAllLines(Path.Combine(output,"Unity_Import_and_Collision_QA.txt"),facts);
   EditorApplication.Exit(0);
  } catch(Exception e) {Debug.LogException(e);EditorApplication.Exit(1);}
 }
}
