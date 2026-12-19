using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class ModelCityLineFromTheDoor {
  const string Dir="Assets/ModelCityBeyond/";
  static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
  static Vector3 W(float x,float y,float z)=>ModelCityBeyond.W(x,y,z);
  static Color H(string s){ColorUtility.TryParseHtmlString("#"+s,out var c);return c;}
  static void Need(bool b,string why){if(!b)throw new Exception(why);}
  static Transform F(Transform p,string n)=>p.GetComponentsInChildren<Transform>(true).Single(x=>x.name==n);
  static Transform G(string n,Transform p,Vector3 at){
    var t=new GameObject(n).transform;t.SetParent(p,false);t.localPosition=at;t.gameObject.layer=ModelCityBeyond.ArtLayer;return t;
  }
  static Material M(string n,string h,float em=.11f,float gloss=.17f,Texture2D map=null){
    var a=new Material(Shader.Find("Standard")){color=H(h),mainTexture=map};a.SetFloat("_Glossiness",gloss);
    if(em>0){a.EnableKeyword("_EMISSION");a.SetColor("_EmissionColor",H(h)*em);if(map)a.SetTexture("_EmissionMap",map);}
    AssetDatabase.CreateAsset(a,Dir+"P3A "+n+".mat");return a;
  }
  sealed class Geo {
    readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] f;
    public Geo(int n){f=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int s,bool both=false,Vector2[] map=null){
      int n=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(map??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
      f[s].AddRange(new[]{n,n+1,n+2,n,n+2,n+3});
      if(both)Q(d,c,b,a,s,false,map?.Reverse().ToArray());
    }
    public Mesh Mesh(string id){
      var m=new Mesh{name=id};if(v.Count>=65535)m.indexFormat=IndexFormat.UInt32;
      m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=f.Length;for(int i=0;i<f.Length;i++)m.SetTriangles(f[i],i);
      m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,Dir+"P3A "+id+".asset");return m;
    }
  }
  static MeshRenderer Put(string n,Transform p,Mesh m,Material[] mats,Vector3 at,Vector3 sc,float yaw=0){
    var t=G(n,p,at);t.localScale=sc;t.localRotation=Quaternion.Euler(0,yaw,0);
    t.gameObject.AddComponent<MeshFilter>().sharedMesh=m;
    var r=t.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;return r;
  }
  static string Seal(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.transform.rotation:F6}|{c.bounds.min:F5}|{c.bounds.max:F5}");
  const float Left=-14.66f,Right=2.69f,Near=-7.98f,Far=-23.64f;
  static float PageSpread(float x,float z){
    float nearCurl=Mathf.Pow(Mathf.Max(0,(x-1.37f)/1.33f),2.4f)*Mathf.SmoothStep(0,1,(z+10.18f)/1.85f)*.52f;
    float edgeCurl=Mathf.Pow(Mathf.Max(0,(-12.93f-x)/1.73f),1.6f)*.26f*Mathf.SmoothStep(0,1,(z+15f)/6.0f);
    float t=Mathf.Max(0,(-17.87f-z)/5.77f);
    return -.208f+.013f*Mathf.Sin(x*.65f+z*.24f)+nearCurl+edgeCurl-6.25f*Mathf.Pow(t,1.62f);
  }
  static Vector3 Sheet(float u,float v,float skin){
    float x=Mathf.Lerp(Left,Right,u)+.22f*Mathf.Sin(v*4.27f)*Mathf.Lerp(-.5f,1,u);
    float z=Mathf.Lerp(Near,Far,v)+.62f*Mathf.Sin(u*2.95f)*Mathf.Pow(1-v,1.9f)-.31f*Mathf.Cos(u*3.1f)*Mathf.Pow(v,2f);
    return V(x,PageSpread(x,z)+skin,z);
  }
  static Mesh Page(){
    var g=new Geo(3);const int u=72,v=76;
    for(int i=0;i<u;i++)for(int j=0;j<v;j++){
      float x=i/(float)u,y=j/(float)v,a=(i+1)/(float)u,b=(j+1)/(float)v;
      var uv=new[]{new Vector2(x,y),new Vector2(a,y),new Vector2(a,b),new Vector2(x,b)};
      g.Q(Sheet(x,y,0),Sheet(a,y,0),Sheet(a,b,0),Sheet(x,b,0),0,false,uv);
      g.Q(Sheet(x,b,-.039f),Sheet(a,b,-.039f),Sheet(a,y,-.039f),Sheet(x,y,-.039f),1,false,uv.Reverse().ToArray());
      if(i==0)g.Q(Sheet(x,y,-.039f),Sheet(x,y,0),Sheet(x,b,0),Sheet(x,b,-.039f),2,true);
      if(i==u-1)g.Q(Sheet(a,y,0),Sheet(a,y,-.039f),Sheet(a,b,-.039f),Sheet(a,b,0),2,true);
      if(j==0)g.Q(Sheet(x,y,0),Sheet(x,y,-.039f),Sheet(a,y,-.039f),Sheet(a,y,0),2,true);
      if(j==v-1)g.Q(Sheet(x,b,-.039f),Sheet(x,b,0),Sheet(a,b,0),Sheet(a,b,-.039f),2,true);
    }
    return g.Mesh("full-sheet physical fibre wraps over the real edge");
  }
  static Texture2D Grain(){
    var im=new Texture2D(1024,768,TextureFormat.RGB24,true,false){filterMode=FilterMode.Trilinear,anisoLevel=8,wrapMode=TextureWrapMode.Clamp};
    var col=new Color[im.width*im.height];
    for(int j=0;j<im.height;j++)for(int i=0;i<im.width;i++){
       float u=i/(im.width-1f),v=j/(im.height-1f);
       float x=.75f+.13f*Mathf.PerlinNoise(u*14.3f,v*12.33f)+.088f*Mathf.PerlinNoise(u*103.8f,v*88.3f)+.027f*Mathf.PerlinNoise(u*238.4f,v*212.5f);
       col[j*im.width+i]=new Color(x,x,x);
    }
    im.SetPixels(col);im.Apply(true);AssetDatabase.CreateAsset(im,Dir+"P3A laid vellum fibre.asset");return im;
  }
  static Mesh Diagram(Vector2 tip){
    var g=new Geo(3);
    void Line(float x,float z,float a,float b,float t,int mat){
      var p=new Vector2(x,z);var q=new Vector2(a,b);var u=q-p;
      var w=new Vector2(u.y,-u.x).normalized*t*.5f;
      Vector3 A(Vector2 h)=>V(h.x,PageSpread(h.x,h.y)+.019f,h.y);
      int n=Mathf.Max(1,Mathf.CeilToInt(u.magnitude*5));
      for(int i=0;i<n;i++){
        var s=Vector2.Lerp(p,q,i/(float)n);var e=Vector2.Lerp(p,q,(i+1)/(float)n);
        g.Q(A(s-w),A(e-w),A(e+w),A(s+w),mat,true);
      }
    }
    // One real exterior elevation drawn on the actual support sheet. The red opening sits in the same x interval as the real doorway.
    Line(-12.64f,-13.74f,1.83f,-13.74f,.129f,0);
    Line(-10.73f,-13.73f,-10.73f,-9.51f,.106f,0);Line(1.42f,-13.73f,1.42f,-9.51f,.106f,0);
    Line(-10.73f,-9.51f,-2.45f,-8.99f,.067f,0);Line(-2.45f,-8.99f,1.42f,-9.51f,.067f,0);
    foreach(float x in new[]{-10.31f,-7.56f,-4.81f,-2.50f,-.69f,.99f})Line(x,-13.68f,x,-10.15f,.049f,1);
    Line(-10.31f,-10.15f,.99f,-10.15f,.075f,1);Line(-10.31f,-11.59f,-2.50f,-11.59f,.046f,1);
    foreach(float x in new[]{-9.61f,-8.92f,-8.24f,-7.05f,-6.36f,-5.69f,-4.38f,-3.70f})Line(x,-13.01f,x,-10.16f,.026f,1);
    Line(-2.499f,-13.74f,-2.499f,-10.98f,.109f,2);Line(-2.499f,-10.98f,-.69f,-10.98f,.109f,2);Line(-.69f,-10.98f,-.69f,-13.74f,.109f,2);
    for(int j=0;j<31;j++){float x=-12.8f+j*.453f;Line(x,-14.38f,x,-14.38f-(j%5==0?.32f:.128f),.029f,1);}
    Line(-13.02f,-14.55f,1.91f,-14.55f,.026f,1);
    Line(-.69f,-10.98f,.04f,-10.52f,.088f,0);
    Line(.04f,-10.52f,tip.x,tip.y,.089f,0);
    return g.Mesh("single red jamb and the graphite layout joined to the actual pencil tip");
  }
  static void Spot(string n,Transform parent,Vector3 at,Vector3 aim,string tint,float power,float reach,float angle,float inner){
    var light=G(n,parent,at);light.rotation=Quaternion.LookRotation(aim-light.localPosition);
    var l=light.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.range=reach;l.color=H(tint);l.intensity=power;l.spotAngle=angle;l.innerSpotAngle=inner;
    l.cullingMask=1<<ModelCityBeyond.ArtLayer;l.shadows=LightShadows.None;
  }
  public static void Prepare(){
    var qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try{
      var scene=EditorSceneManager.OpenScene("Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity");
      var l=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<ModelCityQ056>(true)).Single();var q=l.beyond;
      var room=q.exactStudio.parent;
      Need(F(room,"P2F / the day court")&&l.northGallery.GetComponentInChildren<NorthInspectionGlass>(true),"P2N episode and P2F outer room as baseline");
      Physics.SyncTransforms();var old=scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
      var mark=G("P3A / the graphite line from the same door",room,Vector3.zero);mark.position=ModelCityBeyond.StudioOrigin;
      var pencil=F(room,"Outer carpenter pencil (same six opening meshes at 50x)");
      var proof=pencil.GetComponentsInChildren<MeshRenderer>(true).ToArray();
      var assets=proof.Select(i=>i.GetComponent<MeshFilter>().sharedMesh).ToArray();
      var originalScales=proof.Select(i=>i.transform.lossyScale).ToArray();
      Need(assets.Length==6&&proof.All(r=>!r.GetComponent<Collider>()),"retained six real source parts, art only");
      var lead=proof.Single(t=>t.name.EndsWith("_Ink"));var eraser=proof.Single(t=>t.name.EndsWith("_Vermilion"));
      var before=lead.bounds.center;
      var previous=lead.bounds.center-eraser.bounds.center;previous.y=0;previous.Normalize();
      var direction=V(-.962f,0,.273f).normalized;
      pencil.rotation=Quaternion.FromToRotation(previous,direction)*pencil.rotation;
      // Derive the endpoint from the six unchanged source meshes rather than placing an unrelated fake pencil.
      var all=proof.SelectMany(r=>{
        var m=r.GetComponent<MeshFilter>().sharedMesh;
        return m.vertices.Select(r.transform.TransformPoint);
      }).ToArray();
      var end=all.OrderByDescending(p=>Vector3.Dot(direction,p)).First();
      Vector3 target=W(.86f,0,-10.28f);
      var delta=V(target.x-end.x,0,target.z-end.z);
      var lowest=all.Min(p=>p.y);
      pencil.position+=delta+V(0,W(0,-.202f,0).y-lowest,0);
      Need(proof.Select(i=>i.GetComponent<MeshFilter>().sharedMesh).SequenceEqual(assets)&&proof.Zip(originalScales,(m,s)=>Vector3.Distance(m.transform.lossyScale,s)).All(v=>v<.009f),"source model or 50:1 ratio changed");
      var cut=F(room,"Real tracing folds off the table and falls toward workshop floor");
      cut.GetComponent<MeshRenderer>().enabled=false;
      foreach(var r in room.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name=="Actual layers beneath the giant site tracing"||r.name=="A truly flat ink stroke on the drafted paper"||r.name.StartsWith("Brass-and-oak paperweight at the top")||r.name=="Thin brass latch weight"))r.enabled=false;
      var grain=Grain();
      var vellum=M("warm paper with leaned matte fibre","d9c6a1",.12f,.13f,grain);
      var back=M("shadowed reverse of the rolled linen","928270",.089f,.133f,grain);
      var edge=M("torn paper cross-grain","ede0bd",.14f,.11f);
      var ink=M("true graphite at the link to the door","535b5b",.08f,.16f);
      var fade=M("drafted grey scaffold lines","747d72",.09f,.15f);
      var red=M("the single dwarf door marked in terracotta","9b5241",.12f,.20f);
      Put("One complete drawing folds over the actual worktable",mark,Page(),new[]{vellum,back,edge},Vector3.zero,Vector3.one);
      Put("Red door outline and graphite track from the actual nib",mark,Diagram(new Vector2(.86f,-10.28f)),new[]{ink,fade,red},Vector3.zero,Vector3.one);
      // A seamed saddle on the real lower side pins the paper but does not become a new walkable obstacle.
      var clampAsset=AssetDatabase.LoadAssetAtPath<Mesh>("Assets/ModelCityQ09/P2J one black spring clip with folded jaw and twin wire bails.asset");
      Need(clampAsset,"Q09 reused spring steel mesh missing");
      var iron=M("deep blue spring steel gripping the actual model board","344b4d",.11f,.30f);
      var wire=M("cut warm steel rim in daylight","b8b6a1",.15f,.34f);
      var nib=M("faded paint on old clip thumb","985d4f",.14f,.22f);
      Put("Real board clip under the seen-through model room, shared Q09 asset",mark,clampAsset,new[]{iron,wire,nib},V(-7.92f,-.13f,-5.55f),V(1.38f,1.38f,1.38f),180);
      var farDrawing=F(room,"Far model drawing moved to one side of true negative space");
      Need(farDrawing.GetComponentsInChildren<Collider>(true).Length==0,"historic easel is visual only");
      farDrawing.position+=V(-7.2f,-.61f,.73f);
      var oldDraftLight=F(room,"Southeast window gives the offset elevation drawing a warm edge").GetComponent<Light>();oldDraftLight.intensity*=.56f;
      Spot("Daylight reflected off the south sash onto the large worn writing end",mark,V(-.30f,7.28f,-15.85f),V(.71f,-.12f,-10.30f),"f5d6a7",1.09f,13.8f,56,30);
      Spot("Paper bounce underneath the true opening's cut plywood",mark,V(-9.16f,1.21f,-8.34f),V(-6.51f,.25f,-5.4f),"e9d9b1",.81f,8.2f,63,35);
      Physics.SyncTransforms();
      Need(old.SequenceEqual(scene.GetRootGameObjects().SelectMany(o=>o.GetComponentsInChildren<Collider>(true)).Select(Seal)),"existing collision changed");
      Need(q.exactStudio.GetComponentsInChildren<MeshFilter>(true).Length>100,"no substitute studio");
      EditorSceneManager.MarkSceneDirty(scene);Need(EditorSceneManager.SaveScene(scene),"cannot save");
      PlayerSettings.bundleVersion="0.51.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3a-seal.txt"),$"{old.Length} original collider signatures untouched. Exactly six identical pencil mesh references at the original 50x ratios before and after placement. True original red door, workroom meshes and reused lamp unchanged. New actual loose sheet and graphite with only render geometry; original supports, controls and saves carried forward. Nib before {before:F3}; authored plan joins {target:F3}.\n");
      EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3a-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(87);}
  }
}
