using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityR09LightTurn {
  const string Dir="Assets/ModelCityQ09/";
  static Vector3 V(float a,float b,float c)=>new Vector3(a,b,c);
  static Color ColorHex(string h){if(!ColorUtility.TryParseHtmlString("#"+h,out var c))throw new Exception(h);return c;}
  static void Demand(bool b,string t){if(!b)throw new Exception(t);}
  static Transform Find(Transform p,string name)=>p.GetComponentsInChildren<Transform>(true).Single(x=>x.name==name);
  static void Hide(Transform p,string name)=>Find(p,name).GetComponent<Renderer>().enabled=false;
  static Transform Root(string n,Transform p,Vector3 loc){
    var t=new GameObject(n).transform;t.SetParent(p,false);t.localPosition=loc;t.gameObject.layer=p.gameObject.layer;return t;
  }
  static Material M(string name,string hex,float gloss=.18f,float emission=0){
    var m=new Material(Shader.Find("Standard")){color=ColorHex(hex)};m.SetFloat("_Glossiness",gloss);
    if(emission>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",ColorHex(hex)*emission);}
    AssetDatabase.CreateAsset(m,Dir+"P2K "+name+".mat");return m;
  }
  static Transform Box(string n,Transform p,Vector3 v,Vector3 size,Material m){
    var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=n;g.layer=p.gameObject.layer;g.transform.SetParent(p,false);g.transform.localPosition=v;g.transform.localScale=size;
    UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());g.GetComponent<MeshRenderer>().sharedMaterial=m;return g.transform;
  }
  sealed class Geometry {
    readonly List<Vector3> pts=new();readonly List<Vector2> uv=new();readonly List<int>[] ix;
    public Geometry(int n){ix=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int k,bool doubled=true){
      int i=pts.Count;pts.AddRange(new[]{a,b,c,d});uv.AddRange(new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});ix[k].AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
      if(doubled)Q(d,c,b,a,k,false);
    }
    public Mesh Save(string n){
      var m=new Mesh{name=n};m.SetVertices(pts);m.SetUVs(0,uv);m.subMeshCount=ix.Length;
      for(int i=0;i<ix.Length;i++)m.SetTriangles(ix[i],i);m.RecalculateNormals();m.RecalculateBounds();
      AssetDatabase.CreateAsset(m,Dir+"P2K "+n+".asset");return m;
    }
  }
  static float Rim(float t){
    // Long uncut return on approach, short clean plunge, an open low shelf, rising heel.
    if(t<.30f)return .99f-.022f*t/.30f;
    if(t<.52f)return Mathf.Lerp(.968f,.237f,Mathf.SmoothStep(0,1,(t-.30f)/.22f));
    if(t<.82f)return Mathf.Lerp(.237f,.324f,Mathf.SmoothStep(0,1,(t-.52f)/.30f));
    return Mathf.Lerp(.324f,.99f,Mathf.SmoothStep(0,1,(t-.82f)/.18f));
  }
  static Mesh Profile(){
    var g=new Geometry(4);float[] z={-.5f,-.39f,-.18f,.10f,.38f,.50f};int[] m={1,2,1,3,1};
    for(int i=0;i<100;i++){
      float x=i/100f,y=(i+1)/100f,a=Rim(x),b=Rim(y);
      g.Q(V(x,0,z[0]),V(y,0,z[0]),V(y,b,z[0]),V(x,a,z[0]),0);
      g.Q(V(x,a,z[5]),V(y,b,z[5]),V(y,0,z[5]),V(x,0,z[5]),0);
      for(int j=0;j<5;j++)g.Q(V(x,a,z[j]),V(y,b,z[j]),V(y,b,z[j+1]),V(x,a,z[j+1]),m[j]);
      g.Q(V(x,a-.017f,z[0]-.001f),V(y,b-.017f,z[0]-.001f),V(y,b,z[0]-.001f),V(x,a,z[0]-.001f),3);
    }
    foreach(float x in new[]{0f,1f})g.Q(V(x,0,-.5f),V(x,0,.5f),V(x,Rim(x),.5f),V(x,Rim(x),-.5f),2);
    return g.Save("left card shared entry with a long return and a low opening");
  }
  static void Rig(string n,Transform parent,Vector3 from,Vector3 to,string color,float intensity,float radius,float width,float inner,int layers){
    var t=Root(n,parent,from);t.rotation=Quaternion.LookRotation(to-from);
    var l=t.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.intensity=intensity;l.range=radius;l.color=ColorHex(color);l.spotAngle=width;l.innerSpotAngle=inner;l.cullingMask=layers;
    l.shadows=LightShadows.None;
  }
  static string Seal(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.transform.rotation:F6}|{c.bounds.min:F5}|{c.bounds.max:F5}");
  public static void Prepare(){
    var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try{
      var sc=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=sc.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityQ056>(true)).Single();
      var q=l.cargo;
      var p2j=Find(q.transform,"P2J / the binding of R09");
      var desk=Find(p2j,"Workshop glimpsed through the actual cut");var inRoom=Find(p2j,"Card at walking scale");
      var profile=Find(inRoom,"Full-sized relief cut in the left hand card");var mini=Find(q.shell,"Die cut at the left long side of the only model");
      var clip=Find(inRoom,"Wire clip that holds the far leaf of this room");var smallClip=Find(q.shell,"Actual folded jaw on the traveling model");
      var p2i=Find(q.transform,"P2I / one recognisable room at every scale");
      Physics.SyncTransforms();var old=sc.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
      var data=Root("P2K / light at the page turn",inRoom,Vector3.zero);var far=Root("One desk with actual side-light and frame depth",desk,Vector3.zero);
      var concrete=M("quiet warm shadow on the return","727a69",.15f,.108f);
      var white=M("card in reflected daylight","d5c79d",.16f,.14f);
      var inner=M("dark compressed cut at the passage","3b5351",.16f,.085f);
      var clay=M("fawn beneath reclaimed window","b49b76",.14f,.20f);
      var brush=M("small ash recessed field","756a4a",.20f,.20f);
      var pale=M("warm tall glass - matte","ecd5a3",.12f,.35f);
      var shadow=M("back from the first jamb","707f74",.17f,.12f);
      var drawn=M("night blue graphite hatch","4e6365",.2f,.17f);
      var mint=M("paper proof pastel green","a9b4a2",.16f,.17f);
      var cream=M("paper proof creamy stock","e4cf9f",.19f,.22f);
      profile.GetComponent<MeshFilter>().sharedMesh=mini.GetComponent<MeshFilter>().sharedMesh=Profile();
      float t=.258f;
      clip.localPosition=V(151.90f+8.12f*t,6.35f+2.55f*Rim(t)-.08f,61.36f);
      clip.localScale=Vector3.one*.78f;clip.localRotation=Quaternion.Euler(0,-7,-4);
      smallClip.localPosition=V(-.44f,-.31f+.68f*Rim(t)-.024f,-.39f+.86f*t);
      smallClip.localScale=Vector3.one*.177f;smallClip.localRotation=Quaternion.Euler(0,-97,-4);
      Demand(clip.GetComponent<MeshFilter>().sharedMesh==smallClip.GetComponent<MeshFilter>().sharedMesh,"same real miniature and large clip");
      // Splayed entry return: compresses the first three metres, catching a warm seam where the low section starts.
      // All new faces on or outside the unchanged card/ceiling boundary.
      var cheek=new Geometry(3);
      var a=V(152.02f,8.92f,61.18f);var b=V(154.23f,8.89f,61.18f);var c=V(154.60f,9.28f,61.92f);var d=V(151.96f,9.47f,61.92f);
      cheek.Q(a,b,c,d,0);cheek.Q(a+V(0,.14f,0),b+V(0,.14f,0),c+V(0,.14f,0),d+V(0,.14f,0),1);
      cheek.Q(a,b,b+V(0,.14f,0),a+V(0,.14f,0),2);cheek.Q(b,c,c+V(0,.14f,0),b+V(0,.14f,0),1);
      var head=Root("Sloping cover ends before the lit paper falls away",data,Vector3.zero);
      head.gameObject.AddComponent<MeshFilter>().sharedMesh=cheek.Save("splayed card header caught by the worktable light");
      head.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{concrete,white,inner};
      Hide(inRoom,"One timber plate is supported by the entire intact side wall");
      Hide(inRoom,"Ivory lower face of the card hood and its far return");
      Box("Quiet single folded canopy on the side without a cut",data,V(156.02f,9.38f,58.77f),V(8.12f,.18f,2.12f),shadow).localRotation=Quaternion.Euler(5,0,0);
      Box("Light lip ends at the moment the physical wall opens",data,V(153.12f,9.08f,60.77f),V(2.46f,.13f,.31f),white);
      // Remove P2J's low scattered glazing clips; three unobtrusive retaining tabs follow the true rim.
      foreach(var t0 in inRoom.GetComponentsInChildren<Transform>(true).Where(k=>k.name=="Shallow bronze cleat let into the plywood cut"))t0.GetComponent<MeshRenderer>().enabled=false;
      foreach(float x in new[]{154.84f,157.55f,159.66f})
        Box("Thin folded tab at true between-paper joint",data,V(x,6.37f+2.55f*Rim((x-151.9f)/8.12f),61.325f),V(.091f,.038f,.214f),inner);
      // The view establishes two depths of windows and one unbroken working surface, no stand-alone feature panel.
      foreach(string n in new[]{"Broad opaline workshop daylight","East clerestory diffuses the rim behind the clip","Far desk returns below the actual east glazing","Upper sash crossing the tall glazed panes"})Hide(desk,n);
      foreach(var t0 in desk.GetComponentsInChildren<Transform>(true).Where(k=>k.name=="Workshop sash fixed to distant wall"||k.name=="Depth between east sash and ground glass"))t0.GetComponent<MeshRenderer>().enabled=false;
      Box("Deep east wall below the sidelight at the second depth",far,V(163.22f,7.05f,65.4f),V(.42f,1.84f,7.54f),clay);
      Box("Far revealed window then another layer of the warm wall behind",far,V(164.30f,9.46f,64.95f),V(.28f,3.04f,7.1f),shadow);
      Box("A shallow light well with warm glass",far,V(164.12f,9.36f,65.30f),V(.16f,2.55f,5.05f),pale);
      Box("Sidelight head, thickness clearly supported",far,V(163.34f,10.53f,65.39f),V(.81f,.33f,7.24f),white);
      Box("Side-window lower bevel",far,V(163.25f,7.99f,65.40f),V(.79f,.17f,7.17f),brush);
      foreach(float z in new[]{62.31f,66.47f,68.71f})Box("Wall returns at the nearer side of the reveal",far,V(163.66f,9.17f,z),V(.88f,2.31f,.29f),clay);
      Box("Distance of the wall behind the wide workspace window",far,V(156.75f,9.37f,68.94f),V(10.30f,2.42f,.21f),shadow);
      Box("Warm sky visible around the frame, set back by nearly one metre",far,V(156.77f,9.53f,68.80f),V(9.32f,1.96f,.11f),pale);
      Box("Broad window reveal top",far,V(156.75f,10.54f,68.67f),V(10.42f,.36f,.66f),white);
      Box("Broad window reveal lower",far,V(156.75f,8.47f,68.66f),V(10.42f,.37f,.67f),brush);
      foreach(float x in new[]{151.88f,161.62f})Box("Thick lime joint by the window opening",far,V(x,9.51f,68.67f),V(.52f,1.83f,.67f),clay);
      foreach(float x in new[]{155.13f,158.84f})Box("Two vertical shadows from a recessed set-back window bar",far,V(x,9.56f,68.72f),V(.126f,2.04f,.152f),brush);
      Box("Dull ash base of the painting-shop wall",far,V(156.85f,7.01f,68.91f),V(10.51f,.25f,.34f),concrete);
      // One sunlit piece of marked proof paper is pinched under the pencil. Repeated marks belong to it, not to UI.
      Find(desk,"Blue drafting pencil resting on the rolled plan").SetLocalPositionAndRotation(V(158.22f,6.55f,63.49f),Quaternion.Euler(0,-15,0));
      Find(desk,"The blueprint curling away from a drawn line").SetLocalPositionAndRotation(V(156.60f,6.32f,65.48f),Quaternion.Euler(0,-34,-3));
      var page=Root("The working proof directly below the graphite tip",far,V(155.66f,6.388f,63.93f));
      page.localRotation=Quaternion.Euler(0,12,0);
      Box("Soft shadow at the raised edge of the proof",page,V(.062f,-.006f,.063f),V(4.06f,.016f,2.16f),brush);
      Box("Large marked sheet left on the desk",page,V(0,.012f,0),V(3.94f,.033f,2.09f),mint);
      var path=new Geometry(2);
      void Stroke(float x,float z,float x1,float z1,float width,int mat){
         var i=V(x,.035f,z);var j=V(x1,.035f,z1);var v=Vector3.Cross(j-i,Vector3.up).normalized*width*.5f;
         path.Q(i-v,j-v,j+v,i+v,mat);
      }
      var section=new[]{(-1.65f,.65f),(-1.65f,-.69f),(1.64f,-.69f),(1.64f,.65f),(1.11f,.65f),(.69f,.10f),(.0f,.10f),(-.48f,.14f),(-.86f,.65f),(-1.65f,.65f)};
      for(int i=1;i<section.Length;i++)Stroke(section[i-1].Item1,section[i-1].Item2,section[i].Item1,section[i].Item2,.039f,0);
      for(int i=0;i<8;i++){float x=-1.5f+i*.39f;Stroke(x,-.915f,x,-.816f,.022f,0);}
      Stroke(-1.49f,-.865f,1.55f,-.865f,.015f,0);Stroke(-1.2f,.80f,1.53f,.8f,.012f,1);
      var plan=Root("True section strokes, no lettering or HUD",page,Vector3.zero);
      plan.gameObject.AddComponent<MeshFilter>().sharedMesh=path.Save("workbench section lines following the R09 scoop");
      plan.gameObject.AddComponent<MeshRenderer>().sharedMaterials=new[]{drawn,cream};
      // Shade first, then daylight over the reveal. Keep interior and desk lights local.
      Find(inRoom,"Warm bounce into the leaf and far door").GetComponent<Light>().intensity=.88f;
      Rig("Cool fallback on the turned card",data,V(153.29f,8.69f,60.88f),V(152.48f,7.61f,59.25f),"b7d8e2",.66f,3.95f,78,45,1);
      Rig("Raking amber from the high right side on the proof",far,V(160.20f,9.88f,68.16f),V(156.65f,6.30f,63.78f),"fff0ce",1.92f,11.0f,49,26,1<<26);
      Rig("Warm light reflects off the white paper into the window rim",data,V(159.49f,8.45f,62.89f),V(156.5f,7.11f,60.06f),"f4d8a3",1.41f,6.0f,66,39,1);
      Rig("Warm leaf reflects without bleaching the dark frame",data,V(158.93f,8.16f,60.77f),V(160.04f,7.6f,59.54f),"ffe2b0",.92f,4.8f,54,28,1);
      Physics.SyncTransforms();var updated=sc.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
      Demand(old.SequenceEqual(updated),"existing collision moved from P2J");
      Demand(profile.GetComponent<MeshFilter>().sharedMesh==mini.GetComponent<MeshFilter>().sharedMesh,"two section meshes diverged");
      Demand(data.GetComponentsInChildren<Renderer>(true).All(m=>m.sharedMaterials.All(k=>k&&k.name!="Default-Material")),"missing material in candidate");
      EditorSceneManager.MarkSceneDirty(sc);Demand(EditorSceneManager.SaveScene(sc),"save failed");
      PlayerSettings.bundleVersion="0.47.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p2k-seal.txt"),$"{old.Length} collider signatures exactly unchanged. Same scalloped side mesh and same clip in miniature/occupied R09. No movement, save, hint, lens or camera changes in ordinary play. The view adds only render geometry and local light.\n");
      EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p2k-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(79);}
  }
}
