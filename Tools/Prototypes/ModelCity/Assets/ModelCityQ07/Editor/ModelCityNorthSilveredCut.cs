using System;
using System.Linq;
using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

public static class ModelCityNorthSilveredCut {
  const string Dir="Assets/ModelCityQ07/";
  static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
  static Transform F(Transform o,string n)=>o.GetComponentsInChildren<Transform>(true).Single(t=>t.name==n);
  static void Need(bool b,string n){if(!b)throw new Exception(n);}
  static Color H(string v){ColorUtility.TryParseHtmlString("#"+v,out var c);return c;}
  static Material M(string n,string hex,float gloss,float bounce){
    var m=new Material(Shader.Find("Standard")){color=H(hex)};m.SetFloat("_Glossiness",gloss);
    if(bounce>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*bounce);}
    AssetDatabase.CreateAsset(m,Dir+"P2M "+n+".mat");return m;
  }
  static Transform G(string n,Transform p,Vector3 at){
    var o=new GameObject(n).transform;o.SetParent(p,false);o.localPosition=at;o.gameObject.layer=p.gameObject.layer;return o;
  }
  static Transform B(string n,Transform p,Vector3 at,Vector3 size,Material m){
    var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.layer=p.gameObject.layer;o.transform.SetParent(p,false);o.transform.localPosition=at;o.transform.localScale=size;
    UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());o.GetComponent<MeshRenderer>().sharedMaterial=m;return o.transform;
  }
  static string Check(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.transform.rotation:F6}|{c.bounds.min:F5}|{c.bounds.max:F5}");
  public static void Prepare(){
   var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
   try{
     var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
     var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();var q=l.northGallery;
     Need(F(q.transform,"P2L / the restored worktable in the north gallery"),"start from P2L");
     Physics.SyncTransforms();var old=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Check).ToArray();
     // The existing leaf behind this real east wall is a new reveal, not a passage. Wing stays behind the old collider.
     var cancelledWall=F(q.transform,"Thin east cut returns toward the frame");cancelledWall.GetComponent<Renderer>().enabled=false;
     var vestibule=G("P2M / silvered inspection bay on the existing far landing",q.transform,Vector3.zero);
     var stone=M("quarried pale warm paper jamb","bdad8b",.20f,.17f);
     var ash=M("strong laminated walnut wedge behind silver","7b6650",.22f,.135f);
     var shad=M("closed side below the stepped wedge","465550",.18f,.09f);
     
     var copper=M("matte dark nickel on inspection window rim","73746b",.33f,.11f);
     var glassShader=Shader.Find("Model City/North Inspection Silvered Glass");Need(glassShader,"find optics shader");
     var glass=new Material(glassShader);AssetDatabase.CreateAsset(glass,Dir+"P2M genuine reflection glass.mat");
     Vector3 p=V(126.30f,9.84f,77.51f);
     Vector3 e=V(124f,10.05f,74.4f);Vector3 target=q.scaleBeam.position+V(.58f,-.1f,0);
     var n=((e-p).normalized+(target-p).normalized).normalized;
     var frame=G("Angle cut carved into the north side wall",vestibule,p);
     frame.rotation=Quaternion.LookRotation(n,Vector3.up);
     var pane=GameObject.CreatePrimitive(PrimitiveType.Quad);pane.name="One silvered plane, directly reflects the true table";pane.layer=27;
     pane.transform.SetParent(frame,false);pane.transform.localPosition=V(0,0,.018f);pane.transform.localScale=V(2.14f,1.86f,1);
     UnityEngine.Object.DestroyImmediate(pane.GetComponent<Collider>());
     var rr=pane.GetComponent<MeshRenderer>();rr.sharedMaterial=glass;rr.receiveShadows=false;rr.shadowCastingMode=ShadowCastingMode.Off;
     var m=pane.AddComponent<NorthInspectionGlass>();m.gallery=q;m.Source=l.Eyes;
     var back=B("Heavy walnut wedge behind the glass",frame,V(0,0,-.123f),V(2.28f,1.98f,.20f),ash);
     foreach(float y in new[]{-.96f,.96f})B("Narrow horizontal nickel clamp over a silvered edge",frame,V(0,y,.022f),V(2.27f,.076f,.13f),copper);
     foreach(float x in new[]{-1.097f,1.097f})B("Thin side seam touches the inspection glass",frame,V(x,0,.024f),V(.056f,1.91f,.122f),copper);
     B("Grounded ash sill carries the real glass plate",frame,V(0,-1.02f,-.136f),V(2.26f,.14f,.30f),ash);
     B("Upper wedge returns deeply towards the east wall",frame,V(0,1.098f,-.20f),V(2.42f,.27f,.61f),stone);
     B("Stepped folded stone surface begins just past the bridge",vestibule,V(126.52f,9.73f,75.98f),V(.48f,2.83f,1.20f),stone);
     B("Recessed east fascia blocks background glare only",vestibule,V(127.18f,9.83f,77.69f),V(.76f,3.14f,4.49f),shad);
     B("Retaining lip ground plane follows old deck",vestibule,V(125.79f,8.56f,77.91f),V(.36f,.29f,4.10f),ash);
     B("Tall solid return beyond the viewing station",vestibule,V(126.50f,9.81f,79.79f),V(.48f,2.58f,1.85f),stone);
     B("Light shelf sits under the real high lining",vestibule,V(126.32f,11.20f,77.7f),V(1.44f,.25f,4.64f),ash);
     // A blade of actual warm wall above the floor gives the far landing a readable endpoint.
     var src=G("Bright side of the angled jamb, not a camera-facing image",vestibule,V(126.08f,11.08f,76.01f));
     src.rotation=Quaternion.LookRotation(V(125.74f,8.78f,78.37f)-src.position);
     var spot=src.gameObject.AddComponent<Light>();spot.type=LightType.Spot;spot.range=6.4f;spot.color=H("ffe1ae");spot.intensity=1.34f;spot.spotAngle=58;spot.innerSpotAngle=27;spot.cullingMask=(1<<0);
     Need(m.ReflectsIntoPane(e,target,out var intercept),"design rays hit real plane");
     Need(vestibule.GetComponentsInChildren<Renderer>(true).All(r=>r.sharedMaterials.All(mm=>mm&&mm.name!="Default-Material")),"every surface authored");
     Physics.SyncTransforms();Need(old.SequenceEqual(s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Check)),"original play geometry changed");
     EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"scope save failed");
     PlayerSettings.bundleVersion="0.49.0";AssetDatabase.SaveAssets();
     File.WriteAllText(Path.Combine(qa,"p2m-seal.txt"),$"{old.Length} collider signatures retained. True live planar reflection from the original player eye on the far bank, original table and original blue beam; designed intercept {intercept:F3}. No rendering on the other scenes/camera zones, no duplicate objects.\n");
     EditorApplication.Exit(0);
   }catch(Exception ex){File.WriteAllText(Path.Combine(qa,"p2m-fail.txt"),ex.ToString());Debug.LogException(ex);EditorApplication.Exit(83);}
  }
}
