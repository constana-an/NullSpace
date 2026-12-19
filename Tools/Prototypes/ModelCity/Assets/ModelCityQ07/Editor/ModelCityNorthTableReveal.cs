using System;
using System.Linq;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class ModelCityNorthTableReveal {
   static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
   static void Need(bool a,string s){if(!a)throw new Exception(s);}
   static Transform Get(Transform src,string n)=>src.GetComponentsInChildren<Transform>(true).Single(t=>t.name==n);
   static Color H(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
   static Material M(string n,string color,float em=.14f){
      var m=new Material(Shader.Find("Standard")){color=H(color)};m.SetFloat("_Glossiness",.18f);
      if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(color)*em);}
      AssetDatabase.CreateAsset(m,"Assets/ModelCityQ07/P2L "+n+".mat");return m;
   }
   static Transform B(string n,Transform p,Vector3 pos,Vector3 dims,Material m){
      var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(p,false);o.layer=p.gameObject.layer;o.transform.position=pos;o.transform.localScale=dims;
      UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());o.GetComponent<MeshRenderer>().sharedMaterial=m;
      return o.transform;
   }
   static string Sig(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.transform.rotation:F6}|{c.bounds.min:F5}|{c.bounds.max:F5}");
   public static void Prepare(){
     var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
     try{
       var scene=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
       var link=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();var q=link.northGallery;
       var north=Get(q.transform,"P2G / one north lightwell");
       var table=q.scaleBeam.parent;var mini=Get(q.scaleBeam,"Mini blue beam");
       Need(q.bridge.GetComponent<Collider>() && mini.GetComponent<Collider>()==null,"original live large bridge and miniature");
       Physics.SyncTransforms();var baseline=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Sig).ToArray();
       var near=new GameObject("P2L / the restored worktable in the north gallery").transform;near.SetParent(q.transform,false);
       var paper=M("stout sunlit paper shell","d4c297",.19f);
       var ash=M("backing wood in the gallery floor","9a815e",.11f);
       var shade=M("dark ash below the returning viewers","536862",.12f);
       var ink=M("thin ash lines impressed in the proof","746955",.13f);
       var blue=M("same midnight cyan at table height and walking height","315e78",.22f);
       var clay=M("far wall falls into warm pale shadow","92978a",.17f);
       // The model is the brightest small rectangle seen from the high window.
       Get(table,"Solid table top").GetComponent<MeshRenderer>().sharedMaterial=ash;
       Get(table,"Section model lower wall").GetComponent<MeshRenderer>().sharedMaterial=paper;
       foreach(var r in table.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Three real wood notches"||r.name=="Three rear seats"))
         r.sharedMaterial=shade;
       mini.GetComponent<MeshRenderer>().sharedMaterial=blue;
       q.bridge.GetComponent<MeshRenderer>().sharedMaterial=blue;
       // Bring the broad view together around a framed display below without adding traversal to the lower void.
       // A thin recessed field carries the actual moving beam; marks are cut around all three authentic positions.
       float x=table.position.x,y=table.position.y+1.123f,z=table.position.z+.09f;
       B("Clear warm sheet behind the single blue bridge",near,V(x,y,z),V(1.95f,.017f,.904f),paper);
       foreach(float offset in new[]{-.68f,0f,.68f}){
         B("Pencil entry mark beside each real notch",near,V(x+offset,y+.017f,z-.410f),V(.17f,.009f,.022f),ink);
         B("Pencil exit mark on the top drawing",near,V(x+offset,y+.017f,z+.427f),V(.17f,.009f,.022f),ink);
       }
       // One off-axis daylight shaft picks the real table rather than the measuring tape across the foreground.
       var lum=new GameObject("Light falls past the dark return onto the actual table").transform;lum.SetParent(near,false);
       lum.position=V(106.24f,9.37f,70.63f);lum.rotation=Quaternion.LookRotation(V(x,y,z)-lum.position);
       var l=lum.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.intensity=1.67f;l.range=8.4f;l.color=H("f5deb2");l.spotAngle=24;l.innerSpotAngle=13;l.cullingMask=~(1<<29);
       Get(north,"Vertical well lights the tiny original guide rail").GetComponent<Light>().intensity=.69f;
       Get(north,"Quiet plaster closes west room after the daylight curve").GetComponent<MeshRenderer>().sharedMaterial=clay;
       Get(north,"Single quietly scaled brass datum on the closest sill").GetComponent<MeshRenderer>().sharedMaterial=shade;
       Get(north,"Lime light across real exposed wall edge from the court").GetComponent<Light>().intensity=.43f;
       // At the desk sightline only, replace the opaque chest-high wall by a protective glass section.
       // This is an honest, still visible guard and the .84m collision wall retained at its exact original bounds.
       var cut=q.transform.GetComponentsInChildren<MeshRenderer>(true).Single(g=>g.name=="True low railing around the floor"&&g.transform.position.x<122.5f&&g.transform.position.z>75);
       cut.enabled=false;
       var glaze=M("clear glazing over high landing guard","aac7c0",0);
       glaze.SetFloat("_Mode",2);glaze.SetFloat("_SrcBlend",5);glaze.SetFloat("_DstBlend",10);glaze.SetFloat("_ZWrite",0);
       glaze.EnableKeyword("_ALPHABLEND_ON");glaze.renderQueue=3000;glaze.color=new Color(.57f,.70f,.68f,.07f);
       var b=cut.bounds;
       B("Actual protective glass exactly over the original wall",near,b.center,b.size*.99f,glaze);
       B("Low solid wall anchors the railing to the wood floor",near,V(122.375f,8.465f,78.37f),V(.136f,.127f,6.90f),shade);
       foreach(float t0 in new[]{75.0f,76.46f,79.49f,81.72f})
         B("Real dark post under the preserved west top rail",near,V(122.375f,8.83f,t0),V(.117f,.84f,.082f),shade);
       // The active Q08 walkable ruler remains visible, with its graduations unchanged.
       var ramp=Get(Get(link.desk.transform,"Tape measure / controlled walkable ramp"),"Only the visible inclined solid supports feet");
       var reel=Get(link.desk.transform,"Old tape housing seen from the lower board");
       ramp.GetComponent<MeshRenderer>().sharedMaterial=M("aged linen on the visible walkable ruler","82806a",.13f);
       reel.GetComponent<MeshRenderer>().sharedMaterial=shade;
       Physics.SyncTransforms();
       Need(baseline.SequenceEqual(scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Sig)),"existing collision differs");
       EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"cannot save");
       PlayerSettings.bundleVersion="0.48.0";AssetDatabase.SaveAssets();
       File.WriteAllText(Path.Combine(qa,"p2l-seal.txt"),$"{baseline.Length} identical collider signatures, only North Gallery surfaces/light and Q08 ruler render material changed. One real blue beam identity at each scale preserved.\n");
       EditorApplication.Exit(0);
     }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p2l-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(80);}
   }
}
