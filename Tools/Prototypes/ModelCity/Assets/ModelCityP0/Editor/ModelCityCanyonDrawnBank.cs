using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;

public static class ModelCityCanyonDrawnBank {
  const string D="Assets/ModelCityP0/Hero/";
  static Vector3 V(float x,float y,float z)=>new Vector3(x,y,z);
  static Color H(string h){ColorUtility.TryParseHtmlString("#"+h,out var c);return c;}
  static void Need(bool b,string why){if(!b)throw new Exception(why);}
  static string Seal(Collider c)=>FormattableString.Invariant($"{c.name}|{c.GetInstanceID()}|{c.GetType().Name}|{c.enabled}|{c.isTrigger}|{c.gameObject.activeInHierarchy}|{c.gameObject.layer}|{c.bounds.min:F5}|{c.bounds.max:F5}|{c.transform.rotation:F6}");
  static Transform F(Transform t,string n)=>t.GetComponentsInChildren<Transform>(true).Single(x=>x.name==n);
  static Transform G(string n,Transform p,Vector3 at,int layer){
    var t=new GameObject(n).transform;t.SetParent(p,true);t.position=at;t.gameObject.layer=layer;return t;
  }
  static Material M(string title,string hex,float em=.11f,float gloss=.18f,Texture2D tex=null){
    var m=new Material(Shader.Find("Standard")){color=H(hex),mainTexture=tex};m.SetFloat("_Glossiness",gloss);
    if(em>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",H(hex)*em);if(tex)m.SetTexture("_EmissionMap",tex);}
    AssetDatabase.CreateAsset(m,D+"P3B "+title+".mat");return m;
  }
  static Texture2D Grain(){
    var t=new Texture2D(704,512,TextureFormat.RGB24,true,false){name="Slight fibrous chalk along the plan",filterMode=FilterMode.Trilinear,anisoLevel=8};
    var col=new Color[t.width*t.height];
    for(int j=0;j<t.height;j++)for(int i=0;i<t.width;i++){
      float u=i/(float)(t.width-1),v=j/(float)(t.height-1);
      float x=.76f+.095f*Mathf.PerlinNoise(u*9.2f,v*12.83f)+.085f*Mathf.PerlinNoise(u*42.3f,v*67.9f)+.061f*Mathf.PerlinNoise(u*211.1f,v*256.3f);
      col[j*t.width+i]=new Color(x,x,x);
    }
    t.SetPixels(col);t.Apply(true);AssetDatabase.CreateAsset(t,D+"P3B plan stock fibres.asset");return t;
  }
  sealed class Geo {
    readonly List<Vector3> v=new();readonly List<Vector2> uv=new();readonly List<int>[] t;
    public Geo(int n){t=Enumerable.Range(0,n).Select(_=>new List<int>()).ToArray();}
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,int m,bool both=false,Vector2[] tex=null){
      int k=v.Count;v.AddRange(new[]{a,b,c,d});uv.AddRange(tex??new[]{Vector2.zero,Vector2.right,Vector2.one,Vector2.up});
      t[m].AddRange(new[]{k,k+1,k+2,k,k+2,k+3});
      if(both)Q(d,c,b,a,m,false,tex?.Reverse().ToArray());
    }
    public Mesh Save(string n){
      var m=new Mesh{name=n};if(v.Count>65534)m.indexFormat=IndexFormat.UInt32;
      m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=t.Length;for(int i=0;i<t.Length;i++)m.SetTriangles(t[i],i);
      m.RecalculateBounds();m.RecalculateNormals();AssetDatabase.CreateAsset(m,D+"P3B "+n+".asset");return m;
    }
  }
  static Transform B(string n,Transform p,Vector3 pos,Vector3 dim,Material m,bool cast=true){
    var o=GameObject.CreatePrimitive(PrimitiveType.Cube);o.name=n;o.transform.SetParent(p,true);o.layer=p.gameObject.layer;o.transform.position=pos;o.transform.localScale=dim;
    UnityEngine.Object.DestroyImmediate(o.GetComponent<Collider>());var r=o.GetComponent<MeshRenderer>();r.sharedMaterial=m;if(!cast)r.shadowCastingMode=ShadowCastingMode.Off;return o.transform;
  }
  static Transform Place(string n,Transform p,Mesh m,Material[] mats,Vector3 pos,Vector3 size,bool cast=true){
    var o=G(n,p,pos,p.gameObject.layer);o.localScale=size;
    o.gameObject.AddComponent<MeshFilter>().sharedMesh=m;var r=o.gameObject.AddComponent<MeshRenderer>();r.sharedMaterials=mats;r.shadowCastingMode=cast?ShadowCastingMode.On:ShadowCastingMode.Off;return o;
  }
  const float West=73.994f,East=82.008f;
  static float Floor(float x,float z,bool right){
    float baseY=.014f;
    float w=Mathf.Clamp01((Mathf.Abs(z-31.08f)-1.26f)/1.26f);
    float u=right?Mathf.Clamp01((x-82f)/4.14f):Mathf.Clamp01((x-69.95f)/4.05f);
    return baseY+.002f*Mathf.Sin(x*2.91f+z*.96f)+w*w*.223f*(.18f+.82f*Mathf.Sin(u*2.9f+.15f));
  }
  static Mesh Banks(){
    var m=new Geo(4);
    foreach(bool right in new[]{false,true}){
      int ss=right?1:-1;float lo=right?East:69.95f;float hi=right?86.48f:West;
      const int along=69,across=59;
      Vector3 At(float u,float v){
        float x=Mathf.Lerp(lo,hi,u);
        float z=Mathf.Lerp(28.91f,33.12f,v)+.075f*Mathf.Sin(u*4.7f)*Mathf.Cos(v*Mathf.PI);
        float fr=right?1-Mathf.SmoothStep(0,1,Mathf.Min(u*5,1)):Mathf.SmoothStep(0,1,Mathf.Max(0,u*7-6));
        float rough=.011f+.018f*Mathf.Abs(Mathf.Sin(z*15.3f))+.011f*Mathf.Abs(Mathf.Sin(z*47.3f));
        x+=ss*rough*fr;
        return V(x,Floor(x,z,right),z);
      }
      for(int i=0;i<along;i++)for(int j=0;j<across;j++){
        float a=i/(float)along,b=(i+1)/(float)along,c=j/(float)across,d=(j+1)/(float)across;
        var src=new[]{new Vector2(a,c),new Vector2(a,d),new Vector2(b,d),new Vector2(b,c)};
        m.Q(At(a,c),At(a,d),At(b,d),At(b,c),0,false,src);
        if((right&&i==0)||(!right&&i==along-1)){
           float k=right?a:b;var e=At(k,c);var f=At(k,d);
           float[] plies={0f,-.033f,-.075f,-.126f,-.172f};
           for(int g=0;g<plies.Length-1;g++)
             m.Q(e+V(0,plies[g],0),f+V(0,plies[g],0),f+V(0,plies[g+1],0),e+V(0,plies[g+1],0),g%2==0?1:2,true);
        }
      }
    }
    return m.Save("two broken planes follow the actual bank edges with cut paper plies");
  }
  static Vector2[] Axx={new(-4.09f,1.41f),new(-2.88f,1.41f),new(-2.62f,1.04f),new(-1.17f,1.04f),new(-1.17f,.87f),
    new(0,.87f),new(0,-.87f),new(-1.17f,-.87f),new(-1.17f,-1.04f),new(-2.62f,-1.04f),new(-2.88f,-1.41f),new(-4.09f,-1.41f)};
  static void Stroke(Geo m,Vector2 a,Vector2 b,float w,int i,Func<Vector2,Vector3> xy){
    var d=b-a;if(d.magnitude<.001f)return;
    var v=new Vector2(-d.y,d.x).normalized*w*.5f;int n=Mathf.Max(1,Mathf.CeilToInt(d.magnitude*12f));
    for(int j=0;j<n;j++){
      var lo=Vector2.Lerp(a,b,j/(float)n);var hi=Vector2.Lerp(a,b,(j+1)/(float)n);
      m.Q(xy(lo-v),xy(hi-v),xy(hi+v),xy(lo+v),i,true);
    }
  }
  static void Drawing(Geo g,Func<Vector2,Vector3> map,bool desk){
    const float width=.044f;
    Stroke(g,new Vector2(-16.48f,.02f),new Vector2(-12.89f,.02f),width,1,map);
    Stroke(g,new Vector2(-4.27f,.02f),new Vector2(-2.36f,.02f),width,1,map);
    for(int i=1;i<Axx.Length;i++)Stroke(g,Axx[i-1],Axx[i],i>=5&&i<=7?.108f:width,i>=5&&i<=7?2:0,map);
    foreach(float xx in new[]{-16.16f,-15.43f,-14.70f,-13.98f,-13.27f,-4.12f,-3.80f,-3.10f})
      Stroke(g,new Vector2(xx,-1.25f),new Vector2(xx,-1.06f),.023f,0,map);
    // Open air between the actual banks is deliberately left blank, including in the working proof.
    if(desk){
       Stroke(g,new Vector2(-13.16f,.15f),new Vector2(-13.16f,1.24f),.048f,0,map);
       Stroke(g,new Vector2(-4.27f,.15f),new Vector2(-4.27f,1.24f),.048f,0,map);
    }
  }
  static Mesh Plan(bool desk){
    var g=new Geo(desk?4:3);
    if(desk){
      g.Q(V(-16.76f,-.025f,-1.69f),V(-16.76f,-.025f,1.69f),V(.38f,-.025f,1.69f),V(.38f,-.025f,-1.69f),3,true);
      Drawing(g,a=>V(a.x,.022f,a.y),true);
    }else{
      Drawing(g,a=>V(86.35f+a.x,Floor(86.35f+a.x,31f+a.y,a.x>-8f)+.021f,31f+a.y),false);
    }
    return g.Save(desk?"small drafting proof before using the pencil":"true graphite cuts stop on both existing canyon lips");
  }
  static Mesh Rafters(){
     // A spread cut-ply canopy folds inward to a single opening, with actual dark underside and exposed edge.
     var g=new Geo(4);
     Vector3 P(float u,float v,float dz){
       float x=Mathf.Lerp(82.74f,86.55f,u);
       float z=31.10f+Mathf.Lerp(-2.37f,-.77f,v)+u*.11f;
       float y=3.00f+v*.13f+.23f*Mathf.Sin(u*Mathf.PI)-.15f*u;
       return V(x,y+dz,z);
     }
     for(int i=0;i<18;i++)for(int j=0;j<9;j++){
       float a=i/18f,b=(i+1)/18f,c=j/9f,d=(j+1)/9f;
       g.Q(P(a,c,0),P(a,d,0),P(b,d,0),P(b,c,0),0,true);
       g.Q(P(a,d,-.191f),P(a,c,-.191f),P(b,c,-.191f),P(b,d,-.191f),1,true);
       if(i==0)for(int y=0;y<4;y++){
         float e=-y*.048f,f=-(y+1)*.048f;
         g.Q(P(a,c,e),P(a,c,f),P(a,d,f),P(a,d,e),y%2==0?2:3,true);
       }
       if(j==8)g.Q(P(a,d,0),P(a,d,-.191f),P(b,d,-.191f),P(b,d,0),2,true);
     }
     return g.Save("single folded canopy reveals the true red doorway below");
  }
  static Light Spot(string n,Transform p,Vector3 pos,Vector3 aim,float v,float range,string tint){
    var t=G(n,p,pos,p.gameObject.layer);t.rotation=Quaternion.LookRotation(aim-pos);
    var l=t.gameObject.AddComponent<Light>();l.type=LightType.Spot;l.intensity=v;l.range=range;l.color=H(tint);
    l.spotAngle=59;l.innerSpotAngle=27;l.cullingMask=1<<p.gameObject.layer;l.shadows=LightShadows.None;return l;
  }
  public static void Prepare(){
    string qa=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(qa);
    try{
      var s=EditorSceneManager.OpenScene("Assets/ModelCityP0/ModelCity_P0.unity");
      var p=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<ModelCityP0>(true)).Single();
      Need(F(p.city,"P2D / continuous draft bed beneath the pencil")&&F(p.studio,"P2D / cedar curl beside the pencil on the exact desk"),"requires verified canyon and resting studio art");
      Physics.SyncTransforms();var old=s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal).ToArray();
      var canyon=G("P3B / one drawn street, two separated banks",p.city,Vector3.zero,9);
      var desk=G("P3B / small proof rests under the actual reading lamp",p.studio,Vector3.zero,8);
      var pencil=p.city.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.Contains("Q04_Pencil_",StringComparison.Ordinal)).ToArray();
      var meshes=pencil.Select(r=>r.GetComponent<MeshFilter>().sharedMesh).ToArray();var materials=pencil.SelectMany(r=>r.sharedMaterials).ToArray();
      var dims=pencil.Select(r=>r.bounds).ToArray();Need(pencil.Length>=3,"actual canyon bridge art");
      var grain=Grain();var pale=M("cross-grain laid card above both real planes","c9b58e",.13f,.16f,grain);
      var exposed=M("exposed raw cut fibres below the drawing","dbbf95",.12f,.14f,grain);
      var lam=M("very thin smoky binder between card plies","7f6b57",.11f,.15f,grain);
      var chrome=M("quiet warm ash edging","be9871",.12f,.24f,grain);
      var charcoal=M("smoked verdigris below the long cut","435552",.09f,.15f,grain);
      var chalk=M("near inner face flies below the large window","677976",.13f,.16f,grain);
      var umber=M("quiet graphite guides left by a draftsman","746d5b",.10f,.16f);
      var graphite=M("sharpened graphite physically interrupted by the gap","59666a",.095f,.15f);
      var oxide=M("red lacquer remembered in the plan at both ends","944438",.11f,.21f);
      Place("A single plan ripped where the gap physically starts",canyon,Banks(),new[]{pale,exposed,lam,oxide},Vector3.zero,Vector3.one);
      Place("Graphite stops at both ends of open space before the blue bridge",canyon,Plan(false),new[]{umber,graphite,oxide},Vector3.zero,Vector3.one,false);
      var anchor=V(-35.098f,1.027f,2.305f);
      var support=p.studio.GetComponentsInChildren<MeshRenderer>(true).Where(t=>t.enabled&&t.gameObject.activeInHierarchy&&
          t.name=="Fitted glue-stained leather work surface"&&t.bounds.min.x<anchor.x-.4023f&&t.bounds.max.x>anchor.x+.0092f&&t.bounds.min.z<anchor.z-.043f&&t.bounds.max.z>anchor.z+.043f&&
          t.bounds.max.y>.91f&&t.bounds.max.y<1.077f).OrderByDescending(t=>t.bounds.max.y).FirstOrDefault();
      Need(support,"the entire new paper proof must rest on one original felt or desk surface");
      anchor.y=support.bounds.max.y+.0024f;
      Place("A tiny copy of the original working proof beside the pencil",desk,Plan(true),new[]{umber,graphite,oxide,pale},anchor,Vector3.one*.024f,false);
      File.WriteAllText(Path.Combine(qa,"p3b-small-contact.txt"),FormattableString.Invariant($"Desk proof rests on {support.name}; supporting plane at {support.bounds.max.y:F4}, paper sheet at {anchor.y-.025f*.024f:F4}."));
      var oldArt=F(p.city,"P2D behind the same far red frame");
      foreach(var r in oldArt.GetComponentsInChildren<MeshRenderer>(true).Where(r=>r.name.StartsWith("Single tick under")||r.name.StartsWith("Oxide bracket below")))r.enabled=false;
      var returnCanopy=Place("Far-side long folded shelter leaves the old red doorway fully open",canyon,Rafters(),new[]{chalk,charcoal,exposed,lam},Vector3.zero,Vector3.one);
      // Replace in view only duplicate braces with one quiet, deep silhouette. Geometry does not mimic a second gate.
      foreach(var r in p.city.GetComponentsInChildren<MeshRenderer>(true).Where(o=>o.bounds.center.x>=82.35f&&o.bounds.center.x<86.20f&&
        (o.name.StartsWith("Tower's braced edge")||o.name.StartsWith("Dark graphite secondary binding")))){Need(!r.GetComponent<Collider>(),"external duplicate render only");r.enabled=false;}
      B("One supported paper return on the outside of the open gallery",canyon,V(84.36f,1.65f,28.77f),V(3.19f,3.31f,.143f),chalk);
      B("Dark cut edge under the single far canopy",canyon,V(84.38f,2.86f,28.66f),V(3.96f,.145f,.31f),charcoal);
      B("Far sliver catches light above the true side window, no false door",canyon,V(85.68f,3.20f,32.72f),V(1.32f,.12f,.58f),exposed);
      B("Recess deep old foundation far behind the red frame",canyon,V(90.12f,1.27f,32.59f),V(.165f,2.44f,2.48f),charcoal);
      B("Short clip seats the far paper against the actual edge",canyon,V(82.12f,.11f,32.23f),V(.24f,.205f,.153f),chrome,false);
      B("Second old jaw preserves lateral open space near the tool",canyon,V(73.89f,.11f,29.39f),V(.24f,.205f,.153f),chrome,false);
      Spot("Daylight falls diagonally through the model canopy onto the genuine red frame",canyon,V(86.07f,4.82f,27.13f),V(86.63f,1.32f,31.12f),1.76f,12.9f,"ffdfaa");
      Spot("Loose board daylight reveals two torn plies under the true gap",canyon,V(79.68f,3.62f,34.68f),V(80.1f,-3.0f,29.6f),.72f,15f,"d2e1d8");
      Physics.SyncTransforms();
      Need(old.SequenceEqual(s.GetRootGameObjects().SelectMany(g=>g.GetComponentsInChildren<Collider>(true)).Select(Seal)),"existing canyon physics was touched");
      Need(pencil.Select(r=>r.GetComponent<MeshFilter>().sharedMesh).SequenceEqual(meshes)&&pencil.SelectMany(r=>r.sharedMaterials).SequenceEqual(materials)&&pencil.Select(r=>r.bounds).SequenceEqual(dims),"walking geometry or render location of the existing bridge changed");
      EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"cannot save");
      PlayerSettings.bundleVersion="0.52.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(qa,"p3b-seal.txt"),$"{old.Length} exact P0 collision signatures unchanged. Existing pencil render meshes/materials/bounds retained ({pencil.Length}). The actual gap remains unsupported before installing the one real pencil. The two construction drawings share a deck outline and red portal mark; the source plan is first visible beside the untouched small pencil.\n");
      EditorApplication.Exit(0);
    }catch(Exception e){File.WriteAllText(Path.Combine(qa,"p3b-fail.txt"),e.ToString());Debug.LogException(e);EditorApplication.Exit(89);}
  }
}
