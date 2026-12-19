using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityNorthPaperReveal {
  const string D="Assets/ModelCityQ07/";
  static Vector3 V(float a,float b,float c)=>new Vector3(a,b,c);
  static Color H(string hex){ if(!ColorUtility.TryParseHtmlString("#"+hex,out var c))throw new Exception(hex);return c; }
  static void Need(bool b,string n){if(!b)throw new Exception(n);}
  static Transform F(Transform p,string n)=>p.GetComponentsInChildren<Transform>(true).Single(t=>t.name==n);
  static Transform G(string n,Transform p,Vector3 loc){
    var t=new GameObject(n).transform;t.SetParent(p,false);t.localPosition=loc;t.gameObject.layer=p.gameObject.layer;return t;
  }
  static Material M(string n,string hex,float em=.10f,float sheen=.15f,Texture2D tex=null){
    var m=new Material(Shader.Find("Standard")){color=H(hex),mainTexture=tex};m.SetFloat("_Glossiness",sheen);
    if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*em);}
    AssetDatabase.CreateAsset(m,D+"P2N "+n+".mat");return m;
  }
  static Transform B(string n,Transform p,Vector3 loc,Vector3 dim,Material m){
    var t=GameObject.CreatePrimitive(PrimitiveType.Cube);t.name=n;t.layer=p.gameObject.layer;t.transform.SetParent(p,false);t.transform.localPosition=loc;t.transform.localScale=dim;
    UnityEngine.Object.DestroyImmediate(t.GetComponent<Collider>());t.GetComponent<MeshRenderer>().sharedMaterial=m;return t.transform;
  }
  static void Skin(Transform t,Material m){var r=t.GetComponent<MeshRenderer>();Need(r,"missing rendered leaf for "+t.name);r.sharedMaterial=m;}
  static void RemoveLeaf(Transform t){Need(!t.GetComponent<Collider>(),"remove visible duplicate only");t.GetComponent<MeshRenderer>().enabled=false;}
  static string C(Collider r)=>FormattableString.Invariant($"{r.GetInstanceID()}|{r.name}|{r.GetType().Name}|{r.enabled}|{r.isTrigger}|{r.gameObject.activeInHierarchy}|{r.gameObject.layer}|{r.transform.rotation:F6}|{r.bounds.min:F5}|{r.bounds.max:F5}");
  static Texture2D Fibre(){
    var t=new Texture2D(512,384,TextureFormat.RGB24,true,false){name="Planed wide card, subtle fibre only",filterMode=FilterMode.Trilinear,anisoLevel=8};
    var a=new Color[512*384];
    for(int y=0;y<384;y++)for(int x=0;x<512;x++){
      float u=x/511f,v=y/383f;
      float f=.67f+.18f*Mathf.PerlinNoise(u*10.7f+24,v*64.2f)+.09f*Mathf.PerlinNoise(u*67f,v*112.68f)+.075f*Mathf.PerlinNoise(u*8.7f,v*19.2f);
      a[y*512+x]=new Color(f,f,f);
    }
    t.SetPixels(a);t.Apply(true);AssetDatabase.CreateAsset(t,D+"P2N planed dense mounting board.asset");return t;
  }
  sealed class Geo {
    readonly List<Vector3> pt=new();readonly List<Vector2> uv=new();readonly List<int>[] t={new(),new(),new(),new(),new()};
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,bool both=true){
       int k=pt.Count;pt.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
       t[m].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});if(both)Q(d,c,b,a,m,false);
    }
    public Mesh Save(string n){
       var mesh=new Mesh{name=n};mesh.SetVertices(pt);mesh.SetUVs(0,uv);mesh.subMeshCount=t.Length;
       for(int i=0;i<t.Length;i++)mesh.SetTriangles(t[i],i);
       mesh.RecalculateNormals();mesh.RecalculateBounds();AssetDatabase.CreateAsset(mesh,D+"P2N "+n+".asset");return mesh;
    }
  }
  static Vector2[] Corners(float x,float y,float k,float lowerOffset,float upperOffset)=>new[]{
    new Vector2(-x+k,-y+lowerOffset),new Vector2(x-k,-y),new Vector2(x,-y+k),
    new Vector2(x,y-k),new Vector2(x-k,y),new Vector2(-x+k,y+upperOffset),
    new Vector2(-x,y-k+upperOffset),new Vector2(-x,-y+k+lowerOffset)};
  static void Bevel(Transform at,Material[] mats){
    // A single sectional window lintel is built like a real model mount with splayed edges and live glass behind it.
    // Inner ring never enters the active ±1.07 x ±.93 plane. Each successive offset is a physical lamination.
    var mesh=new Geo();
    var depths=new[]{.036f,.075f,.118f,.174f,.244f,.296f};
    var section=new[]{
      Corners(1.084f,.943f,.041f,0,0),Corners(1.106f,.961f,.048f,0,.0f),
      Corners(1.143f,.990f,.056f,-.0f,.012f),Corners(1.201f,1.018f,.069f,-.009f,.022f),
      Corners(1.246f,1.074f,.078f,-.027f,.058f),Corners(1.302f,1.132f,.104f,-.027f,.072f)};
    int[] skins={3,1,2,1,0};
    for(int ring=0;ring<section.Length-1;ring++){
      var a=section[ring];var b=section[ring+1];
      for(int i=0;i<a.Length;i++){
        int j=(i+1)%a.Length;float z=depths[ring],w=depths[ring+1];
        mesh.Q(V(a[i].x,a[i].y,z),V(a[j].x,a[j].y,z),V(b[j].x,b[j].y,w),V(b[i].x,b[i].y,w),skins[ring]);
      }
    }
    for(int i=0;i<8;i++){
      int j=(i+1)%8;var a=section[5][i];var b=section[5][j];
      mesh.Q(V(a.x,a.y,depths[5]),V(b.x,b.y,depths[5]),V(b.x,b.y,-.12f),V(a.x,a.y,-.12f),4);
    }
    var t=G("Five actual plies form one asymmetric portal in front of the silver",at,Vector3.zero);
    t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh.Save("the silver aperture through five paper plies");
    t.gameObject.AddComponent<MeshRenderer>().sharedMaterials=mats;
  }
  public static void Prepare(){
   string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
   try{
    var s=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
    var l=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();var q=l.northGallery;
    var mirror=q.GetComponentInChildren<NorthInspectionGlass>(true);
    Need(mirror&&mirror.Source==l.Eyes,"start from delivered P2M with real optics");
    var bay=F(q.transform,"P2M / silvered inspection bay on the existing far landing");
    var plate=mirror.transform.parent;
    Physics.SyncTransforms();var prior=s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(C).ToArray();
    var root=G("P2N / the side-cut carries the daylight on the far landing",q.transform,Vector3.zero);
    var fiber=Fibre();
    var warmPlane=M("large step formed from warm gray card","bca888",.14f,.18f,fiber);
    var paper=M("unvarnished dry ash in the cut","c5af88",.18f,.15f,fiber);
    var dark=M("compressed blue green wove face","3f5352",.092f,.14f,fiber);
    var inner=M("quiet oil darkens roof and resting jamb","535b57",.07f,.15f,fiber);
    var nickel=M("tarnished nickel reveals the actual edge of the glass","686d62",.12f,.32f);
    var wood=M("wood at the two turning faces","776d56",.11f,.16f,fiber);
    var oxide=M("oxide brick at the distant leaf, remains recognisable","75483d",.12f,.17f,fiber);
    var cement=M("near snow warm light, hidden coating in the high cut","d5bf98",.18f,.14f,fiber);
    var ink=M("blue of the real bridge in the skylight","2e5774",.15f,.21f);
    // One quiet far aperture, not two lit ornaments and a separate sign.
    foreach(string n in new[]{"Far soft-cut mineral inner arch","Thin brass inset under the distant arch"})RemoveLeaf(F(q.transform,n));
    Skin(F(q.transform,"Second staggered arch lights the far aperture"),inner);
    foreach(var t in q.transform.GetComponentsInChildren<Transform>(true).Where(o=>o.name=="Hewn plaster springs to the bearing around the frame"||o.name=="Metal dado meets the solid upright at actual standing height"))RemoveLeaf(t);
    foreach(var n in new[]{"Open roof header keeps the high west window readable","Top ash cap over the far retained opening"})Skin(F(q.transform,n),inner);
    RemoveLeaf(F(q.transform,"Far overhead appears once and does not compete with the red threshold"));
    Skin(q.sideGate,oxide);
    Skin(F(q.transform,"Q08 isolated greybox terminus behind G1S"),dark);
    Skin(F(q.transform,"Back display below later Q10 door-frame sample"),dark);
    // Keep the Q10 sample's actual mesh and pigment. The return gets a real low hood over it;
    // the short clay witness remains visible at eye level without becoming a second lit portal.
    B("Left hood over the real exhibit witness, entirely outside the crossing line",root,V(122.7f,10.83f,79.75f),V(1.12f,.21f,1.63f),inner).localRotation=Quaternion.Euler(-8,0,0);
    B("The return side thickness supports the left hood above the plinth",root,V(122.24f,10.12f,79.88f),V(.13f,1.17f,.98f),dark);
    B("Quiet ash fills the corner below the real round opening",root,V(122.84f,9.43f,81.36f),V(.74f,1.99f,.17f),inner);
    var txt=F(q.transform,"EAST WINDOW printed on the real copper plate, never floating").GetComponent<TextMesh>();
    txt.characterSize=.023f;txt.color=H("b4a788");
    Skin(F(q.transform,"Recessed physical east-window plate under the actual red lintel"),inner);
    // The foreground doesn't fake a shortcut: the original east-side post volumes still have visible supports.
    foreach(var f in q.transform.GetComponentsInChildren<Transform>(true).Where(x=>x.name=="High opening end columns"&&x.position.x>125.4f&&x.position.z>74.8f))Skin(f,wood);
    foreach(var f in bay.GetComponentsInChildren<Transform>(true).Where(x=>x.name.StartsWith("Narrow horizontal nickel clamp")||x.name.StartsWith("Thin side seam")))RemoveLeaf(f);
    Skin(F(bay,"Light shelf sits under the real high lining"),inner);
    Skin(F(bay,"Recessed east fascia blocks background glare only"),dark);
    Skin(F(bay,"Tall solid return beyond the viewing station"),warmPlane);
    B("Solid laminated footing returns under the deep right paper aperture",root,V(125.78f,8.67f,77.64f),V(.30f,.48f,3.75f),dark);
    Bevel(plate,new[]{warmPlane,paper,wood,nickel,dark});
    var face=G("A separate diagonal facing feeds into the actual inspection mount",root,V(126.50f,9.90f,75.93f));
    face.rotation=Quaternion.Euler(0,-11,0);
    B("Wide warm paper return sits outside the actual east railing",face,V(.01f,.03f,-.25f),V(.53f,2.68f,.85f),warmPlane);
    B("Visible compressed backing carries the angle",face,V(.082f,.02f,-.64f),V(.56f,2.64f,.041f),wood);
    B("Overlapping upper sheet turns down towards the actual glass",face,V(.03f,1.24f,.32f),V(.58f,.18f,1.65f),cement).localRotation=Quaternion.Euler(-7,0,0);
    B("Lit fascia at the outer edge above the walk",root,V(125.93f,11.15f,77.16f),V(.36f,.19f,3.65f),warmPlane);
    // The same beam and worktable are still physical. Improve the contrast on the small lit tabletop,
    // then leave the sheets near it dark rather than adding a floating caption or making the beam grow.
    Skin(F(q.scaleBeam,"Mini blue beam"),ink);Skin(q.bridge.transform,ink);
    var desk=q.scaleBeam.parent;
    var reflected=F(q.transform,"P2L / the restored worktable in the north gallery");
    Skin(F(reflected,"Clear warm sheet behind the single blue bridge"),paper);
    Skin(F(desk,"Section model lower wall"),paper);
    var l1=F(q.transform,"L1 / exterior museum and table");
    Skin(F(l1,"L1 far wall behind the paired frame"),inner);
    var down=F(q.transform,"P2G / one north lightwell");
    foreach(string n in new[]{"Top of observation opening is on original wall plane","Warm end left under the deep window opening","Warm end right avoids the lower working red door"})Skin(F(down,n),warmPlane);
    Skin(F(down,"Single low window plinth under open table view"),dark);
    // A warm pale bed outlines where genuine moving timber was pushed, with a bevel kept below surface.
    float x0=desk.position.x,y0=desk.position.y,z0=desk.position.z;
    B("The edge of the paper model face returns into its workbench",root,V(x0,y0+.968f,z0+.12f),V(2.28f,.079f,1.41f),paper);
    var spot=F(reflected,"Light falls past the dark return onto the actual table").GetComponent<Light>();
    spot.intensity=1.85f;
    var skim=F(bay,"Bright side of the angled jamb, not a camera-facing image").GetComponent<Light>();
    skim.intensity=1.06f;
    Physics.SyncTransforms();
    Need(prior.SequenceEqual(s.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(C)),"any physics change is outside this pass");
    Need(mirror.Source==l.Eyes&&Mathf.Abs(l.Eyes.fieldOfView-64)<.01f,"unchanged lens and same live plane");
    EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"candidate save failed");
    PlayerSettings.bundleVersion="0.50.0";AssetDatabase.SaveAssets();
    File.WriteAllText(Path.Combine(qa,"p2n-seal.txt"),$"{prior.Length} identical collisions. Removed duplicated decorative arches but preserved the original far gate, its label game object, route and physical frames. Added actual folded depth to the same glass. Player camera and viewing range unchanged. Same moving beam and live table reflection.\n");
    EditorApplication.Exit(0);
   }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p2n-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(86);}
  }
}
