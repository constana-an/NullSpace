using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

public static class ModelCityThreePhysicalReveals {
  const string Linked="Assets/ModelCityQ056/Q05_Q06_LinkedStudy.unity";
  const string City="Assets/ModelCityP0/ModelCity_P0.unity";
  const string Folder="Assets/ModelCityBeyond/P4A ";
  static Vector3 V(float x,float y,float z)=>new(x,y,z);
  static Vector2 U(float x,float y)=>new(x,y);
  static Color H(string n){if(!ColorUtility.TryParseHtmlString("#"+n,out var c))throw new Exception(n);return c;}
  static void Need(bool ok,string p){if(!ok)throw new InvalidOperationException(p);}
  static T[] Get<T>(Scene s) where T:Component=>s.GetRootGameObjects().SelectMany(x=>x.GetComponentsInChildren<T>(true)).ToArray();
  static string S(Transform t)=>FormattableString.Invariant($"{t.GetInstanceID()}|{t.localPosition:F6}|{t.localRotation:F6}|{t.localScale:F6}|{t.gameObject.layer}|{t.gameObject.activeSelf}");
  static string C(Collider c)=>FormattableString.Invariant($"{S(c.transform)}|{c.enabled}|{c.isTrigger}|{c.bounds.min:F6}|{c.bounds.max:F6}");
  static string L(Light l)=>FormattableString.Invariant($"{S(l.transform)}|{l.enabled}|{l.intensity:F6}|{l.range:F6}|{l.color}|{l.cullingMask}|{l.shadows}|{l.spotAngle:F5}");
  static Material Mat(string id,string rgb,string texture=null,float warmth=0){
    var path=Folder+id+".mat";var m=AssetDatabase.LoadAssetAtPath<Material>(path);
    if(!m){m=new Material(Shader.Find("Standard")){name=id};AssetDatabase.CreateAsset(m,path);}
    m.color=H(rgb);m.SetFloat("_Glossiness",.109f);
    m.mainTexture=texture==null?null:AssetDatabase.LoadAssetAtPath<Texture2D>(texture);
    if(warmth>0){m.EnableKeyword("_EMISSION");m.SetColor("_EmissionColor",m.color*warmth);}
    EditorUtility.SetDirty(m);return m;
  }
  static Mesh Save(Mesh m,string name){
    m.name=name;string path=Folder+name+".asset";var a=AssetDatabase.LoadAssetAtPath<Mesh>(path);
    if(a){EditorUtility.CopySerialized(m,a);UnityEngine.Object.DestroyImmediate(m);return a;}
    AssetDatabase.CreateAsset(m,path);return m;
  }
  sealed class Geo {
    readonly List<Vector3> v=new();readonly List<Vector2> uv=new();
    readonly List<int>[] t=Enumerable.Range(0,7).Select(_=>new List<int>()).ToArray();
    public void Q(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Vector3 n,int k,bool two=false){
      int i=v.Count;
      foreach(var x in new[]{a,b,c,d}){
       v.Add(x);
       uv.Add((Mathf.Abs(n.y)>.63f?new Vector2(x.x,x.z):Mathf.Abs(n.x)>.66f?new Vector2(x.z,x.y):new Vector2(x.x,x.y))*.57f);
      }
      bool front=Vector3.Dot(Vector3.Cross(b-a,c-a),n)>=0;
      t[k].AddRange(front?new[]{i,i+1,i+2,i,i+2,i+3}:new[]{i,i+2,i+1,i,i+3,i+2});
      if(two)Q(a,b,c,d,-n,k);
    }
    public void B(float x,float y,float z,float X,float Y,float Z,int m,int b=-1,int a=-1){
       Need(x<X&&y<Y&&z<Z,"actual positive material volume");if(b<0)b=m;if(a<0)a=m;
       var p=V(x,y,z);var q=V(X,y,z);var r=V(X,Y,z);var s=V(x,Y,z);
       var P=V(x,y,Z);var Qq=V(X,y,Z);var R=V(X,Y,Z);var T=V(x,Y,Z);
       Q(p,q,r,s,Vector3.back,b);Q(P,Qq,R,T,Vector3.forward,b);
       Q(p,P,T,s,Vector3.left,m);Q(q,Qq,R,r,Vector3.right,m);
       Q(s,r,R,T,Vector3.up,a);Q(p,q,Qq,P,Vector3.down,b);
    }
    public Mesh Make(string n){
       var m=new Mesh();m.SetVertices(v);m.SetUVs(0,uv);m.subMeshCount=t.Length;
       for(int k=0;k<t.Length;k++)m.SetTriangles(t[k],k);
       m.RecalculateNormals();m.RecalculateBounds();return Save(m,n);
    }
  }
  static MeshRenderer Put(Transform parent,string name,Geo g,Material[] m,string asset,int layer,Vector3 world){
    var o=new GameObject(name){layer=layer};o.transform.SetParent(parent,true);o.transform.position=world;
    o.AddComponent<MeshFilter>().sharedMesh=g.Make(asset);
    var r=o.AddComponent<MeshRenderer>();r.sharedMaterials=m;r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=true;return r;
  }
  static readonly Vector2[][] SectionFigures={
    new[]{U(0,0),U(.23f,0),U(.23f,.21f),U(.48f,.21f),U(.48f,.41f),U(.72f,.41f),U(.72f,.63f),U(1,.63f)},
    new[]{U(0,0),U(.13f,0),U(.13f,.38f),U(.86f,.38f),U(.86f,0),U(1,0)},
    new[]{U(0,0),U(.14f,0),U(.14f,.73f),U(.85f,.73f),U(.85f,0),U(1,0)}};
  static void Stamp(Geo s,int idx,Func<Vector2,Vector3> lay,float width,int mat,Vector3 n){
    var Fig=SectionFigures[idx];
    for(int j=1;j<Fig.Length;j++){
      var a=Fig[j-1];var d=Fig[j];var r=d-a;var w=new Vector2(-r.y,r.x).normalized*width;
      const int slices=14;
      for(int k=0;k<slices;k++){
        var A=Vector2.Lerp(a,d,k/(float)slices);var B=Vector2.Lerp(a,d,(k+1f)/slices);
        s.Q(lay(A-w),lay(B-w),lay(B+w),lay(A+w),n,mat,true);
      }
    }
  }
  static void Finale(Scene s,ModelCityQ056 l,Material[] m,List<string> log){
    var b=l.beyond;var q=l.exhibit;var origin=ModelCityBeyond.StudioOrigin;
    var carry=Get<MeshRenderer>(s);
    MeshRenderer R(string n)=>carry.Single(x=>x.name==n);
    var page=R("One complete drawing folds over the actual worktable");var oldP=R("Red door outline and graphite track from the actual nib");
    var stool=R("Deep turned seat below the table height");var loft=R("P3V bent oak back joins the single original turned seat");
    var paperMesh=page.GetComponent<MeshFilter>().sharedMesh;var in0=R("P3T return / P3R one foundation drawing across the actual three work stations");
    var oldPage=S(page.transform);var stoolOld=S(stool.transform);var inOld=S(in0.transform);
    Need(page.transform.parent!=null&&stool.bounds.max.y<origin.y-4.2f&&!loft.GetComponent<Collider>()&&loft.bounds.max.y>origin.y+1f,"the existing paper, actual original chair and render-only bent back");
    var cm=loft.GetComponent<MeshFilter>();var former=cm.sharedMesh;var lower=UnityEngine.Object.Instantiate(former);
    var p=lower.vertices;
    for(int i=0;i<p.Length;i++){
      var w=loft.transform.TransformPoint(p[i]);float y=w.y-origin.y;
      w.y=origin.y+(y<=-4.24f?y:Mathf.Lerp(-4.24f,-2.43f,Mathf.Clamp01((y+4.24f)/(former.bounds.max.y+4.24f))));
      p[i]=loft.transform.InverseTransformPoint(w);
    }
    lower.vertices=p;lower.RecalculateBounds();lower.RecalculateNormals();
    cm.sharedMesh=Save(lower,"original chair back compressed so it appears below the far desk edge");
    Need(loft.bounds.max.y<origin.y-2.37f&&loft.bounds.min.y<stool.bounds.max.y,"real chair back still connects to same seat but not an early silhouette above the drawing");
    float Page(float x,float z){
      float u=Mathf.Pow(Mathf.Max(0,(x-1.37f)/1.33f),2.4f)*Mathf.SmoothStep(0,1,(z+10.18f)/1.85f)*.52f;
      float v=Mathf.Pow(Mathf.Max(0,(-12.93f-x)/1.73f),1.6f)*.26f*Mathf.SmoothStep(0,1,(z+15f)/6.0f);
      float t=Mathf.Max(0,(-17.87f-z)/5.77f);
      return -.208f+.013f*Mathf.Sin(x*.65f+z*.24f)+u+v-6.25f*Mathf.Pow(t,1.62f);
    }
    var drawing=new Geo();
    Vector3 Paper(float x,float z)=>V(x,Page(x,z)+.043f,z);
    // The line never leaves its real paper surface. When it crosses the edge, neither the drawing
    // nor the inaccessible fold becomes support. Each repeated mark is from the same exact strokes as Q10.
    for(int j=0;j<62;j++){
      float u=j/62f,v=(j+1f)/62f;
      float z=Mathf.Lerp(-11.43f,-21.64f,u),Z=Mathf.Lerp(-11.43f,-21.64f,v);
      float x=Mathf.Lerp(-4.92f,-2.73f,u)+.21f*Mathf.Sin(u*8.4f);
      float X=Mathf.Lerp(-4.92f,-2.73f,v)+.21f*Mathf.Sin(v*8.4f);
      drawing.Q(Paper(x-.051f,z),Paper(x+.051f,z),Paper(X+.051f,Z),Paper(X-.051f,Z),Vector3.up,0,true);
      if(j%4==0)
        drawing.Q(Paper(x-.27f,z-.012f),Paper(x-.10f,z-.012f),Paper(x-.10f,z+.012f),Paper(x-.27f,z+.012f),Vector3.up,1,true);
    }
    for(int k=0;k<3;k++){
      float bx=-4.48f+1.39f*k;
      Stamp(drawing,k,u=>Paper(bx+1.21f*u.x,-14.97f-.82f*u.y),.036f,k,Vector3.up);
    }
    var drawingMark=Put(page.transform.parent,"P4A one drawn line leaves the tabletop on the original page",drawing,m,"three fitted marks repeat on the existing full scale outline",ModelCityBeyond.ArtLayer,origin);
    Need(drawingMark.bounds.min.y<origin.y-1.85f&&drawingMark.bounds.max.y<origin.y+.15f
      &&S(page.transform)==oldPage&&S(stool.transform)==stoolOld&&S(in0.transform)==inOld
      &&page.GetComponent<MeshFilter>().sharedMesh==paperMesh&&oldP.enabled,"later glimpse uses original tabletop sheet, original table and doorway");
    // Actual artwork on the original three supports. Missing templates show no finished mark and create no bridge.
    for(int k=0;k<3;k++){
      var g=new Geo();int j=k;
      if(k==0)Stamp(g,k,u=>V(175.85f+4.35f*u.x,6.35f+.18f*(1f+Mathf.Clamp(Mathf.Floor((175.85f+4.35f*u.x-175.795f)/.45f),0,9))+.012f,60.59f+.56f*u.y),.035f,k,Vector3.up);
      if(k==1)Stamp(g,k,u=>V(182.14f+5.36f*u.x,8.164f,61.88f+.72f*u.y),.028f,k,Vector3.up);
      if(k==2)Stamp(g,k,u=>V(192.187f,10.496f+.18f*u.y,60.51f+2.09f*u.x),.028f,k,Vector3.left);
      var applied=Put(q.assembly[k],"P4A completed rubbing "+k,g,m,"actual template stroke on original "+k,0,Vector3.zero);
      Need(applied.transform.IsChildOf(q.assembly[j])&&!applied.GetComponent<Collider>(),"mark inherits genuine installed state only");
    }
    log.Add("Q10: all 3 ink patterns childed to their real independently installed surfaces; no preview marks, false bridges or altered install order.");
    log.Add("End: true old parent diagram and returned original paper still there. New line stays on physical existing sheet into its real overhang; chair's old seat/pose retained, only visual back shortened below the early sightline.");
  }
  static void Cargo(Scene s,ModelCityQ056 l,Material[] m,List<string> log){
    var r=Get<MeshRenderer>(s);MeshRenderer R(string name)=>r.Single(i=>i.name==name);
    var small=R("P3Z worn proof sheet clipped inside the original transportable room");
    var big=R("P3Z same worn proof sheet at the occupied room's real left wall");
    var baseAsset=small.GetComponent<MeshFilter>().sharedMesh;
    Need(small.transform.parent==l.cargo.shell&&big.GetComponent<MeshFilter>().sharedMesh==baseAsset&&Mathf.Abs(big.transform.lossyScale.x/small.transform.lossyScale.x-50f)<.001f,"start from verified P3Z real aperture");
    // The red hem and its diagonal nick are part of both copies of the same render mesh.
    // Move a subset of physical face triangles into the pigment on both copies, with no growing proxy.
    var reprint=UnityEngine.Object.Instantiate(baseAsset);
    var trim=reprint.GetTriangles(1).ToList();var vv=reprint.vertices;
    foreach(int sub in new[]{0,4}){
      var source=reprint.GetTriangles(sub);var keep=new List<int>();
      for(int i=0;i<source.Length;i+=3){
        var a=vv[source[i]];var b=vv[source[i+1]];var c=vv[source[i+2]];var p=(a+b+c)/3;
        bool paper=p.z<-.063f&&Mathf.Abs(p.x)<1.176f;
        bool widerBottom=p.y<(-1.179f+.447f*Mathf.SmoothStep(0,1,Mathf.Clamp01((p.x-.48f)/.675f)));
        bool curlingEdge=p.x>.83f&&p.y<-.638f&&p.y>-.89f;
        if(paper&&(widerBottom||curlingEdge))trim.AddRange(new[]{source[i],source[i+1],source[i+2]});
        else keep.AddRange(new[]{source[i],source[i+1],source[i+2]});
      }
      reprint.SetTriangles(keep,sub);
    }
    Need(trim.Count>baseAsset.GetIndexCount(1)*1.46f,"shared hem has an unmistakable wedge beyond old undersized red lines");
    reprint.SetTriangles(trim,1);reprint.RecalculateBounds();
    var printed=Save(reprint,"one bolder red hem with a diagonal repair on both R09 scales");
    small.GetComponent<MeshFilter>().sharedMesh=printed;big.GetComponent<MeshFilter>().sharedMesh=printed;
    var style=small.sharedMaterials.ToArray();style[1]=m[4];style[3]=m[5];
    small.sharedMaterials=style;big.sharedMaterials=style;
    var littleStand=R("P3Z miniature cheek really supports the shared hanger on the existing base");
    var shade=littleStand.sharedMaterials.ToArray();shade[6]=m[3];littleStand.sharedMaterials=shade;
    // Slide the existing proof and backing together a little forward inside the real model bounds,
    // then set a physically matched near plane that can be seen from the original operating position.
    small.transform.localPosition+=V(-.019f,.001f,-.030f);
    littleStand.transform.localPosition+=V(-.019f,0,-.028f);
    Need(small.transform.localPosition.z+printed.bounds.min.z*small.transform.localScale.z>-.45f&&
         small.transform.localPosition.x+printed.bounds.min.x*small.transform.localScale.x>-.36f,
       "bolder local correspondence is still inside the original transportable shell");
    log.Add("Q09: red pigment area classified from shared geometry (old/new triangle index counts "+baseAsset.GetIndexCount(1)+"/"+trim.Count+"), same 50:1 mesh/finish, original 12mm trajectory untouched.");
  }
  static void Canyon(Scene s,Material[] m,List<string> log){
    var p=Get<ModelCityP0>(s).Single();
    var keep=Get<MeshRenderer>(s);
    MeshRenderer R(string name)=>keep.Single(x=>x.name==name);
    var west=R("P3R in the torn street west");var east=R("P3R in the torn street east");
    var xin=R("P3R torn desk original west");var xe=R("P3R torn desk original east");
    var bridge=R("SM_MC_L1_Q04_Pencil_Azure");
    var assets=new[]{west,east,xin,xe,bridge}.Select(x=>x.GetComponent<MeshFilter>().sharedMesh).ToArray();
    Need(assets[0]==assets[2]&&assets[1]==assets[3]&&west.bounds.max.x<74f&&east.bounds.min.x>82f,"keep actual paired 50x miniature torn geometry and original moving pencil");
    var canyonMats=m.ToArray();
    canyonMats[4]=Mat("desaturated end grain where an old plank has split","9f7957","Assets/ModelCityQ08/Fold atelier long matte paper fibre material.asset",.045f);
    var stage=new GameObject("P4A / one working board visibly failed along its seam"){layer=west.gameObject.layer}.transform;
    stage.SetParent(p.city,true);stage.position=Vector3.zero;
    for(int side=-1;side<=1;side+=2){
      var bank=new Geo();var trace=new Geo();float lip=side<0?74.610f:81.450f;
      float Peel(float z)=>lip+side*(.023f+.016f*Mathf.Sin(z*4.4f)+.011f*Mathf.Sin(z*7.53f));
      Vector3 Pt(float z,float a,int k){
        float x=Peel(z)+side*(.048f*a+.056f*a*a+.015f*Mathf.Sin(z*4.5f)*a*a);
        float y=-.293f-2.23f*a-.025f*Mathf.Sin(z*11.42f+k)*a;
        return V(x,y,z);
      }
      for(int j=0;j<94;j++){
        float z=Mathf.Lerp(28.43f,33.52f,j/94f),Z=Mathf.Lerp(28.43f,33.52f,(j+1f)/94f);
        float bankEdge=side<0?74.143f:81.862f;
        // Upper return is below the original playable lip; the outer lamination now sits in
        // front of the backed wood sculpt instead of clipping intermittently through its face.
        bank.Q(V(bankEdge,-.107f,z),V(bankEdge,-.107f,Z),Pt(Z,0,0),Pt(z,0,0),Vector3.up,4);
        float[] a={0,.032f,.063f,.10f,.159f,.231f,.305f,.49f,.66f,.84f,1f};
        for(int k=0;k<a.Length-1;k++)bank.Q(Pt(z,a[k],k),Pt(Z,a[k],k),Pt(Z,a[k+1],k+1),Pt(z,a[k+1],k+1),
          V(-side,0,0),k<2?5:k==2||k==4?4:k<=6?2:k%3==1?6:3);
      }
      for(int j=0;j<15;j++){
        float z=28.62f+j*.306f;
        float x=Peel(z)+side*.085f;float e=Peel(z+.036f)+side*.18f;
        bank.Q(V(x,-.308f,z),V(x,-.286f,z+.115f),V(e,-.58f-(j%3)*.11f,z+.157f),V(e,-.65f-(j%3)*.11f,z+.024f),V(-side,.1f,0),4,true);
      }
      // The graphite axis stops on each half and stays broken even with the pencil absent.
      float left=side<0?70.32f:82.196f,right=side<0?73.83f:85.71f;
      for(int j=0;j<33;j++){
        float a=Mathf.Lerp(left,right,j/33f),b=Mathf.Lerp(left,right,(j+1f)/33f);
        float z=31.079f+.036f*Mathf.Sin(j*.092f),Z=31.079f+.036f*Mathf.Sin((j+1)*.092f);
        trace.Q(V(a,.029f,z-.029f),V(a,.029f,z+.029f),V(b,.029f,Z+.029f),V(b,.029f,Z-.029f),Vector3.up,0,true);
        if(j%7==0)trace.Q(V(a,.030f,z+.095f),V(a,.030f,z+.28f),V(a+.018f,.030f,z+.31f),V(a+.018f,.030f,z+.095f),Vector3.up,4,true);
      }
      var q=Put(stage,side<0?"P4A real west torn card core with continued graphite":"P4A real east torn card core with continued graphite",bank,canyonMats,side<0?"west physical cut and scoring":"east physical cut and scoring",west.gameObject.layer,Vector3.zero);
      var drawn=Put(stage,side<0?"P4A west original lead trace":"P4A east original lead trace",trace,canyonMats,
        side<0?"west graphite remains on original upper bank":"east graphite remains on original upper bank",west.gameObject.layer,Vector3.zero);
      Need(q.bounds.max.y<-.067f&&(side<0?q.bounds.max.x<74.66f:q.bounds.min.x>81.44f)
        &&(side<0?drawn.bounds.max.x<74f:drawn.bounds.min.x>82f),"lower skins face the old gap but cannot span it or create foot support");
    }
    Need(new[]{west,east,xin,xe,bridge}.Select(x=>x.GetComponent<MeshFilter>().sharedMesh).SequenceEqual(assets),"no original moving pencil or true master plan changed");
    log.Add("Q04: matching paper stock, torn laminate and separate graphite endpoints on the two physical banks only; still no route across before the original blue pencil.");
  }
  public static void Prepare(){
    var home=Path.Combine(Directory.GetParent(Application.dataPath).FullName,"qa");Directory.CreateDirectory(home);
    try{
      string paper="Assets/ModelCityQ08/Fold atelier long matte paper fibre material.asset",wood="Assets/ModelCityBeyond/P3Q curled warm timber grain.asset";
      var mats=new[]{Mat("blue black graphite used on the desk and street","50615b",paper,.15f),Mat("rust pencil from the bridge section","904c38",paper,.17f),
       Mat("muted folded paper midface","937862",paper,.06f),Mat("deep blue mineral in the side cut","445353",paper,.028f),
       Mat("new rust red visible from the ordinary R09 eye","bd513b",paper,.22f),Mat("quiet fibrous layer from the torn core","c6a174",wood,.062f),
       Mat("dark compressed ash under the seam","62594a",wood,.059f)};
      var log=new List<string>();
      foreach(string scene in new[]{Linked,City}){
        var s=EditorSceneManager.OpenScene(scene);
        Physics.SyncTransforms();var original=Get<Collider>(s).Select(C).ToArray();
        var lights=Get<Light>(s);var full=lights.Select(L).ToArray();
        if(scene==Linked){
          var l=Get<ModelCityQ056>(s).Single();Finale(s,l,mats,log);Cargo(s,l,mats,log);
        }else Canyon(s,mats,log);
        Physics.SyncTransforms();
        Need(original.Length==(scene==Linked?429:547)&&original.SequenceEqual(Get<Collider>(s).Select(C))&&full.SequenceEqual(lights.Select(L)),"all old physics and lights exact in "+scene);
        EditorSceneManager.MarkSceneDirty(s);Need(EditorSceneManager.SaveScene(s),"save "+scene);
        log.Add(scene+" : "+original.Length+" existing colliders and "+lights.Length+" old lights exact.");
      }
      PlayerSettings.bundleVersion="0.77.0";AssetDatabase.SaveAssets();
      File.WriteAllText(Path.Combine(home,"p4a-seal.txt"),"PASS: three physical reveals, no new support, poses or interactions.\n"+string.Join("\n",log)+"\n");
      EditorApplication.Exit(0);
    }catch(Exception e){Debug.LogException(e);File.WriteAllText(Path.Combine(home,"p4a-failure.txt"),e.ToString());EditorApplication.Exit(87);}
  }
}
